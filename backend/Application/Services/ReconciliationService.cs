using tesis.Backend.Application.DTOs;
using tesis.Backend.Application.Interfaces;
using tesis.Backend.Domain.Enums;
using tesis.Backend.Domain.Rules;
using tesis.Backend.Domain.ValueObjects;

namespace tesis.Backend.Application.Services;

/// <inheritdoc cref="IReconciliationService"/>
public sealed class ReconciliationService(
    ILegacyInvoiceRepository legacyInvoiceRepository,
    IStgInvoiceRepository stgInvoiceRepository,
    IErpInvoiceErrorRepository erpInvoiceErrorRepository,
    IInvoiceMatchingService invoiceMatchingService) : IReconciliationService
{
    public async Task<ReconciliationResultDto?> ReconcileAsync(InvoiceKey key, CancellationToken cancellationToken = default)
    {
        var legacy = await legacyInvoiceRepository.GetAsync(key, cancellationToken);

        if (legacy is null)
        {
            return null;
        }

        var legacyData = new Dictionary<string, string>
        {
            ["Documento"] = legacy.DocumentNumber,
            ["Unidad de negocio"] = $"{legacy.BusinessUnitName} ({legacy.BusinessUnitCode})",
            ["Fecha"] = legacy.TransactionDate.ToString("yyyy-MM-dd"),
            ["Total"] = legacy.TotalAmount.ToString("0.00"),
            ["Tipo"] = legacy.TransactionType
        };

        var erp = await invoiceMatchingService.FindErpInvoiceAsync(key, cancellationToken);

        if (erp is null)
        {
            // No hay evidencia en ERP: el estado se determina por STG / Error BI (nunca "conciliada").
            var stg = await stgInvoiceRepository.GetAsync(key, legacy.TransactionDate, cancellationToken);
            var error = await erpInvoiceErrorRepository.GetLatestAsync(key, cancellationToken);
            var baseStatus = InvoiceStatusCalculator.Calculate(existsInStg: stg is not null, existsInErp: false, hasErpError: error is not null)
                ?? InvoiceFinalStatus.NotAvailable;

            return new ReconciliationResultDto
            {
                LegacySystemCode = key.LegacyCode,
                BusinessUnitCode = key.BusinessUnitCode,
                DocumentNumber = key.DocumentNumber,
                IsReconciled = false,
                Status = baseStatus,
                LegacyData = legacyData,
                ErpData = null,
                Differences = []
            };
        }

        var erpOrganizationName = await invoiceMatchingService.ResolveErpOrganizationAsync(key.LegacyCode, key.BusinessUnitCode, cancellationToken);
        var expectedErpDocumentType = await invoiceMatchingService.ResolveExpectedErpDocumentTypeAsync(key.LegacyCode, legacy.TransactionType, cancellationToken);
        var (isReconciled, fields) = InvoiceReconciliationComparer.Compare(legacy, erp, erpOrganizationName, expectedErpDocumentType);

        var erpData = new Dictionary<string, string>
        {
            ["Documento"] = erp.DocumentNumber,
            ["Organización"] = erp.Organization,
            ["Fecha"] = erp.TransactionDate.ToString("yyyy-MM-dd"),
            ["Total"] = erp.Total.ToString("0.00"),
            ["Tipo"] = erp.DocumentType,
            ["TRX Number"] = erp.ErpTransactionNumber
        };

        var differences = fields
            .Select(f => new ReconciliationFieldDto { Field = f.Field, LegacyValue = f.LegacyValue, ErpValue = f.ErpValue, Match = f.Match, Note = f.Note })
            .ToList();

        return new ReconciliationResultDto
        {
            LegacySystemCode = key.LegacyCode,
            BusinessUnitCode = key.BusinessUnitCode,
            DocumentNumber = key.DocumentNumber,
            IsReconciled = isReconciled,
            Status = isReconciled ? InvoiceFinalStatus.Reconciled : InvoiceFinalStatus.Inconsistent,
            LegacyData = legacyData,
            ErpData = erpData,
            Differences = differences
        };
    }
}
