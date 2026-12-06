using System.Text.Json;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.ObjectPool;
using Microsoft.ML;
using Microsoft.ML.Data;
using tesis.Backend.Application.Interfaces;
using tesis.Backend.Application.Models;
using tesis.Backend.Infrastructure.Configuration;

namespace tesis.Backend.Infrastructure.MachineLearning;

/// <summary>
/// Implementación de <see cref="IIntelligentErrorClassifier"/> basada en ML.NET y modelos entrenados localmente.
/// Diseñada con seguridad de hilos (thread-safe) para entornos web concurrentes y tolerancia a fallos.
/// </summary>
public sealed class MlNetIntelligentErrorClassifier : IIntelligentErrorClassifier, IDisposable
{
    private readonly MachineLearningOptions _options;
    private readonly IErrorTextNormalizer _normalizer;
    private readonly ILogger<MlNetIntelligentErrorClassifier> _logger;
    private readonly MLContext _mlContext;
    private readonly ITransformer? _trainedModel;
    private readonly ObjectPool<PredictionEngine<ModelInput, ModelOutput>>? _enginePool;
    private readonly string[] _labels;
    private readonly string _modelVersion;
    private readonly bool _isLoaded;

    public MlNetIntelligentErrorClassifier(
        IOptions<MachineLearningOptions> options,
        IErrorTextNormalizer normalizer,
        IHostEnvironment hostEnvironment,
        ILogger<MlNetIntelligentErrorClassifier> logger)
    {
        _options = options.Value;
        _normalizer = normalizer;
        _logger = logger;
        _mlContext = new MLContext(seed: 42);
        _labels = [];
        _modelVersion = "ERRCLS-LOCAL-DEV";

        if (!_options.Enabled)
        {
            _logger.LogInformation("Componente Machine Learning desactivado por configuración.");
            _isLoaded = false;
            return;
        }

        try
        {
            var contentRoot = hostEnvironment.ContentRootPath;
            var modelFullPath = Path.IsPathRooted(_options.ModelPath)
                ? _options.ModelPath
                : Path.Combine(contentRoot, _options.ModelPath);

            var metadataFullPath = Path.IsPathRooted(_options.MetadataPath)
                ? _options.MetadataPath
                : Path.Combine(contentRoot, _options.MetadataPath);

            if (!File.Exists(modelFullPath))
            {
                _logger.LogWarning(
                    "El archivo del modelo de Machine Learning no fue encontrado en '{ModelPath}'. La clasificación inteligente operará como no disponible.",
                    modelFullPath);
                _isLoaded = false;
                return;
            }

            // Cargar modelo ML.NET
            _trainedModel = _mlContext.Model.Load(modelFullPath, out var inputSchema);

            // Intentar leer metadatos
            if (File.Exists(metadataFullPath))
            {
                try
                {
                    var metaJson = File.ReadAllText(metadataFullPath);
                    using var doc = JsonDocument.Parse(metaJson);
                    if (doc.RootElement.TryGetProperty("ModelVersion", out var mv))
                    {
                        _modelVersion = mv.GetString() ?? _modelVersion;
                    }
                    if (doc.RootElement.TryGetProperty("Labels", out var lbls) && lbls.ValueKind == JsonValueKind.Array)
                    {
                        var list = new List<string>();
                        foreach (var el in lbls.EnumerateArray())
                        {
                            var s = el.GetString();
                            if (!string.IsNullOrEmpty(s)) list.Add(s);
                        }
                        _labels = [.. list];
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "No se pudieron parsear los metadatos de '{MetadataPath}'. Se usarán etiquetas del esquema.", metadataFullPath);
                }
            }

            // Los nombres de clase se toman del propio modelo: el orden de los puntajes (Score) sigue el
            // orden de las claves del entrenamiento y no necesariamente coincide con el alfabético de los metadatos.
            var scoreColumn = _trainedModel.GetOutputSchema(inputSchema).GetColumnOrNull("Score");
            if (scoreColumn.HasValue && scoreColumn.Value.HasSlotNames())
            {
                var labelBuffer = new VBuffer<ReadOnlyMemory<char>>();
                scoreColumn.Value.GetSlotNames(ref labelBuffer);
                var modelLabels = labelBuffer.DenseValues().Select(v => v.ToString()).ToArray();
                if (modelLabels.Length > 0)
                {
                    if (_labels.Length > 0 && !_labels.SequenceEqual(modelLabels))
                    {
                        _logger.LogInformation("El orden de clases del modelo difiere del de los metadatos; se usa el del modelo.");
                    }
                    _labels = modelLabels;
                }
            }

            // Configurar ObjectPool de PredictionEngines para thread-safety de alto rendimiento
            var poolPolicy = new PredictionEnginePooledObjectPolicy(_mlContext, _trainedModel);
            var provider = new DefaultObjectPoolProvider { MaximumRetained = Environment.ProcessorCount * 2 };
            _enginePool = provider.Create(poolPolicy);

            _isLoaded = true;
            _logger.LogInformation(
                "Modelo de Machine Learning '{ModelVersion}' cargado exitosamente desde '{ModelPath}'. Clases: [{Labels}].",
                _modelVersion, modelFullPath, string.Join(", ", _labels));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al inicializar el modelo de Machine Learning en '{ModelPath}'.", _options.ModelPath);
            _isLoaded = false;
        }
    }

    public Task<IntelligentErrorPrediction> PredictAsync(IntelligentErrorInput input, CancellationToken cancellationToken = default)
    {
        if (!_isLoaded || _enginePool is null)
        {
            return Task.FromResult(new IntelligentErrorPrediction
            {
                IsAvailable = false,
                Reason = "El componente de clasificación inteligente no se encuentra disponible o no tiene un modelo entrenado cargado."
            });
        }

        if (string.IsNullOrWhiteSpace(input.OriginalErrorMessage))
        {
            return Task.FromResult(new IntelligentErrorPrediction
            {
                IsAvailable = false,
                Reason = "El documento no presenta un mensaje de error de integración para clasificar."
            });
        }

        try
        {
            var normalizedText = _normalizer.Normalize(input.OriginalErrorMessage);

            var modelInput = new ModelInput
            {
                ErrorMessage = input.OriginalErrorMessage,
                NormalizedErrorMessage = normalizedText,
                LegacySystemCode = input.LegacySystemCode ?? string.Empty,
                BusinessUnitCode = input.BusinessUnitCode ?? string.Empty,
                TransactionType = input.TransactionType ?? string.Empty,
                IntegrationOrigin = input.IntegrationOrigin ?? string.Empty,
                StgStatusRaw = input.StgStatusRaw ?? string.Empty
            };

            var engine = _enginePool.Get();
            ModelOutput output;
            try
            {
                output = engine.Predict(modelInput);
            }
            finally
            {
                _enginePool.Return(engine);
            }

            var predictedCategory = output.PredictedLabel;
            var scores = output.Score;

            // El Score de SdcaMaximumEntropy ya son probabilidades (suman 1): se usa tal cual, sin softmax.
            var probabilities = NormalizeScores(scores);

            var topPredictions = new List<TopCategoryPrediction>();
            var confidence = 0.0;

            if (_labels.Length > 0 && probabilities.Length == _labels.Length)
            {
                var pairs = _labels.Select((label, idx) => new TopCategoryPrediction
                {
                    Category = label,
                    Confidence = Math.Round(probabilities[idx], 4)
                })
                .OrderByDescending(p => p.Confidence)
                .ToList();

                topPredictions = pairs.Take(Math.Max(1, _options.TopPredictions)).ToList();

                var best = pairs.FirstOrDefault();
                if (best is not null)
                {
                    confidence = best.Confidence;
                    if (string.IsNullOrEmpty(predictedCategory))
                    {
                        predictedCategory = best.Category;
                    }
                }
            }
            else
            {
                // Fallback si no hay slot names
                if (scores.Length > 0)
                {
                    confidence = Math.Round(probabilities.Max(), 4);
                }
                topPredictions.Add(new TopCategoryPrediction
                {
                    Category = predictedCategory,
                    Confidence = confidence
                });
            }

            var needsManualReview = confidence < _options.MinConfidence;
            var warning = needsManualReview
                ? "Clasificación con baja confianza. Se recomienda revisión manual por el analista."
                : null;

            _logger.LogDebug(
                "Predicción ML ejecutada. Categoría: '{Category}', Confianza: {Confidence:P1}, RevisiónManual: {Review}",
                predictedCategory, confidence, needsManualReview);

            return Task.FromResult(new IntelligentErrorPrediction
            {
                IsAvailable = true,
                PredictedCategory = predictedCategory,
                Confidence = confidence,
                NeedsManualReview = needsManualReview,
                ModelVersion = _modelVersion,
                TopPredictions = topPredictions,
                Warning = warning
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error durante la inferencia del modelo de Machine Learning.");
            return Task.FromResult(new IntelligentErrorPrediction
            {
                IsAvailable = false,
                Reason = "Se produjo un error interno al ejecutar la clasificación inteligente."
            });
        }
    }

    /// <summary>
    /// Devuelve el Score del modelo como probabilidades. Si ya suma 1 se deja igual; si no, se divide entre la
    /// suma (mismo criterio que NormalizeScores de ModelComparison). No aplica softmax.
    /// </summary>
    private static double[] NormalizeScores(float[] scores)
    {
        if (scores.Length == 0) return [];

        var values = scores.Select(s => Math.Max(0.0, (double)s)).ToArray();
        var sum = values.Sum();

        if (sum <= 0) return scores.Select(_ => 1.0 / scores.Length).ToArray();
        if (Math.Abs(sum - 1.0) < 1e-3) return values;

        return values.Select(v => v / sum).ToArray();
    }

    public void Dispose()
    {
        // Limpieza si aplica
    }

    private sealed class PredictionEnginePooledObjectPolicy(MLContext mlContext, ITransformer model)
        : IPooledObjectPolicy<PredictionEngine<ModelInput, ModelOutput>>
    {
        public PredictionEngine<ModelInput, ModelOutput> Create() =>
            mlContext.Model.CreatePredictionEngine<ModelInput, ModelOutput>(model);

        public bool Return(PredictionEngine<ModelInput, ModelOutput> obj) => true;
    }
}
