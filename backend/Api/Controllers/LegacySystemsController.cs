using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using tesis.Backend.Application.DTOs;
using tesis.Backend.Application.Interfaces;

namespace tesis.Backend.Api.Controllers;

/// <summary>
/// Catálogo de sistemas legados y sus unidades de negocio (selección en cascada: Sistema origen -&gt; Unidad de negocio).
/// Accesible a cualquier rol autenticado.
/// </summary>
[ApiController]
[Route("api/legacy-systems")]
[Authorize]
[Authorize]
public sealed class LegacySystemsController(ILegacySystemRepository legacySystemRepository, IBusinessUnitRepository businessUnitRepository) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<LegacySystemDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<LegacySystemDto>>> GetAll(CancellationToken cancellationToken)
    {
        var legacySystems = await legacySystemRepository.GetAllAsync(cancellationToken);
        return Ok(legacySystems);
    }

    [HttpGet("{legacySystemCode}/business-units")]
    [ProducesResponseType<IReadOnlyList<BusinessUnitDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<BusinessUnitDto>>> GetBusinessUnits(string legacySystemCode, CancellationToken cancellationToken)
    {
        if (!await legacySystemRepository.ExistsAsync(legacySystemCode, cancellationToken))
        {
            return Problem(title: "Sistema legado no encontrado.",
                detail: $"El sistema legado '{legacySystemCode}' no existe o no está activo.",
                statusCode: StatusCodes.Status404NotFound);
        }

        var businessUnits = await businessUnitRepository.GetByLegacySystemAsync(legacySystemCode, cancellationToken);
        return Ok(businessUnits);
    }
}
