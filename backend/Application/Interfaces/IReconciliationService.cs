using tesis.Backend.Application.DTOs;
using tesis.Backend.Domain.ValueObjects;

namespace tesis.Backend.Application.Interfaces;

/// <summary>
/// Caso de uso del motor de conciliación. La conciliación siempre es LEGADO vs ERP
/// (nunca STG vs ERP: STG solamente participa en trazabilidad y reprocesamiento).
/// </summary>
public interface IReconciliationService
{
    Task<ReconciliationResultDto?> ReconcileAsync(InvoiceKey key, CancellationToken cancellationToken = default);
}
