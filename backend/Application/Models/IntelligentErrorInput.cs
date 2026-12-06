namespace tesis.Backend.Application.Models;

/// <summary>
/// Datos de entrada no sensibles para el componente de clasificación inteligente de errores.
/// </summary>
public sealed class IntelligentErrorInput
{
    /// <summary>Mensaje original del error tal como vino del reporte o sistema de integración.</summary>
    public required string OriginalErrorMessage { get; init; }

    /// <summary>Código del sistema legado emisor (opcional, ej: "LEGACY_SYS").</summary>
    public string? LegacySystemCode { get; init; }

    /// <summary>Código de la unidad de negocio (opcional, ej: "01", "03").</summary>
    public string? BusinessUnitCode { get; init; }

    /// <summary>Tipo de transacción (opcional, ej: "Factura Fiscal", "NC_Fiscal").</summary>
    public string? TransactionType { get; init; }

    /// <summary>Origen de la integración (opcional, ej: "Integracion_Origen").</summary>
    public string? IntegrationOrigin { get; init; }

    /// <summary>Estado crudo registrado en STG (opcional, ej: "P", "E", "C").</summary>
    public string? StgStatusRaw { get; init; }
}
