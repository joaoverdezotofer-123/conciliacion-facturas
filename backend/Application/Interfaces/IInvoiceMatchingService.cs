using tesis.Backend.Domain.Entities;
using tesis.Backend.Domain.ValueObjects;

namespace tesis.Backend.Application.Interfaces;

/// <summary>
/// Resuelve la organización ERP correspondiente a una unidad de negocio y localiza el documento ERP
/// (si existe) evitando cruzar accidentalmente documentos pertenecientes a otras organizaciones.
/// </summary>
public interface IInvoiceMatchingService
{
    Task<string?> ResolveErpOrganizationAsync(string legacySystemCode, string businessUnitCode, CancellationToken cancellationToken = default);

    Task<ErpInvoice?> FindErpInvoiceAsync(InvoiceKey key, CancellationToken cancellationToken = default);

    /// <summary>
    /// Trae en una sola consulta remota TODOS los documentos ERP de la organización dada dentro de
    /// [<paramref name="dateFrom"/>, <paramref name="dateTo"/>] (ver <see cref="IErpInvoiceRepository.SearchAsync"/>) y
    /// devuelve un diccionario por número de documento (ignorando mayúsculas/minúsculas). Si
    /// <paramref name="erpOrganizationName"/> es null, devuelve un diccionario vacío.
    /// </summary>
    Task<IReadOnlyDictionary<string, ErpInvoice>> PrefetchErpInvoicesAsync(
        string? erpOrganizationName, DateOnly dateFrom, DateOnly dateTo, CancellationToken cancellationToken = default);

    /// <summary>
    /// Resuelve el valor ERP equivalente al tipo de documento del legado (factura fiscal vs. no fiscal,
    /// u otras equivalencias parametrizadas). Si no existe mapeo activo, devuelve <paramref name="legacyDocumentType"/>
    /// tal cual, para permitir comparación directa como respaldo.
    /// </summary>
    Task<string> ResolveExpectedErpDocumentTypeAsync(string legacySystemCode, string legacyDocumentType, CancellationToken cancellationToken = default);
}
