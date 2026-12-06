using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.ML;
using Microsoft.ML.Data;
using tesis.Backend.Application.Services;
using tesis.Backend.Infrastructure.MachineLearning;

namespace tesis.Backend.Tools.ErrorClassifierTrainer;

public static class Program
{
    public static int Main(string[] args)
    {
        Console.WriteLine("================================================================================");
        Console.WriteLine("           ENTRENADOR DE CLASIFICACIÓN DE ERRORES DE INTEGRACIÓN ML.NET        ");
        Console.WriteLine("           Tesis: Detección inteligente de inconsistencias CxC            ");
        Console.WriteLine("================================================================================\n");

        if (string.Equals(GetArg(args, "--mode"), "compare", StringComparison.OrdinalIgnoreCase))
        {
            return ModelComparison.Run(args);
        }

        if (string.Equals(GetArg(args, "--mode"), "final", StringComparison.OrdinalIgnoreCase))
        {
            return FinalModelTrainer.Run(args);
        }

        var inputPath = GetArg(args, "--input") ?? Path.Combine(AppContext.BaseDirectory, "../../../../../docs/ml/error-training-synthetic-sample.csv");
        var outputPath = GetArg(args, "--output") ?? Path.Combine(AppContext.BaseDirectory, "../../../../../backend/App_Data/MachineLearning/ErrorClassifier/error-classifier.zip");
        var metadataPath = GetArg(args, "--metadata") ?? Path.Combine(AppContext.BaseDirectory, "../../../../../backend/App_Data/MachineLearning/ErrorClassifier/error-classifier-metadata.json");
        var metricsPath = GetArg(args, "--metrics") ?? Path.Combine(AppContext.BaseDirectory, "../../../../../backend/App_Data/MachineLearning/ErrorClassifier/error-classifier-metrics.json");
        var confusionMatrixPath = GetArg(args, "--confusion-matrix") ?? Path.Combine(AppContext.BaseDirectory, "../../../../../backend/App_Data/MachineLearning/ErrorClassifier/error-classifier-confusion-matrix.csv");
        var modelVersion = GetArg(args, "--version") ?? $"ERRCLS-{DateTime.UtcNow:yyyy-MM}-001";
        var splitStrategy = GetArg(args, "--split-strategy") ?? "fingerprint-grouping";

        inputPath = Path.GetFullPath(inputPath);
        outputPath = Path.GetFullPath(outputPath);
        metadataPath = Path.GetFullPath(metadataPath);
        metricsPath = Path.GetFullPath(metricsPath);
        confusionMatrixPath = Path.GetFullPath(confusionMatrixPath);

        Console.WriteLine($"[INFO] Dataset de entrada: {inputPath}");
        Console.WriteLine($"[INFO] Salida del modelo:  {outputPath}");
        Console.WriteLine($"[INFO] Metadatos:          {metadataPath}");
        Console.WriteLine($"[INFO] Métricas:           {metricsPath}");
        Console.WriteLine($"[INFO] Versión del modelo: {modelVersion}");
        Console.WriteLine($"[INFO] Estrategia split:   {splitStrategy}\n");

        if (!File.Exists(inputPath))
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine($"[ERROR] El archivo de dataset no existe en: {inputPath}");
            Console.ResetColor();
            return 1;
        }

        // 1. Cargar y validar dataset
        var normalizer = new ErrorTextNormalizer();
        var rawRows = LoadCsv(inputPath);
        Console.WriteLine($"[INFO] Total filas leídas: {rawRows.Count}");

        if (rawRows.Count < 5)
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine("[ERROR] El dataset contiene muy pocas filas para entrenar un modelo.");
            Console.ResetColor();
            return 1;
        }

        // Validaciones de integridad
        var validRows = new List<ModelInput>();
        var emptyMessageCount = 0;
        var emptyLabelCount = 0;

        foreach (var r in rawRows)
        {
            if (string.IsNullOrWhiteSpace(r.ErrorMessage))
            {
                emptyMessageCount++;
                continue;
            }
            if (string.IsNullOrWhiteSpace(r.Label))
            {
                emptyLabelCount++;
                continue;
            }

            r.NormalizedErrorMessage = normalizer.Normalize(r.ErrorMessage);
            validRows.Add(r);
        }

        if (emptyMessageCount > 0)
            Console.WriteLine($"[WARN] {emptyMessageCount} fila(s) descartadas por ErrorMessage vacío.");
        if (emptyLabelCount > 0)
            Console.WriteLine($"[WARN] {emptyLabelCount} fila(s) descartadas por Label vacío.");

        // Distribución de clases
        var classCounts = validRows.GroupBy(r => r.Label).ToDictionary(g => g.Key, g => g.Count());
        Console.WriteLine("\n--- Distribución de Clases en el Dataset ---");
        foreach (var (lbl, count) in classCounts.OrderByDescending(kv => kv.Value))
        {
            var warning = count < 3 ? " [ALERTA: Muy pocos ejemplos]" : "";
            Console.WriteLine($"  * {lbl,-32}: {count,4} ejemplos{warning}");
        }
        Console.WriteLine("--------------------------------------------\n");

        if (classCounts.Count < 2)
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine("[ERROR] Se requieren al menos 2 categorías distintas para entrenar un clasificador.");
            Console.ResetColor();
            return 1;
        }

        // 2. Partición Train / Test evitando Data Leakage
        List<ModelInput> trainRows;
        List<ModelInput> testRows;

        if (splitStrategy.Equals("temporal", StringComparison.OrdinalIgnoreCase) && validRows.All(r => DateOnly.TryParse(r.OccurredAt, out _)))
        {
            Console.WriteLine("[INFO] Aplicando partición TEMPORAL estricta (errores antiguos -> train, recientes -> test)...");
            var sorted = validRows.OrderBy(r => DateOnly.Parse(r.OccurredAt)).ToList();
            var splitIndex = (int)(sorted.Count * 0.80);
            trainRows = sorted.Take(splitIndex).ToList();
            testRows = sorted.Skip(splitIndex).ToList();
        }
        else
        {
            Console.WriteLine("[INFO] Aplicando partición por AGRUPAMIENTO DE HASH DE TEXTO NORMALIZADO (Fingerprint Grouping) para evitar Data Leakage...");
            // Agrupar por texto normalizado
            var textGroups = validRows.GroupBy(r => r.NormalizedErrorMessage).ToList();
            // Mezclar grupos con semilla fija para reproducibilidad
            var rng = new Random(42);
            var shuffledGroups = textGroups.OrderBy(_ => rng.Next()).ToList();

            trainRows = new List<ModelInput>();
            testRows = new List<ModelInput>();
            var targetTrainCount = (int)(validRows.Count * 0.80);

            // Asegurar que cada clase tenga al menos una instancia en entrenamiento
            var classesInTrain = new HashSet<string>();
            foreach (var group in shuffledGroups)
            {
                var groupClass = group.First().Label;
                if (!classesInTrain.Contains(groupClass) || trainRows.Count < targetTrainCount)
                {
                    trainRows.AddRange(group);
                    classesInTrain.Add(groupClass);
                }
                else
                {
                    testRows.AddRange(group);
                }
            }

            // Si el test quedó vacío por dataset pequeño, forzar split proporcional por grupo
            if (testRows.Count == 0 && trainRows.Count > 4)
            {
                var moveCount = Math.Max(1, trainRows.Count / 5);
                testRows.AddRange(trainRows.TakeLast(moveCount));
                trainRows.RemoveRange(trainRows.Count - moveCount, moveCount);
            }
        }

        Console.WriteLine($"[INFO] Registros Entrenamiento (Train): {trainRows.Count}");
        Console.WriteLine($"[INFO] Registros Evaluación (Test):     {testRows.Count}\n");

        // 3. Construir Pipeline ML.NET
        var mlContext = new MLContext(seed: 42);

        var trainDataView = mlContext.Data.LoadFromEnumerable(trainRows);
        var testDataView = mlContext.Data.LoadFromEnumerable(testRows);

        var pipeline = mlContext.Transforms.Conversion.MapValueToKey(
                outputColumnName: "LabelKey",
                inputColumnName: nameof(ModelInput.Label))
            .Append(mlContext.Transforms.Text.FeaturizeText(
                outputColumnName: "TextFeatures",
                inputColumnName: nameof(ModelInput.NormalizedErrorMessage)))
            .Append(mlContext.Transforms.Categorical.OneHotEncoding(
                outputColumnName: "LegacySystemCodeEncoded",
                inputColumnName: nameof(ModelInput.LegacySystemCode)))
            .Append(mlContext.Transforms.Categorical.OneHotEncoding(
                outputColumnName: "BusinessUnitCodeEncoded",
                inputColumnName: nameof(ModelInput.BusinessUnitCode)))
            .Append(mlContext.Transforms.Categorical.OneHotEncoding(
                outputColumnName: "TransactionTypeEncoded",
                inputColumnName: nameof(ModelInput.TransactionType)))
            .Append(mlContext.Transforms.Categorical.OneHotEncoding(
                outputColumnName: "IntegrationOriginEncoded",
                inputColumnName: nameof(ModelInput.IntegrationOrigin)))
            .Append(mlContext.Transforms.Categorical.OneHotEncoding(
                outputColumnName: "StgStatusRawEncoded",
                inputColumnName: nameof(ModelInput.StgStatusRaw)))
            .Append(mlContext.Transforms.Concatenate(
                outputColumnName: "Features",
                "TextFeatures",
                "LegacySystemCodeEncoded",
                "BusinessUnitCodeEncoded",
                "TransactionTypeEncoded",
                "IntegrationOriginEncoded",
                "StgStatusRawEncoded"))
            .Append(mlContext.MulticlassClassification.Trainers.SdcaMaximumEntropy(
                labelColumnName: "LabelKey",
                featureColumnName: "Features"))
            .Append(mlContext.Transforms.Conversion.MapKeyToValue(
                outputColumnName: "PredictedLabel",
                inputColumnName: "PredictedLabel"));

        Console.WriteLine("[INFO] Entrenando modelo con SDCA Maximum Entropy (Multiclass Classification)...");
        var trainedModel = pipeline.Fit(trainDataView);
        Console.WriteLine("[INFO] Entrenamiento completado con éxito.\n");

        // 4. Evaluar modelo
        Console.WriteLine("[INFO] Evaluando desempeño en conjunto de prueba...");
        var evaluatedTest = testRows.Count > 0 ? testDataView : trainDataView;
        var predictions = trainedModel.Transform(evaluatedTest);
        var metrics = mlContext.MulticlassClassification.Evaluate(
            predictions,
            labelColumnName: "LabelKey",
            predictedLabelColumnName: "PredictedLabel");

        Console.WriteLine("================ RESULTADOS DE EVALUACIÓN ================");
        Console.WriteLine($"  * Micro-Accuracy:     {metrics.MicroAccuracy:P2} (Exactitud global)");
        Console.WriteLine($"  * Macro-Accuracy:     {metrics.MacroAccuracy:P2} (Exactitud no ponderada por clase)");
        Console.WriteLine($"  * Log-Loss:           {metrics.LogLoss:F4}");
        Console.WriteLine($"  * Log-Loss Reduction: {metrics.LogLossReduction:F4}");
        Console.WriteLine("==========================================================\n");

        // 5. Guardar modelo y artefactos
        EnsureDirectory(outputPath);
        mlContext.Model.Save(trainedModel, trainDataView.Schema, outputPath);
        Console.WriteLine($"[ÉXITO] Modelo guardado en: {outputPath}");

        var datasetHash = ComputeFileSha256(inputPath);
        var labelsList = classCounts.Keys.OrderBy(k => k).ToList();

        var metadata = new
        {
            ModelVersion = modelVersion,
            TrainingDate = DateTime.UtcNow.ToString("O"),
            Algorithm = "SdcaMaximumEntropy (Multiclass Classification)",
            Framework = "ML.NET 5.0.0 (.NET 10.0)",
            DatasetPath = Path.GetFileName(inputPath),
            DatasetHash = datasetHash,
            SplitStrategy = splitStrategy,
            TotalRowCount = validRows.Count,
            TrainingRowCount = trainRows.Count,
            TestRowCount = testRows.Count,
            Labels = labelsList,
            ClassDistribution = classCounts,
            Metrics = new
            {
                MicroAccuracy = Math.Round(metrics.MicroAccuracy, 4),
                MacroAccuracy = Math.Round(metrics.MacroAccuracy, 4),
                LogLoss = Math.Round(metrics.LogLoss, 4),
                LogLossReduction = Math.Round(metrics.LogLossReduction, 4)
            }
        };

        var jsonOptions = new JsonSerializerOptions { WriteIndented = true };
        EnsureDirectory(metadataPath);
        File.WriteAllText(metadataPath, JsonSerializer.Serialize(metadata, jsonOptions), Encoding.UTF8);
        Console.WriteLine($"[ÉXITO] Metadatos guardados en: {metadataPath}");

        var metricsReport = new
        {
            ModelVersion = modelVersion,
            EvaluationDate = DateTime.UtcNow.ToString("O"),
            EvaluationSet = testRows.Count > 0 ? "TestSet (Hold-out)" : "TrainSet (Fallback)",
            MicroAccuracy = Math.Round(metrics.MicroAccuracy, 4),
            MacroAccuracy = Math.Round(metrics.MacroAccuracy, 4),
            LogLoss = Math.Round(metrics.LogLoss, 4),
            LogLossReduction = Math.Round(metrics.LogLossReduction, 4),
            ConfusionMatrixRepresentation = metrics.ConfusionMatrix.GetFormattedConfusionTable()
        };

        EnsureDirectory(metricsPath);
        File.WriteAllText(metricsPath, JsonSerializer.Serialize(metricsReport, jsonOptions), Encoding.UTF8);
        Console.WriteLine($"[ÉXITO] Reporte de métricas guardado en: {metricsPath}");

        return 0;
    }

    private static List<ModelInput> LoadCsv(string path)
    {
        var list = new List<ModelInput>();
        var lines = File.ReadAllLines(path, Encoding.UTF8);
        if (lines.Length <= 1) return list;

        // Header: ErrorMessage,LegacySystemCode,BusinessUnitCode,TransactionType,IntegrationOrigin,StgStatusRaw,OccurredAt,Label
        for (var i = 1; i < lines.Length; i++)
        {
            var line = lines[i];
            if (string.IsNullOrWhiteSpace(line)) continue;

            var cols = ParseCsvLine(line);
            if (cols.Count < 2) continue;

            var row = new ModelInput
            {
                ErrorMessage = cols.ElementAtOrDefault(0) ?? "",
                LegacySystemCode = cols.ElementAtOrDefault(1) ?? "",
                BusinessUnitCode = cols.ElementAtOrDefault(2) ?? "",
                TransactionType = cols.ElementAtOrDefault(3) ?? "",
                IntegrationOrigin = cols.ElementAtOrDefault(4) ?? "",
                StgStatusRaw = cols.ElementAtOrDefault(5) ?? "",
                OccurredAt = cols.ElementAtOrDefault(6) ?? "",
                Label = cols.ElementAtOrDefault(7) ?? (cols.Count >= 2 ? cols.Last() : "")
            };
            list.Add(row);
        }

        return list;
    }

    internal static List<string> ParseCsvLine(string line)
    {
        var result = new List<string>();
        var inQuotes = false;
        var sb = new StringBuilder();

        for (var i = 0; i < line.Length; i++)
        {
            var c = line[i];
            if (c == '"')
            {
                if (inQuotes && i + 1 < line.Length && line[i + 1] == '"')
                {
                    sb.Append('"');
                    i++;
                }
                else
                {
                    inQuotes = !inQuotes;
                }
            }
            else if (c == ',' && !inQuotes)
            {
                result.Add(sb.ToString().Trim());
                sb.Clear();
            }
            else
            {
                sb.Append(c);
            }
        }
        result.Add(sb.ToString().Trim());

        return result;
    }

    internal static string? GetArg(string[] args, string name)
    {
        for (var i = 0; i < args.Length; i++)
        {
            if (args[i].Equals(name, StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
            {
                return args[i + 1];
            }
        }
        return null;
    }

    private static void EnsureDirectory(string filePath)
    {
        var dir = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
        {
            Directory.CreateDirectory(dir);
        }
    }

    private static string ComputeFileSha256(string filePath)
    {
        using var sha = SHA256.Create();
        using var stream = File.OpenRead(filePath);
        var hash = sha.ComputeHash(stream);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }
}
