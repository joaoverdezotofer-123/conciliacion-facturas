namespace tesis.Backend.Application.DTOs;

/// <summary>Conteo de facturas por estado final, usado en el dashboard.</summary>
public sealed class DashboardCounterDto
{
    public required int TotalLegacy { get; init; }
    public required int ExtractedToStg { get; init; }
    public required int NotExtracted { get; init; }
    public required int Reconciled { get; init; }
    public required int Inconsistent { get; init; }
    public required int Error { get; init; }
    public required int NotAvailable { get; init; }
}

/// <summary>Conteo de facturas agrupadas por categoría de error.</summary>
public sealed class DashboardCategoryCountDto
{
    public required string Category { get; init; }
    public required int Count { get; init; }
}

/// <summary>Resumen general del dashboard principal, opcionalmente filtrado por sistema/unidad/período.</summary>
public sealed class DashboardSummaryDto
{
    public required DashboardCounterDto Counters { get; init; }
    public required IReadOnlyList<DashboardCategoryCountDto> TopErrorCategories { get; init; }
    public required IReadOnlyList<InvoiceSummaryDto> RecentErrors { get; init; }
    
    /// <summary>Porcentaje de tasa de conciliación (reconciled / total).</summary>
    public decimal ConciliationRate { get; set; }
    
    /// <summary>Cantidad de documentos pendientes de reproceso.</summary>
    public int PendingReprocessing { get; set; }
    
    /// <summary>Unidad de negocio con más errores.</summary>
    public string? CriticalBusinessUnit { get; set; }
    
    /// <summary>Última vez que se sincronizó con BI (ISO 8601).</summary>
    public DateTime? LastErpSync { get; set; }
    
    /// <summary>Primer día del rango de fechas (fecha de la transacción) que resume el dashboard.</summary>
    public DateOnly DateFrom { get; set; }

    /// <summary>Último día del rango de fechas que resume el dashboard.</summary>
    public DateOnly DateTo { get; set; }

    /// <summary>
    /// Documentos procesados: los generados en los sistemas legados dentro del rango. No incluye los que
    /// existen solo en el ERP (ver <see cref="ExistsOnlyInErp"/>).
    /// </summary>
    public int GeneratedInLegacy { get; set; }

    /// <summary>Documentos generados en el legado que ya fueron enviados al ERP (existen en ERP en la nube).</summary>
    public int SentToErp { get; set; }

    /// <summary>Documentos que existen en el ERP pero no en el legado del rango (no se generaron en un legado).</summary>
    public int ExistsOnlyInErp { get; set; }

    /// <summary>Alias conservado por compatibilidad: igual a <see cref="GeneratedInLegacy"/> (ya no es "de la semana").</summary>
    public int ProcessedThisWeek { get; set; }
}
