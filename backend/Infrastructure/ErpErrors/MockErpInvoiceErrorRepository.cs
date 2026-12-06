using tesis.Backend.Application.Interfaces;
using tesis.Backend.Domain.Entities;
using tesis.Backend.Domain.ValueObjects;
using tesis.Backend.Infrastructure.Persistence.MockData;

namespace tesis.Backend.Infrastructure.ErpErrors;

/// <inheritdoc cref="IErpInvoiceErrorRepository"/>
public sealed class MockErpInvoiceErrorRepository : IErpInvoiceErrorRepository
{
    public Task<ErpInvoiceError?> GetLatestAsync(InvoiceKey key, CancellationToken cancellationToken = default)
    {
        var error = MockDataSeed.ErpInvoiceErrors
            .Where(e =>
                string.Equals(e.LegacyCode, key.LegacyCode, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(e.BusinessUnitCode, key.BusinessUnitCode, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(e.DocumentNumber, key.DocumentNumber, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(e => e.LastUpdateDate)
            .FirstOrDefault();

        return Task.FromResult(error);
    }

    public Task<IReadOnlyList<ErpInvoiceError>> SearchAsync(
        DateOnly dateFrom,
        DateOnly dateTo,
        string businessUnitCode,
        string? documentNumber = null,
        CancellationToken cancellationToken = default)
    {
        var results = MockDataSeed.ErpInvoiceErrors
            .Where(e =>
                string.Equals(e.BusinessUnitCode, businessUnitCode, StringComparison.OrdinalIgnoreCase) &&
                e.InvoiceDate >= dateFrom &&
                e.InvoiceDate <= dateTo)
            .Where(e => string.IsNullOrWhiteSpace(documentNumber) ||
                        string.Equals(e.DocumentNumber, documentNumber, StringComparison.OrdinalIgnoreCase))
            .ToList();

        return Task.FromResult<IReadOnlyList<ErpInvoiceError>>(results);
    }

    public Task<IReadOnlyList<ErpInvoiceError>> SearchByDateRangeAsync(
        DateOnly dateFrom,
        DateOnly dateTo,
        string businessUnitCode,
        CancellationToken cancellationToken = default)
    {
        // Delega a SearchAsync con documentNumber=null para traer TODOS los errores del rango
        return SearchAsync(dateFrom, dateTo, businessUnitCode, documentNumber: null, cancellationToken);
    }
}
