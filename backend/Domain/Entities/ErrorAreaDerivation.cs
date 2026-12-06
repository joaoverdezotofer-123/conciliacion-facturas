namespace tesis.Backend.Domain.Entities;

/// <summary>
/// Decisión humana de derivación (human-in-the-loop) sobre el área sugerida por el clasificador ML
/// para atender el error de integración de una factura. Registra qué área sugirió el sistema, cuál
/// eligió finalmente el usuario y si aceptó o reasignó la sugerencia. Es histórica: cada nueva
/// decisión sobre la misma factura agrega un registro (la vigente es la más reciente), lo que permite
/// medir la tasa de aceptación de la derivación asistida.
/// </summary>
/// <summary>Valores válidos de <see cref="ErrorAreaDerivation.DecisionMode"/>.</summary>
public static class DecisionModes
{
    public const string Individual = "Individual";
    public const string Batch = "Lote";
}

public sealed class ErrorAreaDerivation
{
    public int Id { get; set; }

    public required string LegacySystemCode { get; set; }
    public required string BusinessUnitCode { get; set; }
    public required string DocumentNumber { get; set; }

    /// <summary>Categoría predicha por el modelo ML al momento de la decisión.</summary>
    public string? PredictedCategory { get; set; }

    /// <summary>Confianza (0..1) de la predicción al momento de la decisión.</summary>
    public double? Confidence { get; set; }

    /// <summary>Versión del modelo que generó la predicción.</summary>
    public string? ModelVersion { get; set; }

    /// <summary>Área sugerida por la matriz paramétrica (ErrorCategoryAreas) para la categoría predicha.</summary>
    public required string SuggestedAreaName { get; set; }

    /// <summary>Área elegida finalmente por el usuario.</summary>
    public required string FinalAreaName { get; set; }

    /// <summary>true si el usuario confirmó el área sugerida; false si la reasignó.</summary>
    public bool WasAccepted { get; set; }

    /// <summary>Motivo opcional de la reasignación.</summary>
    public string? Comment { get; set; }

    /// <summary>Cómo se registró la decisión: "Individual" (una factura) o "Lote" (bandeja de derivación).</summary>
    public string DecisionMode { get; set; } = DecisionModes.Individual;

    public Guid DecidedByUserId { get; set; }
    public required string DecidedByEmail { get; set; }
    public DateTimeOffset DecidedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}
