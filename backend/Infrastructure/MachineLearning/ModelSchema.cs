using Microsoft.ML.Data;

namespace tesis.Backend.Infrastructure.MachineLearning;

/// <summary>
/// Estructura de entrada para el modelo ML.NET de clasificación de errores.
/// </summary>
public class ModelInput
{
    [LoadColumn(0)]
    public string ErrorMessage { get; set; } = string.Empty;

    [LoadColumn(1)]
    public string LegacySystemCode { get; set; } = string.Empty;

    [LoadColumn(2)]
    public string BusinessUnitCode { get; set; } = string.Empty;

    [LoadColumn(3)]
    public string TransactionType { get; set; } = string.Empty;

    [LoadColumn(4)]
    public string IntegrationOrigin { get; set; } = string.Empty;

    [LoadColumn(5)]
    public string StgStatusRaw { get; set; } = string.Empty;

    [LoadColumn(6)]
    public string OccurredAt { get; set; } = string.Empty;

    [LoadColumn(7)]
    public string Label { get; set; } = string.Empty;

    /// <summary>Texto normalizado preprocesado con tokens.</summary>
    public string NormalizedErrorMessage { get; set; } = string.Empty;
}

/// <summary>
/// Estructura de salida producida por el modelo ML.NET.
/// </summary>
public class ModelOutput
{
    [ColumnName("PredictedLabel")]
    public string PredictedLabel { get; set; } = string.Empty;

    [ColumnName("Score")]
    public float[] Score { get; set; } = [];
}
