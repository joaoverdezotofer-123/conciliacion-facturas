using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using tesis.Backend.Application.DTOs;
using tesis.Backend.Application.Interfaces;
using tesis.Backend.Domain.Entities;
using tesis.Backend.Infrastructure.Authentication;

namespace tesis.Backend.Api.Controllers;

/// <summary>
/// Derivación asistida (human-in-the-loop): el usuario confirma el área sugerida por el clasificador
/// ML o la reasigna a otra área del catálogo paramétrico (ErrorCategoryAreas), una factura a la vez
/// (detalle) o varias en lote (bandeja de derivación). Es un registro aparte: no altera la
/// predicción, el diagnóstico determinístico ni el estado final de la factura.
/// Consultar la decisión: cualquier rol autenticado. Registrarla: Administrador o Usuario
/// (política "Operacion"); el Auditor es de solo lectura.
/// </summary>
[ApiController]
[Authorize]
public sealed class ErrorAreaDerivationController(
    IErrorCategoryAreaRepository errorCategoryAreaRepository,
    IErrorAreaDerivationRepository derivationRepository,
    IAuditService auditService) : ControllerBase
{
    private const int MaxCommentLength = 500;
    private const int MaxBulkItems = 500;

    /// <summary>Áreas activas disponibles para derivar (distintas, tomadas de la matriz paramétrica).</summary>
    [HttpGet("api/error-areas")]
    [ProducesResponseType<IReadOnlyList<AreaOptionDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<AreaOptionDto>>> GetAreas(CancellationToken cancellationToken) =>
        Ok(await GetAreaOptionsAsync(cancellationToken));

    [HttpGet("api/invoices/{legacySystemCode}/{businessUnitCode}/{documentNumber}/area-derivation")]
    [ProducesResponseType<ErrorAreaDerivationDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<ActionResult<ErrorAreaDerivationDto>> GetDerivation(
        string legacySystemCode, string businessUnitCode, string documentNumber, CancellationToken cancellationToken)
    {
        var latest = await derivationRepository.GetLatestAsync(legacySystemCode, businessUnitCode, documentNumber, cancellationToken);
        return latest is null ? NoContent() : Ok(ToDto(latest));
    }

    [HttpPost("api/invoices/{legacySystemCode}/{businessUnitCode}/{documentNumber}/area-derivation")]
    [Authorize(Policy = AuthorizationPolicies.Operacion)]
    [ProducesResponseType<ErrorAreaDerivationDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ErrorAreaDerivationDto>> SaveDerivation(
        string legacySystemCode, string businessUnitCode, string documentNumber,
        [FromBody] ErrorAreaDerivationRequestDto request, CancellationToken cancellationToken)
    {
        var areas = await GetAreaOptionsAsync(cancellationToken);
        var derivation = BuildDerivation(areas, legacySystemCode, businessUnitCode, documentNumber,
            request.PredictedCategory, request.Confidence, request.ModelVersion,
            request.SuggestedAreaName, request.FinalAreaName, request.Comment, DecisionModes.Individual, out var error);

        if (derivation is null)
        {
            return BadRequest(error);
        }

        await derivationRepository.AddAsync(derivation, cancellationToken);
        await LogDerivationAsync(derivation, cancellationToken);

        return Ok(ToDto(derivation));
    }

    /// <summary>Confirmación/reasignación en lote desde la bandeja de derivación (todo o nada).</summary>
    [HttpPost("api/derivation-queue/decisions")]
    [Authorize(Policy = AuthorizationPolicies.Operacion)]
    [ProducesResponseType<IReadOnlyList<BulkErrorAreaDerivationResultDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<IReadOnlyList<BulkErrorAreaDerivationResultDto>>> SaveDecisions(
        [FromBody] IReadOnlyList<BulkErrorAreaDerivationItemDto> items, CancellationToken cancellationToken)
    {
        if (items is null || items.Count == 0)
        {
            return BadRequest("Debe enviar al menos una decisión.");
        }

        if (items.Count > MaxBulkItems)
        {
            return BadRequest($"No se pueden registrar más de {MaxBulkItems} decisiones a la vez.");
        }

        var areas = await GetAreaOptionsAsync(cancellationToken);
        var derivations = new List<ErrorAreaDerivation>(items.Count);

        foreach (var item in items)
        {
            if (string.IsNullOrWhiteSpace(item.LegacySystemCode) || string.IsNullOrWhiteSpace(item.BusinessUnitCode)
                || string.IsNullOrWhiteSpace(item.DocumentNumber))
            {
                return BadRequest("Cada decisión debe indicar sistema legado, unidad de negocio y documento.");
            }

            var derivation = BuildDerivation(areas, item.LegacySystemCode.Trim(), item.BusinessUnitCode.Trim(), item.DocumentNumber.Trim(),
                item.PredictedCategory, item.Confidence, item.ModelVersion,
                item.SuggestedAreaName, item.FinalAreaName, item.Comment, DecisionModes.Batch, out var error);

            if (derivation is null)
            {
                return BadRequest($"Documento {item.DocumentNumber}: {error}");
            }

            derivations.Add(derivation);
        }

        await derivationRepository.AddRangeAsync(derivations, cancellationToken);

        foreach (var derivation in derivations)
        {
            await LogDerivationAsync(derivation, cancellationToken);
        }

        return Ok(derivations.Select(d => new BulkErrorAreaDerivationResultDto
        {
            LegacySystemCode = d.LegacySystemCode,
            BusinessUnitCode = d.BusinessUnitCode,
            DocumentNumber = d.DocumentNumber,
            Derivation = ToDto(d)
        }).ToList());
    }

    /// <summary>Valida la decisión contra el catálogo activo y arma la entidad; null + error si es inválida.</summary>
    private ErrorAreaDerivation? BuildDerivation(
        IReadOnlyList<AreaOptionDto> areas,
        string legacySystemCode, string businessUnitCode, string documentNumber,
        string? predictedCategory, double? confidence, string? modelVersion,
        string? suggestedAreaName, string? finalAreaName, string? comment, string decisionMode,
        out string error)
    {
        if (string.IsNullOrWhiteSpace(suggestedAreaName) || string.IsNullOrWhiteSpace(finalAreaName))
        {
            error = "El área sugerida y el área final son obligatorias.";
            return null;
        }

        var trimmedComment = string.IsNullOrWhiteSpace(comment) ? null : comment.Trim();
        if (trimmedComment is { Length: > MaxCommentLength })
        {
            error = $"El motivo no puede superar {MaxCommentLength} caracteres.";
            return null;
        }

        // El área final debe existir en el catálogo activo (se usa el nombre canónico de la BD).
        var finalArea = areas.FirstOrDefault(a => string.Equals(a.AreaName, finalAreaName.Trim(), StringComparison.OrdinalIgnoreCase));
        if (finalArea is null)
        {
            error = "El área seleccionada no existe o no está activa en el catálogo.";
            return null;
        }

        var suggested = suggestedAreaName.Trim();
        error = string.Empty;

        return new ErrorAreaDerivation
        {
            LegacySystemCode = legacySystemCode,
            BusinessUnitCode = businessUnitCode,
            DocumentNumber = documentNumber,
            PredictedCategory = predictedCategory,
            Confidence = confidence,
            ModelVersion = modelVersion,
            SuggestedAreaName = suggested,
            FinalAreaName = finalArea.AreaName,
            WasAccepted = string.Equals(finalArea.AreaName, suggested, StringComparison.OrdinalIgnoreCase),
            Comment = trimmedComment,
            DecisionMode = decisionMode,
            DecidedByUserId = User.GetUserId(),
            DecidedByEmail = User.GetUserEmail(),
            DecidedAtUtc = DateTimeOffset.UtcNow
        };
    }

    private Task LogDerivationAsync(ErrorAreaDerivation derivation, CancellationToken cancellationToken) =>
        auditService.LogAsync(
            User.GetUserId().ToString(),
            User.GetUserEmail(),
            action: "ML_AREA_DERIVATION",
            legacySystemCode: derivation.LegacySystemCode,
            businessUnitCode: derivation.BusinessUnitCode,
            documentNumber: derivation.DocumentNumber,
            result: derivation.WasAccepted ? "Área confirmada" : "Área reasignada",
            details: $"Categoría: {derivation.PredictedCategory ?? "N/A"}, Sugerida: {derivation.SuggestedAreaName}, Final: {derivation.FinalAreaName}",
            cancellationToken: cancellationToken);

    private async Task<IReadOnlyList<AreaOptionDto>> GetAreaOptionsAsync(CancellationToken cancellationToken)
    {
        var all = await errorCategoryAreaRepository.GetAllActiveAsync(cancellationToken);
        return all
            .GroupBy(a => a.AreaName.Trim(), StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .OrderBy(a => a.AreaName)
            .Select(a => new AreaOptionDto
            {
                AreaName = a.AreaName.Trim(),
                ResponsibleRole = a.ResponsibleRole,
                EscalationContact = a.EscalationContact,
                EstimatedResolutionTime = a.EstimatedResolutionTime
            })
            .ToList();
    }

    internal static ErrorAreaDerivationDto ToDto(ErrorAreaDerivation d) => new()
    {
        PredictedCategory = d.PredictedCategory,
        SuggestedAreaName = d.SuggestedAreaName,
        FinalAreaName = d.FinalAreaName,
        WasAccepted = d.WasAccepted,
        Comment = d.Comment,
        DecidedByEmail = d.DecidedByEmail,
        DecidedAtUtc = d.DecidedAtUtc
    };
}
