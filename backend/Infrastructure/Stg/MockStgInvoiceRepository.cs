using tesis.Backend.Application.Interfaces;
using tesis.Backend.Domain.Entities;
using tesis.Backend.Domain.ValueObjects;
using tesis.Backend.Infrastructure.Persistence.MockData;

namespace tesis.Backend.Infrastructure.STG;

/// <inheritdoc cref="IStgInvoiceRepository"/>
public sealed class MockStgInvoiceRepository : IStgInvoiceRepository
{
    public Task<StgInvoice?> GetAsync(InvoiceKey key, DateOnly? transactionDateHint = null, CancellationToken cancellationToken = default)
    {
        var invoice = MockDataSeed.StgInvoices.FirstOrDefault(i =>
            string.Equals(i.LegacyCode, key.LegacyCode, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(i.BusinessUnitCode, key.BusinessUnitCode, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(i.DocumentNumber, key.DocumentNumber, StringComparison.OrdinalIgnoreCase));

        return Task.FromResult(invoice);
    }

    public Task<IReadOnlyList<StgInvoice>> SearchAsync(DateOnly dateFrom, DateOnly dateTo, string legacyCode, string businessUnitCode, CancellationToken cancellationToken = default)
    {
        var results = MockDataSeed.StgInvoices.Where(i =>
            string.Equals(i.LegacyCode, legacyCode, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(i.BusinessUnitCode, businessUnitCode, StringComparison.OrdinalIgnoreCase) &&
            i.TransactionDate >= dateFrom && i.TransactionDate <= dateTo)
            .ToList();

        return Task.FromResult<IReadOnlyList<StgInvoice>>(results);
    }
}
