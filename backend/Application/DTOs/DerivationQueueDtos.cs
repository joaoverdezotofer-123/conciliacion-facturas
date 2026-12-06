namespace tesis.Backend.Application.DTOs;

/// <summary>Factura con error de integración en la bandeja de derivación, ya clasificada por el ML.</summary>
public sealed class DerivationQueueItemDto
{
    public required string LegacySystemCode { get; init; }
    public required string BusinessUnitCode { get; init; }
    public required string BusinessUnitName { get; init; }
    public required string DocumentNumber { get; init; }
    public required string TransactionType { get; init; }
    public required DateOnly TransactionDate { get; init; }
    public required string CustomerName { get; init; }
    public required decimal LegacyAmount { get; init; }
    public required string ErrorMessage { get; init; }

    /// <summary>false si el modelo ML no está disponible; en ese caso no hay categoría ni área sugerida.</summary>
    public bool PredictionAvailable { get; init; }
    public string? PredictedCategory { get; init; }
    public double Confidence { get; init; }
    public bool NeedsManualReview { get; init; }
    public string? ModelVersion { get; init; }

    /// <summary>Área de la matriz paramétrica (ErrorCategoryAreas) para la categoría predicha.</summary>
    public string? SuggestedAreaName { get; init; }

    /// <summary>Decisión vigente del usuario; null si está pendiente.</summary>
    public ErrorAreaDerivationDto? Derivation { get; init; }
}

/// <summary>Indicadores de la bandeja para el rango consultado.</summary>
public sealed class DerivationQueueSummaryDto
{
    public int TotalErrors { get; init; }
    public int Pending { get; init; }
    public int Confirmed { get; init; }
    public int Reassigned { get; init; }

    /// <summary>Confirmadas / (confirmadas + reasignadas). Null si aún no hay decisiones.</summary>
    public double? AcceptanceRate { get; init; }

    /// <summary>Cantidad de facturas por área final (o sugerida si está pendiente).</summary>
    public IReadOnlyList<AreaCountDto> ByArea { get; init; } = [];
}

public sealed class AreaCountDto
{
    public required string AreaName { get; init; }
    public int Count { get; init; }
}

public sealed class DerivationQueueDto
{
    public IReadOnlyList<DerivationQueueItemDto> Items { get; init; } = [];
    public required DerivationQueueSummaryDto Summary { get; init; }
}

/// <summary>Una decisión dentro de una confirmación en lote desde la bandeja.</summary>
public sealed class BulkErrorAreaDerivationItemDto
{
    public string LegacySystemCode { get; init; } = string.Empty;
    public string BusinessUnitCode { get; init; } = string.Empty;
    public string DocumentNumber { get; init; } = string.Empty;
    public string? PredictedCategory { get; init; }
    public double? Confidence { get; init; }
    public string? ModelVersion { get; init; }
    public string SuggestedAreaName { get; init; } = string.Empty;
    public string FinalAreaName { get; init; } = string.Empty;
    public string? Comment { get; init; }
}

/// <summary>Resultado de una decisión guardada en lote.</summary>
public sealed class BulkErrorAreaDerivationResultDto
{
    public required string LegacySystemCode { get; init; }
    public required string BusinessUnitCode { get; init; }
    public required string DocumentNumber { get; init; }
    public required ErrorAreaDerivationDto Derivation { get; init; }
}
