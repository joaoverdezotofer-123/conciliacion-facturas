using tesis.Backend.Domain.Entities;

namespace tesis.Backend.Application.Interfaces;

/// <summary>
/// Repositorio de documentos confirmados en ERP en la nube (fuente conceptual: reporte BI
/// de documentos ERP). El documento se localiza mediante número de documento + la organización ERP
/// correspondiente a la unidad de negocio (ver <see cref="IBusinessUnitRepository.ResolveErpOrganizationAsync"/>),
/// para evitar cruzar accidentalmente documentos de otras organizaciones.
/// </summary>
public interface IErpInvoiceRepository
{
    Task<ErpInvoice?> GetAsync(string documentNumber, string erpOrganizationName, DateOnly? transactionDateHint = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Trae TODOS los documentos ERP en un rango de fechas para una organización dada, en UNA sola
    /// consulta remota (reporte BI), en vez de invocar <see cref="GetAsync"/> una vez por cada
    /// factura del legado (mismo patrón N+1 ya corregido para STG, ver <see cref="IStgInvoiceRepository.SearchAsync"/>).
    /// Pensado para que el llamador arme un diccionario en memoria por número de documento.
    /// </summary>
    Task<IReadOnlyList<ErpInvoice>> SearchAsync(DateOnly dateFrom, DateOnly dateTo, string erpOrganizationName, CancellationToken cancellationToken = default);
}
