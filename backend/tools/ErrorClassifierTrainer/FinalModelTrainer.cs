using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.ML;
using Microsoft.ML.Data;
using tesis.Backend.Application.Services;
using tesis.Backend.Infrastructure.MachineLearning;

namespace tesis.Backend.Tools.ErrorClassifierTrainer;

/// <summary>
/// Modo <c>--mode final</c>: entrena el modelo final de la tesis (SdcaMaximumEntropy con pesos por clase) con todas
/// las filas del dataset, sin partición, y lo guarda con el mismo formato que usa la plataforma. No sobrescribe el
/// modelo anterior: los archivos llevan la versión en el nombre.
/// </summary>
internal static class FinalModelTrainer
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static int Run(string[] args)
    {
        var root = ModelComparison.FindRoot();
        var input = Path.GetFullPath(Program.GetArg(args, "--input") ?? Path.Combine(root, "docs", "ml", "dataset-errores-mayo-julio-2026.csv"));
        var version = Program.GetArg(args, "--version") ?? "ERRCLS-2026-11-001";
        var outDir = Path.GetFullPath(Program.GetArg(args, "--output-dir")
            ?? Path.Combine(root, "backend", "App_Data", "MachineLearning", "ErrorClassifier"));
        var seed = int.Parse(Program.GetArg(args, "--seed") ?? "42", Inv);

        var modelPath = Path.Combine(outDir, $"error-classifier-{version}.zip");
        var metadataPath = Path.Combine(outDir, $"error-classifier-{version}-metadata.json");
        var metricsPath = Path.Combine(outDir, $"error-classifier-{version}-metrics.json");

        Console.WriteLine("[INFO] MODO MODELO FINAL");
        Console.WriteLine($"[INFO] Dataset: {input}");
        Console.WriteLine($"[INFO] Versión: {version} | semilla {seed}");
        if (File.Exists(modelPath))
        {
            Console.WriteLine($"[ERROR] Ya existe {modelPath}. Use otra --version para no sobrescribirlo.");
            return 1;
        }

        var examples = ModelComparison.LoadExamples(input, new ErrorTextNormalizer());
        if (examples.Count == 0)
        {
            Console.WriteLine("[ERROR] El dataset no tiene filas válidas.");
            return 1;
        }

        var classCounts = examples.GroupBy(e => e.Label).ToDictionary(g => g.Key, g => g.Count());
        var k = classCounts.Count;
        var weights = classCounts.ToDictionary(kv => kv.Key, kv => (double)examples.Count / (k * kv.Value));
        foreach (var e in examples) e.Input.Weight = (float)weights[e.Label];

        var dates = examples.Select(e => e.Input.OccurredAt).Where(d => !string.IsNullOrEmpty(d)).OrderBy(d => d, StringComparer.Ordinal).ToList();
        Console.WriteLine($"[INFO] Filas de entrenamiento: {examples.Count} | rango de fechas: {dates.First()} a {dates.Last()}");
        foreach (var kv in classCounts.OrderByDescending(x => x.Value))
            Console.WriteLine($"  {kv.Key,-26} n={kv.Value,6}  peso={weights[kv.Key].ToString("0.00", Inv)}");

        var ml = new MLContext(seed: seed);
        var trainView = ml.Data.LoadFromEnumerable(examples.Select(e => e.Input));

        var pipeline = ModelComparison.Featurizer(ml)
            .AppendCacheCheckpoint(ml)
            .Append(ml.MulticlassClassification.Trainers.SdcaMaximumEntropy("LabelKey", "Features", "Weight"))
            .Append(ml.Transforms.Conversion.MapKeyToValue("PredictedLabel", "PredictedLabel"));

        Console.Write("[INFO] Entrenando SDCA Maxent con pesos ... ");
        var model = pipeline.Fit(trainView);
        Console.WriteLine("listo");

        Directory.CreateDirectory(outDir);
        ml.Model.Save(model, trainView.Schema, modelPath);
        Console.WriteLine($"[ÉXITO] Modelo guardado: {modelPath}");

        var datasetHash = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(input))).ToLowerInvariant();
        var trainingDate = DateTime.UtcNow.ToString("O");
        var metadata = new
        {
            ModelVersion = version,
            TrainingDate = trainingDate,
            Algorithm = "SdcaMaximumEntropy (Multiclass Classification) con pesos por clase",
            Framework = "ML.NET 5.0.0 (.NET 10.0)",
            DatasetPath = Path.GetFileName(input),
            DatasetHash = datasetHash,
            SplitStrategy = "ninguna: todas las filas de mayo a julio de 2026",
            UsesClassWeights = true,
            WeightFormula = "total de ejemplos / (número de clases x ejemplos de la clase)",
            ClassWeights = weights.ToDictionary(kv => kv.Key, kv => Math.Round(kv.Value, 4)),
            Seed = seed,
            TrainingDateFrom = dates.First(),
            TrainingDateTo = dates.Last(),
            TotalRowCount = examples.Count,
            TrainingRowCount = examples.Count,
            TestRowCount = 0,
            Labels = classCounts.Keys.OrderBy(x => x, StringComparer.Ordinal).ToList(),
            ClassDistribution = classCounts,
            EvaluationNote = "Sin conjunto de prueba propio: el modelo final usa todos los mensajes de mayo a julio. "
                + "Las métricas de validación (entrenando con mayo y junio, validando con julio) están en docs/ml/evaluacion/comparacion-entrenadores.md."
        };
        var options = new JsonSerializerOptions { WriteIndented = true };
        File.WriteAllText(metadataPath, JsonSerializer.Serialize(metadata, options), new UTF8Encoding(true));
        File.WriteAllText(metricsPath, JsonSerializer.Serialize(new
        {
            ModelVersion = version,
            EvaluationDate = trainingDate,
            EvaluationSet = "Ninguno (modelo final entrenado con todos los datos de mayo a julio)",
            Reference = "docs/ml/evaluacion/comparacion-entrenadores.md"
        }, options), new UTF8Encoding(true));
        Console.WriteLine($"[ÉXITO] Metadatos: {metadataPath}");
        Console.WriteLine($"[ÉXITO] Métricas:  {metricsPath}");

        // Verificación: se vuelve a cargar el archivo guardado y se predice con los mismos tipos que usa la plataforma.
        Console.WriteLine("\n[VERIFICACIÓN] Recarga del modelo guardado y predicción de prueba");
        var loaded = ml.Model.Load(modelPath, out var inputSchema);
        var scoreColumn = loaded.GetOutputSchema(inputSchema).GetColumnOrNull("Score");
        var slots = new VBuffer<ReadOnlyMemory<char>>();
        scoreColumn!.Value.GetSlotNames(ref slots);
        var labels = slots.DenseValues().Select(v => v.ToString()).ToArray();
        Console.WriteLine($"  Clases (orden de Score): {string.Join(", ", labels)}");

        var engine = ml.Model.CreatePredictionEngine<ModelInput, ModelOutput>(loaded);
        var normalizer = new ErrorTextNormalizer();
        var samples = new[]
        {
            "Centro Costo no está Homologado en el ERP en el lookup [LOOKUP] = CentroCosto=SINA-04-EXT-33ERP=;;",
            "No se puede crear el cliente;",
            "You must enter a valid transaction type. (AR-856386).",
            "Mensaje que el modelo nunca ha visto: fallo extraño de red"
        };
        foreach (var text in samples)
        {
            var output = engine.Predict(new ModelInput
            {
                ErrorMessage = text,
                NormalizedErrorMessage = normalizer.Normalize(text),
                LegacySystemCode = "LEGACY_SYS",
                BusinessUnitCode = "03",
                TransactionType = "Factura Fiscal",
                IntegrationOrigin = "LEGACY_SYS",
                StgStatusRaw = "No creado"
            });
            var raw = output.Score;
            var max = raw.Max();
            var exp = raw.Select(z => Math.Exp(z - max)).ToArray();
            var doubleSoftmaxMax = exp.Max() / exp.Sum();
            Console.WriteLine($"  \"{(text.Length > 60 ? text[..60] + "…" : text)}\"");
            Console.WriteLine($"    categoría: {output.PredictedLabel} | Score crudo: máx={raw.Max():F4} suma={raw.Sum():F4} mín={raw.Min():F4}");
            Console.WriteLine($"    máximo tras aplicar softmax otra vez (lo que hace hoy la plataforma): {doubleSoftmaxMax:F4}");
        }
        return 0;
    }
}
