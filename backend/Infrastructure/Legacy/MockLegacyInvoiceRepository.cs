using tesis.Backend.Application.Interfaces;
using tesis.Backend.Application.Models;
using tesis.Backend.Domain.Entities;
using tesis.Backend.Domain.ValueObjects;
using tesis.Backend.Infrastructure.Persistence.MockData;

namespace tesis.Backend.Infrastructure.Legacy;

/// <inheritdoc cref="ILegacyInvoiceRepository"/>
public sealed class MockLegacyInvoiceRepository : ILegacyInvoiceRepository
{
    public Task<IReadOnlyList<LegacyInvoice>> SearchAsync(InvoiceSearchCriteria criteria, CancellationToken cancellationToken = default)
    {
        var results = MockDataSeed.LegacyInvoices.Where(invoice =>
            string.Equals(invoice.LegacyCode, criteria.LegacySystemCode, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(invoice.BusinessUnitCode, criteria.BusinessUnitCode, StringComparison.OrdinalIgnoreCase) &&
            invoice.TransactionDate >= criteria.DateFrom &&
            invoice.TransactionDate <= criteria.DateTo);

        if (!string.IsNullOrWhiteSpace(criteria.DocumentNumber))
        {
            results = results.Where(invoice => invoice.DocumentNumber.Contains(criteria.DocumentNumber, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(criteria.CustomerIdentification))
        {
            results = results.Where(invoice => invoice.CustomerIdentification.Contains(criteria.CustomerIdentification, StringComparison.OrdinalIgnoreCase));
        }

        return Task.FromResult<IReadOnlyList<LegacyInvoice>>(results.OrderBy(invoice => invoice.TransactionDate).ToList());
    }

    public Task<LegacyInvoice?> GetAsync(InvoiceKey key, CancellationToken cancellationToken = default)
    {
        var invoice = MockDataSeed.LegacyInvoices.FirstOrDefault(i =>
            string.Equals(i.LegacyCode, key.LegacyCode, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(i.BusinessUnitCode, key.BusinessUnitCode, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(i.DocumentNumber, key.DocumentNumber, StringComparison.OrdinalIgnoreCase));

        return Task.FromResult(invoice);
    }
}
