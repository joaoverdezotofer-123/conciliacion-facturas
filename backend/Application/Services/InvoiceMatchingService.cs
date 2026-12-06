using tesis.Backend.Application.Interfaces;
using tesis.Backend.Domain.Entities;
using tesis.Backend.Domain.ValueObjects;

namespace tesis.Backend.Application.Services;

/// <inheritdoc cref="IInvoiceMatchingService"/>
public sealed class InvoiceMatchingService(
    IBusinessUnitRepository businessUnitRepository,
    IErpInvoiceRepository erpInvoiceRepository,
    IDocumentTypeMappingRepository documentTypeMappingRepository) : IInvoiceMatchingService
{
    public Task<string?> ResolveErpOrganizationAsync(string legacySystemCode, string businessUnitCode, CancellationToken cancellationToken = default)
        => businessUnitRepository.ResolveErpOrganizationAsync(legacySystemCode, businessUnitCode, cancellationToken);

    public async Task<string> ResolveExpectedErpDocumentTypeAsync(string legacySystemCode, string legacyDocumentType, CancellationToken cancellationToken = default)
    {
        var mappedValue = await documentTypeMappingRepository.ResolveErpValueAsync(legacySystemCode, legacyDocumentType, cancellationToken);
        // Sin mapeo parametrizado: se compara el valor crudo tal como llega del legado (respaldo, sección 21).
        return mappedValue ?? legacyDocumentType;
    }

    public async Task<ErpInvoice?> FindErpInvoiceAsync(InvoiceKey key, CancellationToken cancellationToken = default)
    {
        var erpOrganization = await ResolveErpOrganizationAsync(key.LegacyCode, key.BusinessUnitCode, cancellationToken);

        if (erpOrganization is null)
        {
            // La unidad de negocio no está parametrizada: no es posible determinar la organización ERP.
            return null;
        }

        return await erpInvoiceRepository.GetAsync(key.DocumentNumber, erpOrganization, key.TransactionDateHint, cancellationToken);
    }

    public async Task<IReadOnlyDictionary<string, ErpInvoice>> PrefetchErpInvoicesAsync(
        string? erpOrganizationName, DateOnly dateFrom, DateOnly dateTo, CancellationToken cancellationToken = default)
    {
        if (erpOrganizationName is null)
        {
            return new Dictionary<string, ErpInvoice>(StringComparer.OrdinalIgnoreCase);
        }

        var erpInvoices = await erpInvoiceRepository.SearchAsync(dateFrom, dateTo, erpOrganizationName, cancellationToken);

        var lookup = new Dictionary<string, ErpInvoice>(StringComparer.OrdinalIgnoreCase);
        foreach (var erp in erpInvoices)
        {
            // Si hay más de una fila para el mismo documento (no debería), se conserva la más reciente.
            if (!lookup.TryGetValue(erp.DocumentNumber, out var existing) || erp.TransactionDate >= existing.TransactionDate)
            {
                lookup[erp.DocumentNumber] = erp;
            }
        }

        return lookup;
    }
}
