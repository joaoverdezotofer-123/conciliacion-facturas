namespace tesis.Backend.Infrastructure.Configuration;

/// <summary>
/// Opciones de configuración para el componente de Machine Learning / IA local (Fase ML).
/// </summary>
public sealed class MachineLearningOptions
{
    public const string SectionName = "MachineLearning";

    /// <summary>Indica si el componente de Machine Learning está habilitado.</summary>
    public bool Enabled { get; set; } = false;

    /// <summary>Ruta relativa o absoluta al archivo del modelo .zip entrenado.</summary>
    public string ModelPath { get; set; } = "App_Data/MachineLearning/ErrorClassifier/error-classifier.zip";

    /// <summary>Ruta relativa o absoluta al archivo de metadatos del modelo (.json).</summary>
    public string MetadataPath { get; set; } = "App_Data/MachineLearning/ErrorClassifier/error-classifier-metadata.json";

    /// <summary>Ruta relativa o absoluta al archivo de métricas del modelo (.json).</summary>
    public string MetricsPath { get; set; } = "App_Data/MachineLearning/ErrorClassifier/error-classifier-metrics.json";

    /// <summary>Umbral mínimo de confianza para considerar una predicción como de alta confianza (por defecto 0.7).</summary>
    public double MinConfidence { get; set; } = 0.7;

    /// <summary>Número de predicciones principales (top-k) a retornar en el resultado.</summary>
    public int TopPredictions { get; set; } = 2;
}
