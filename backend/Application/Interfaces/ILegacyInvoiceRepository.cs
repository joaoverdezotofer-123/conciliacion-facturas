using tesis.Backend.Application.Models;
using tesis.Backend.Domain.Entities;
using tesis.Backend.Domain.ValueObjects;

namespace tesis.Backend.Application.Interfaces;

/// <summary>
/// Repositorio del sistema LEGADO: define el UNIVERSO de facturas a analizar. La fuente real futura
/// será una consulta READ ONLY vía OPENQUERY ejecutada desde SQL Server STG hacia el sistema legado.
/// </summary>
public interface ILegacyInvoiceRepository
{
    /// <summary>
    /// Devuelve todas las facturas del legado para el sistema y unidad de negocio indicados,
    /// dentro del rango de fechas (filtros obligatorios que delimitan el universo de análisis).
    /// </summary>
    Task<IReadOnlyList<LegacyInvoice>> SearchAsync(InvoiceSearchCriteria criteria, CancellationToken cancellationToken = default);

    Task<LegacyInvoice?> GetAsync(InvoiceKey key, CancellationToken cancellationToken = default);
}
