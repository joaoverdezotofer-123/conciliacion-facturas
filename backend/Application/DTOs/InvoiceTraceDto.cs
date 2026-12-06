using tesis.Backend.Domain.Enums;

namespace tesis.Backend.Application.DTOs;

/// <summary>
/// Trazabilidad completa de una factura a través de las etapas: Legado -&gt; STG -&gt; Integración/Error -&gt; ERP.
/// </summary>
public sealed class InvoiceTraceDto
{
    public required string LegacySystemCode { get; init; }
    public required string BusinessUnitCode { get; init; }
    public required string DocumentNumber { get; init; }
    public required InvoiceStageDto Legacy { get; init; }
    public required InvoiceStageDto Stg { get; init; }
    public required InvoiceStageDto Error { get; init; }
    public required InvoiceStageDto Erp { get; init; }

    /// <summary>Estado final. Nulo únicamente si el documento ni siquiera existe en el legado (caso teórico, no debería ocurrir en la práctica).</summary>
    public InvoiceFinalStatus? FinalStatus { get; init; }
    public string? FailureStage { get; init; }
}
