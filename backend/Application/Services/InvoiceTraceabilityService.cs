using tesis.Backend.Application.DTOs;
using tesis.Backend.Application.Interfaces;
using tesis.Backend.Domain.Enums;
using tesis.Backend.Domain.Rules;
using tesis.Backend.Domain.ValueObjects;

namespace tesis.Backend.Application.Services;

/// <inheritdoc cref="IInvoiceTraceabilityService"/>
public sealed class InvoiceTraceabilityService(
    ILegacyInvoiceRepository legacyInvoiceRepository,
    IStgInvoiceRepository stgInvoiceRepository,
    IErpInvoiceErrorRepository erpInvoiceErrorRepository,
    IInvoiceMatchingService invoiceMatchingService) : IInvoiceTraceabilityService
{
    public async Task<InvoiceTraceDto?> GetTraceAsync(InvoiceKey key, CancellationToken cancellationToken = default)
    {
        var legacy = await legacyInvoiceRepository.GetAsync(key, cancellationToken);

        if (legacy is null)
        {
            return null;
        }

        var legacyStage = new InvoiceStageDto
        {
            Found = true,
            Status = StageStatus.Ok,
            Date = legacy.TransactionDate,
            Identifier = legacy.DocumentNumber,
            Message = $"Documento encontrado en {legacy.LegacyCode} / {legacy.BusinessUnitName}."
        };

        var stg = await stgInvoiceRepository.GetAsync(key, legacy.TransactionDate, cancellationToken);
        var stgStage = stg is null
            ? new InvoiceStageDto { Found = false, Status = StageStatus.NotFound, Message = "La factura no ha sido extraída a STG." }
            : new InvoiceStageDto
            {
                Found = true,
                Status = StageStatus.Ok,
                Date = stg.LoadDate,
                Identifier = stg.Id,
                Message = $"Extraída a STG (estado crudo: {stg.StgStatusRaw})."
            };

        var error = await erpInvoiceErrorRepository.GetLatestAsync(key, cancellationToken);
        var erp = await invoiceMatchingService.FindErpInvoiceAsync(key, cancellationToken);

        var errorStage = error is null
            ? new InvoiceStageDto { Found = false, Status = StageStatus.NotFound, Message = "No existe error BI registrado." }
            : new InvoiceStageDto
            {
                Found = true,
                Status = StageStatus.Error,
                Date = DateOnly.FromDateTime(error.LastUpdateDate.Date),
                Message = error.OriginalErrorMessage
            };

        var erpStage = erp is null
            ? new InvoiceStageDto { Found = false, Status = StageStatus.NotFound, Message = "No existe documento en ERP en la nube." }
            : new InvoiceStageDto
            {
                Found = true,
                Status = StageStatus.Ok,
                Date = erp.TransactionDate,
                Identifier = erp.ErpTransactionNumber,
                Message = $"Encontrado en ERP en la nube (organización: {erp.Organization})."
            };

        var baseStatus = InvoiceStatusCalculator.Calculate(existsInStg: stg is not null, existsInErp: erp is not null, hasErpError: error is not null);

        string? failureStage = baseStatus switch
        {
            InvoiceFinalStatus.NotExtracted => "Legado -> STG",
            InvoiceFinalStatus.Error => "STG -> Integración -> ERP en la nube",
            InvoiceFinalStatus.NotAvailable => "STG -> ERP en la nube",
            _ => null
        };

        return new InvoiceTraceDto
        {
            LegacySystemCode = key.LegacyCode,
            BusinessUnitCode = key.BusinessUnitCode,
            DocumentNumber = key.DocumentNumber,
            Legacy = legacyStage,
            Stg = stgStage,
            Error = errorStage,
            Erp = erpStage,
            FinalStatus = baseStatus, // null cuando existe en ERP: el estado definitivo se resuelve en /reconciliation
            FailureStage = failureStage
        };
    }
}
