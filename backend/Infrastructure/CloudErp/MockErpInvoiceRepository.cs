using tesis.Backend.Application.Interfaces;
using tesis.Backend.Domain.Entities;
using tesis.Backend.Infrastructure.Persistence.MockData;

namespace tesis.Backend.Infrastructure.CloudErp;

/// <inheritdoc cref="IErpInvoiceRepository"/>
public sealed class MockErpInvoiceRepository : IErpInvoiceRepository
{
    public Task<ErpInvoice?> GetAsync(string documentNumber, string erpOrganizationName, DateOnly? transactionDateHint = null, CancellationToken cancellationToken = default)
    {
        var invoice = MockDataSeed.ErpInvoices.FirstOrDefault(i =>
            string.Equals(i.DocumentNumber, documentNumber, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(i.Organization, erpOrganizationName, StringComparison.OrdinalIgnoreCase));

        return Task.FromResult(invoice);
    }

    public Task<IReadOnlyList<ErpInvoice>> SearchAsync(DateOnly dateFrom, DateOnly dateTo, string erpOrganizationName, CancellationToken cancellationToken = default)
    {
        IReadOnlyList<ErpInvoice> invoices = MockDataSeed.ErpInvoices
            .Where(i => string.Equals(i.Organization, erpOrganizationName, StringComparison.OrdinalIgnoreCase)
                        && i.TransactionDate >= dateFrom && i.TransactionDate <= dateTo)
            .ToList();

        return Task.FromResult(invoices);
    }
}
