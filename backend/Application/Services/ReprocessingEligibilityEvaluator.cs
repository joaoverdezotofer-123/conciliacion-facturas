using tesis.Backend.Application.Interfaces;
using tesis.Backend.Common.Extensions;
using tesis.Backend.Domain.Entities;

namespace tesis.Backend.Application.Services;

/// <summary>
/// Evalúa si una factura puede reprocesarse, aplicando las mismas reglas tanto para el resumen
/// de búsqueda (columna "Acciones") como para la validación explícita de reprocesamiento
/// individual o masivo. El backend siempre calcula esto: Angular nunca decide.
/// </summary>
public static class ReprocessingEligibilityEvaluator
{
    public sealed record Result(bool CanReprocess, IReadOnlyList<string> Validations, IReadOnlyList<string> BlockingReasons);

    public static async Task<Result> EvaluateAsync(bool existsInStg, bool existsInErp, ErpInvoiceError? error,
        IDiagnosticRuleRepository diagnosticRuleRepository, CancellationToken cancellationToken = default)
    {
        // Solo se leen las reglas cuando hay un error que cruzar con ellas (igual que antes).
        IReadOnlyList<DiagnosticRule> activeRules = error is null
            ? Array.Empty<DiagnosticRule>()
            : await diagnosticRuleRepository.GetActiveAsync(cancellationToken);

        return Evaluate(existsInStg, existsInErp, error, activeRules);
    }

    /// <summary>
    /// Misma evaluación que <see cref="EvaluateAsync"/>, pero con las reglas activas ya cargadas. Se usa en
    /// las búsquedas en lote para leer las reglas una sola vez en vez de una vez por factura con error.
    /// </summary>
    public static Result Evaluate(bool existsInStg, bool existsInErp, ErpInvoiceError? error,
        IReadOnlyList<DiagnosticRule> activeRules)
    {
        var validations = new List<string>();
        var blockingReasons = new List<string>();

        // La factura siempre existe en legado en este punto (es el universo de análisis).
        validations.Add("La factura existe en el sistema legado.");

        if (!existsInStg)
        {
            blockingReasons.Add("La factura no ha sido extraída a STG.");
        }
        else
        {
            validations.Add("La factura fue extraída a STG.");
        }

        if (existsInErp)
        {
            blockingReasons.Add("La factura ya existe actualmente en ERP en la nube; no requiere reproceso.");
        }
        else
        {
            validations.Add("La factura no existe actualmente en ERP en la nube.");
        }

        if (error is not null)
        {
            if (error.OriginalErrorMessage.ContainsIgnoreCase("already exists"))
            {
                blockingReasons.Add("La factura está marcada como duplicada; no debe reprocesarse.");
            }
            else
            {
                validations.Add("La factura no está marcada como duplicada.");
            }

            var matchedRule = activeRules.FirstOrDefault(rule => error.OriginalErrorMessage.ContainsIgnoreCase(rule.Pattern));

            if (matchedRule is not null && !matchedRule.AllowsReprocessing)
            {
                blockingReasons.Add($"La regla de diagnóstico '{matchedRule.Category}' no permite el reprocesamiento.");
            }
            else if (matchedRule is not null)
            {
                validations.Add($"La regla de diagnóstico '{matchedRule.Category}' permite el reprocesamiento.");
            }
        }

        // Fase 1.1: no existe todavía un mecanismo real de bloqueo de procesamiento activo concurrente.
        validations.Add("No existe procesamiento activo concurrente registrado (simulado).");

        return new Result(blockingReasons.Count == 0, validations, blockingReasons);
    }
}
