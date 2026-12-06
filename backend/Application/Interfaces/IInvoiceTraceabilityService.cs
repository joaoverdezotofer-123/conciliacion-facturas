using tesis.Backend.Application.DTOs;
using tesis.Backend.Domain.ValueObjects;

namespace tesis.Backend.Application.Interfaces;

/// <summary>Caso de uso de trazabilidad completa de una factura (Legado -&gt; STG -&gt; Error BI -&gt; ERP).</summary>
public interface IInvoiceTraceabilityService
{
    Task<InvoiceTraceDto?> GetTraceAsync(InvoiceKey key, CancellationToken cancellationToken = default);
}
