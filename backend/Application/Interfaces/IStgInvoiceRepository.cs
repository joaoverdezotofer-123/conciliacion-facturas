using tesis.Backend.Domain.Entities;
using tesis.Backend.Domain.ValueObjects;

namespace tesis.Backend.Application.Interfaces;

/// <summary>
/// Repositorio de STG. STG NO define el universo; solamente permite determinar si una factura
/// del legado ya fue EXTRAÍDA. El matching siempre se realiza mediante <see cref="InvoiceKey"/>
/// (Legado + Unidad de negocio + Documento), nunca solamente por número de documento.
/// </summary>
public interface IStgInvoiceRepository
{
    /// <summary>
    /// <paramref name="transactionDateHint"/>: fecha de transacción del legado (si se conoce, p. ej.
    /// porque ya se obtuvo el <c>LegacyInvoice</c>), usada por la implementación real para acotar el
    /// rango de fecha que exige el procedimiento almacenado de STG (que trabaja por rango, no por
    /// documento puntual). Si es <c>null</c>, la implementación real usa una ventana amplia por
    /// defecto (ver <c>Stg:DefaultLookbackDays</c> en appsettings.json).
    /// </summary>
    Task<StgInvoice?> GetAsync(InvoiceKey key, DateOnly? transactionDateHint = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Trae TODAS las facturas de STG en un rango de fechas (para un legado/unidad de negocio dados)
    /// en UNA sola consulta remota, en vez de invocar <see cref="GetAsync"/> una vez por cada factura
    /// del legado (patrón N+1 que resultaba en cientos de llamadas remotas secuenciales al SP de STG
    /// y causaba timeouts al buscar/exportar rangos con muchas facturas). Pensado para que el
    /// llamador arme un diccionario en memoria por <see cref="InvoiceKey"/> y lo consulte localmente.
    /// </summary>
    Task<IReadOnlyList<StgInvoice>> SearchAsync(DateOnly dateFrom, DateOnly dateTo, string legacyCode, string businessUnitCode, CancellationToken cancellationToken = default);
}
