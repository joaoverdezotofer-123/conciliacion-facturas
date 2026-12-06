using tesis.Backend.Application.DTOs;
using tesis.Backend.Domain.ValueObjects;

namespace tesis.Backend.Application.Interfaces;

/// <summary>
/// Caso de uso de diagnóstico automatizado basado en reglas. En el futuro podrá extenderse
/// agregando una implementación IAiDiagnosticService sin modificar el resto del sistema.
/// </summary>
public interface IErrorDiagnosticService
{
    Task<DiagnosticResultDto> DiagnoseAsync(InvoiceKey key, CancellationToken cancellationToken = default);

    DiagnosticResultDto DiagnoseFromErrorText(string errorText, IReadOnlyList<Domain.Entities.DiagnosticRule> activeRules);
}
