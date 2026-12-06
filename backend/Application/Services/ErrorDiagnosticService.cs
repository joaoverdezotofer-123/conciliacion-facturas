using tesis.Backend.Application.DTOs;
using tesis.Backend.Application.Interfaces;
using tesis.Backend.Common.Extensions;
using tesis.Backend.Domain.Entities;
using tesis.Backend.Domain.Enums;
using tesis.Backend.Domain.ValueObjects;

namespace tesis.Backend.Application.Services;

/// <inheritdoc cref="IErrorDiagnosticService"/>
public sealed class ErrorDiagnosticService(
    IDiagnosticRuleRepository diagnosticRuleRepository,
    IErpInvoiceErrorRepository erpInvoiceErrorRepository) : IErrorDiagnosticService
{
    public async Task<DiagnosticResultDto> DiagnoseAsync(InvoiceKey key, CancellationToken cancellationToken = default)
    {
        var error = await erpInvoiceErrorRepository.GetLatestAsync(key, cancellationToken);

        if (error is null)
        {
            return new DiagnosticResultDto
            {
                OriginalError = string.Empty,
                HasMatch = false,
                Category = "NO_ERROR",
                Description = "No se encontraron errores del ERP registrados para esta factura.",
                ProbableCause = "N/A",
                RecommendedAction = "No se requiere ninguna acción.",
                Severity = ErrorSeverity.Low,
                AllowsReprocessing = false,
                MatchedRule = null
            };
        }

        var activeRules = await diagnosticRuleRepository.GetActiveAsync(cancellationToken);
        return DiagnoseFromErrorText(error.OriginalErrorMessage, activeRules);
    }

    public DiagnosticResultDto DiagnoseFromErrorText(string errorText, IReadOnlyList<DiagnosticRule> activeRules)
    {
        var matchedRule = activeRules.FirstOrDefault(rule => errorText.ContainsIgnoreCase(rule.Pattern));

        if (matchedRule is null)
        {
            return new DiagnosticResultDto
            {
                OriginalError = errorText,
                HasMatch = false,
                Category = "UNKNOWN",
                Description = "El error no coincide con ninguna regla del catálogo actual.",
                ProbableCause = "Causa no identificada automáticamente.",
                RecommendedAction = "Revisar manualmente. Aún no existe diagnóstico automatizado por IA para este tipo de error.",
                Severity = ErrorSeverity.Medium,
                AllowsReprocessing = false,
                MatchedRule = null
            };
        }

        return new DiagnosticResultDto
        {
            OriginalError = errorText,
            HasMatch = true,
            Category = matchedRule.Category,
            Description = matchedRule.Description,
            ProbableCause = matchedRule.ProbableCause,
            RecommendedAction = matchedRule.RecommendedAction,
            Severity = matchedRule.Severity,
            AllowsReprocessing = matchedRule.AllowsReprocessing,
            MatchedRule = matchedRule.Pattern
        };
    }
}
