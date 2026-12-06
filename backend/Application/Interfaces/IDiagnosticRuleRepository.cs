using tesis.Backend.Domain.Entities;

namespace tesis.Backend.Application.Interfaces;

/// <summary>Catálogo de reglas de diagnóstico automatizado (patrón de texto -&gt; categoría/causa/acción).</summary>
public interface IDiagnosticRuleRepository
{
    Task<IReadOnlyList<DiagnosticRule>> GetActiveAsync(CancellationToken cancellationToken = default);
}
