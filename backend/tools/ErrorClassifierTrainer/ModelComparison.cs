using System.Globalization;
using System.Text;
using System.Text.Json;
using Microsoft.ML;
using Microsoft.ML.Data;
using tesis.Backend.Application.Services;
using tesis.Backend.Infrastructure.MachineLearning;

namespace tesis.Backend.Tools.ErrorClassifierTrainer;

/// <summary>
/// Modo <c>--mode compare</c>: evalúa los entrenadores de ML.NET con la partición temporal de la metodología
/// (mayo y junio entrenan, julio valida) y reporta F1 macro, métricas por clase, exactitud top-2 con IC por
/// bootstrap, calibración del umbral y comparación contra el motor de reglas. No guarda ni modifica el modelo
/// que usa la plataforma.
/// </summary>
internal static class ModelComparison
{
    private const string Absent = "SIN_REGLA";
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>Ejemplo etiquetado con su peso de clase; el peso solo lo lee el entrenador.</summary>
    internal sealed class WeightedInput : ModelInput
    {
        public float Weight { get; set; } = 1f;
    }

    private sealed class ScoredRow
    {
        [ColumnName("LabelKey")] public uint LabelKey { get; set; }
        [ColumnName("Score")] public float[] Score { get; set; } = [];
    }

    internal sealed record Example(WeightedInput Input, string Label, string Document);

    private sealed record Predictions(string Name, bool UsedWeights, string[] Classes, int[] True, double[][] Probs)
    {
        public int[] Pred => Probs.Select(ArgMax).ToArray();
    }

    public static int Run(string[] args)
    {
        var root = FindRoot();
        var input = Path.GetFullPath(Program.GetArg(args, "--input") ?? Path.Combine(root, "docs", "ml", "dataset-errores-mayo-julio-2026.csv"));
        var rulesPath = Program.GetArg(args, "--rules");
        var outDir = Path.GetFullPath(Program.GetArg(args, "--output-dir") ?? Path.Combine(root, "docs", "ml", "evaluacion"));
        var trainMonths = (Program.GetArg(args, "--train-months") ?? "2026-05,2026-06").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var validationMonth = Program.GetArg(args, "--validation-month") ?? "2026-07";
        var exportDir = Program.GetArg(args, "--export-dir");
        var iterations = int.Parse(Program.GetArg(args, "--bootstrap") ?? "1000", Inv);
        var seed = int.Parse(Program.GetArg(args, "--seed") ?? "42", Inv);

        Console.WriteLine("[INFO] MODO COMPARACIÓN DE ENTRENADORES");
        Console.WriteLine($"[INFO] Dataset:      {input}");
        Console.WriteLine($"[INFO] Entrenamiento: {string.Join(", ", trainMonths)} | Validación: {validationMonth}");
        Console.WriteLine($"[INFO] Salida:       {outDir}\n");

        if (!File.Exists(input))
        {
            Console.WriteLine($"[ERROR] No existe el dataset: {input}");
            return 1;
        }

        var normalizer = new ErrorTextNormalizer();
        var all = LoadExamples(input, normalizer);
        var train = all.Where(e => trainMonths.Any(m => e.Input.OccurredAt.StartsWith(m, StringComparison.Ordinal))).ToList();
        var validation = all.Where(e => e.Input.OccurredAt.StartsWith(validationMonth, StringComparison.Ordinal)).ToList();
        Console.WriteLine($"[INFO] Filas válidas: {all.Count} | entrenamiento: {train.Count} | validación: {validation.Count}");
        if (train.Count == 0 || validation.Count == 0)
        {
            Console.WriteLine("[ERROR] Alguna de las particiones quedó vacía; revise OccurredAt y los meses indicados.");
            return 1;
        }

        // Peso por clase: total de ejemplos de entrenamiento / (número de clases x ejemplos de la clase).
        var classCounts = train.GroupBy(e => e.Label).ToDictionary(g => g.Key, g => g.Count());
        var k = classCounts.Count;
        var weights = classCounts.ToDictionary(kv => kv.Key, kv => (double)train.Count / (k * kv.Value));
        foreach (var e in train) e.Input.Weight = (float)weights[e.Label];

        Console.WriteLine("\n--- Distribución y peso por clase (entrenamiento) ---");
        foreach (var kv in classCounts.OrderByDescending(x => x.Value))
            Console.WriteLine($"  {kv.Key,-26} n={kv.Value,6}  peso={weights[kv.Key]:F2}  validación={validation.Count(v => v.Label == kv.Key)}");

        var trainPatterns = train.Select(e => Pattern(e.Input.ErrorMessage)).ToHashSet();
        var validationPatterns = validation.Select(e => Pattern(e.Input.ErrorMessage)).ToHashSet();
        var seenPatterns = validationPatterns.Count(p => trainPatterns.Contains(p));
        Console.WriteLine($"\n[INFO] Patrones distintos: entrenamiento {trainPatterns.Count}, validación {validationPatterns.Count} " +
                          $"({seenPatterns} ya aparecían en entrenamiento), total {trainPatterns.Union(validationPatterns).Count()}");
        var unseenMask = validation.Select(e => !trainPatterns.Contains(Pattern(e.Input.ErrorMessage))).ToArray();

        var mlContext = new MLContext(seed: seed);
        var trainView = mlContext.Data.LoadFromEnumerable(train.Select(e => e.Input));
        var validationView = mlContext.Data.LoadFromEnumerable(validation.Select(e => e.Input));

        // 1. Entrenadores
        var specs = new (string Name, bool Weights, Func<bool, IEstimator<ITransformer>> Build)[]
        {
            ("SDCA Maxent", true, w => mlContext.MulticlassClassification.Trainers.SdcaMaximumEntropy("LabelKey", "Features", w ? "Weight" : null)),
            ("Maxent L-BFGS", true, w => mlContext.MulticlassClassification.Trainers.LbfgsMaximumEntropy("LabelKey", "Features", w ? "Weight" : null)),
            ("Naive Bayes", false, _ => mlContext.MulticlassClassification.Trainers.NaiveBayes("LabelKey", "Features")),
            ("SVM lineal (uno contra todos)", true, w => mlContext.MulticlassClassification.Trainers.OneVersusAll(
                mlContext.BinaryClassification.Trainers.LinearSvm("LabelKey", "Features", w ? "Weight" : null), "LabelKey")),
            ("SDCA Maxent sin pesos (referencia)", false, w => mlContext.MulticlassClassification.Trainers.SdcaMaximumEntropy("LabelKey", "Features")),
            ("SVM lineal sin pesos (verificación de pesos)", false, _ => mlContext.MulticlassClassification.Trainers.OneVersusAll(
                mlContext.BinaryClassification.Trainers.LinearSvm("LabelKey", "Features"), "LabelKey")),
        };

        var results = new List<Predictions>();
        foreach (var (name, useWeights, build) in specs)
        {
            Console.Write($"[INFO] Entrenando {name} ... ");
            var started = DateTime.UtcNow;
            var pipeline = Featurizer(mlContext).AppendCacheCheckpoint(mlContext).Append(build(useWeights));
            var model = pipeline.Fit(trainView);
            var scored = model.Transform(validationView);
            results.Add(ReadPredictions(mlContext, scored, name, useWeights));
            Console.WriteLine($"listo ({(DateTime.UtcNow - started).TotalSeconds:F1} s)");
        }

        // Todas las predicciones usan el mismo orden de clases para poder compararlas.
        var classes = results[0].Classes;
        var trueLabels = validation.Select(e => Array.IndexOf(classes, e.Label)).ToArray();
        results = results.Select(r => Align(r, classes, validation)).ToList();

        if (exportDir is not null)
        {
            ExportPredictions(Path.GetFullPath(exportDir), results, validation, classes);
        }

        var summaries = results.Select(r => Summarize(r, trueLabels, classes, iterations, new Random(seed))).ToList();

        Console.WriteLine("\n================ COMPARACIÓN DE ENTRENADORES (conjunto de validación) ================");
        Console.WriteLine($"{"Entrenador",-38} {"F1 macro [IC95%]",-26} {"Exactitud",-10} {"Top-2 [IC95%]",-26} {"LogLoss",-8}");
        foreach (var s in summaries)
            Console.WriteLine($"{s.Name,-38} {s.MacroF1:F4} [{s.MacroF1Lo:F4}-{s.MacroF1Hi:F4}]  {s.Accuracy,-10:P2} {s.Top2:P2} [{s.Top2Lo:P2}-{s.Top2Hi:P2}]  {s.LogLoss:F4}");

        var best = summaries.Where(s => s.Name.Contains("sin pesos", StringComparison.Ordinal) == false)
            .OrderByDescending(s => s.MacroF1).ThenBy(s => s.LogLoss).First();
        var bestResult = results.First(r => r.Name == best.Name);
        Console.WriteLine($"\n[RESULTADO] Mejor entrenador por F1 macro en validación: {best.Name} ({best.MacroF1:F4})");

        // 2. Subconjunto con patrones que no aparecieron en el entrenamiento
        var unseenIdx = Enumerable.Range(0, validation.Count).Where(i => unseenMask[i]).ToArray();
        Console.WriteLine($"[INFO] Mensajes de validación con patrón no visto en el entrenamiento: {unseenIdx.Length}");

        // 3. Calibración del umbral con el mejor entrenador
        var calibration = Calibrate(bestResult, trueLabels);

        // 4. Comparación contra el motor de reglas (mismo conjunto de validación)
        RulesReport? rulesReport = null;
        if (rulesPath is not null)
        {
            // La hipótesis H2 compara el clasificador de la tesis (SDCA con pesos) contra el motor de reglas.
            var sdcaWeighted = results.First(r => r.Name == "SDCA Maxent");
            rulesReport = CompareWithRules(rulesPath, validation, classes, trueLabels, sdcaWeighted, iterations, seed,
                exportDir is null ? null : Path.GetFullPath(exportDir));
        }
        else
        {
            Console.WriteLine("\n[INFO] Sin --rules: se omite la comparación contra el motor de reglas.");
        }

        Directory.CreateDirectory(outDir);
        WriteOutputs(outDir, trainMonths, validationMonth, train, validation, classCounts, weights, seenPatterns, trainPatterns.Count,
            validationPatterns.Count, unseenIdx, summaries, best, bestResult, trueLabels, classes, calibration, rulesReport, iterations, seed);
        return 0;
    }

    // ---------------------------------------------------------------- pipeline

    internal static IEstimator<ITransformer> Featurizer(MLContext ml) =>
        ml.Transforms.Conversion.MapValueToKey("LabelKey", nameof(ModelInput.Label))
            .Append(ml.Transforms.Text.FeaturizeText("TextFeatures", nameof(ModelInput.NormalizedErrorMessage)))
            .Append(ml.Transforms.Categorical.OneHotEncoding("LegacySystemCodeEncoded", nameof(ModelInput.LegacySystemCode)))
            .Append(ml.Transforms.Categorical.OneHotEncoding("BusinessUnitCodeEncoded", nameof(ModelInput.BusinessUnitCode)))
            .Append(ml.Transforms.Categorical.OneHotEncoding("TransactionTypeEncoded", nameof(ModelInput.TransactionType)))
            .Append(ml.Transforms.Categorical.OneHotEncoding("IntegrationOriginEncoded", nameof(ModelInput.IntegrationOrigin)))
            .Append(ml.Transforms.Categorical.OneHotEncoding("StgStatusRawEncoded", nameof(ModelInput.StgStatusRaw)))
            .Append(ml.Transforms.Concatenate("Features", "TextFeatures", "LegacySystemCodeEncoded", "BusinessUnitCodeEncoded",
                "TransactionTypeEncoded", "IntegrationOriginEncoded", "StgStatusRawEncoded"));

    private static Predictions ReadPredictions(MLContext ml, IDataView scored, string name, bool usedWeights)
    {
        // Las clases se leen de las claves de LabelKey: la posición i del vector Score corresponde a la clave i + 1.
        var labelColumn = scored.Schema["LabelKey"];
        var keys = new VBuffer<ReadOnlyMemory<char>>();
        labelColumn.Annotations.GetValue("KeyValues", ref keys);
        var classes = keys.DenseValues().Select(v => v.ToString()).ToArray();

        var rows = ml.Data.CreateEnumerable<ScoredRow>(scored, reuseRowObject: false).ToList();
        var truth = rows.Select(r => (int)r.LabelKey - 1).ToArray();
        var probs = rows.Select(r => NormalizeScores(r.Score)).ToArray();
        return new Predictions(name, usedWeights, classes, truth, probs);
    }

    /// <summary>Convierte el vector Score en probabilidades que suman 1 (los entrenadores no coinciden en su escala).</summary>
    private static double[] NormalizeScores(float[] score)
    {
        var values = score.Select(s => (double)s).ToArray();
        var sum = values.Sum();
        if (values.All(v => v >= 0) && Math.Abs(sum - 1.0) < 1e-3) return values;
        if (values.All(v => v <= 0))
        {
            var max = values.Max();
            var exp = values.Select(v => Math.Exp(v - max)).ToArray();
            var total = exp.Sum();
            return exp.Select(v => v / total).ToArray();
        }
        if (values.All(v => v >= 0) && sum > 0) return values.Select(v => v / sum).ToArray();
        var softMax = values.Max();
        var e = values.Select(v => Math.Exp(v - softMax)).ToArray();
        return e.Select(v => v / e.Sum()).ToArray();
    }

    private static Predictions Align(Predictions p, string[] classes, List<Example> validation)
    {
        if (p.Classes.SequenceEqual(classes))
        {
            return p with { True = validation.Select(e => Array.IndexOf(classes, e.Label)).ToArray() };
        }
        var map = p.Classes.Select(c => Array.IndexOf(classes, c)).ToArray();
        var probs = p.Probs.Select(row =>
        {
            var aligned = new double[classes.Length];
            for (var i = 0; i < row.Length; i++) aligned[map[i]] = row[i];
            return aligned;
        }).ToArray();
        return p with { Classes = classes, Probs = probs, True = validation.Select(e => Array.IndexOf(classes, e.Label)).ToArray() };
    }

    // ---------------------------------------------------------------- métricas

    private sealed record ClassMetric(string Class, int Support, double Precision, double Recall, double F1);

    private sealed record Summary(string Name, bool UsedWeights, double MacroF1, double MacroF1Lo, double MacroF1Hi, double Accuracy,
        double Top2, double Top2Lo, double Top2Hi, double LogLoss, List<ClassMetric> PerClass);

    private static Summary Summarize(Predictions p, int[] truth, string[] classes, int iterations, Random rng)
    {
        var pred = p.Pred;
        var n = truth.Length;
        var macro = MacroF1(truth, pred, classes.Length);
        var accuracy = Enumerable.Range(0, n).Count(i => truth[i] == pred[i]) / (double)n;
        var top2Hit = Enumerable.Range(0, n).Select(i => TopK(p.Probs[i], 2).Contains(truth[i]) ? 1 : 0).ToArray();
        var top2 = top2Hit.Average();
        var logLoss = Enumerable.Range(0, n).Average(i => -Math.Log(Math.Max(p.Probs[i][truth[i]], 1e-15)));

        var macroSamples = new double[iterations];
        var topSamples = new double[iterations];
        var sample = new int[n];
        for (var it = 0; it < iterations; it++)
        {
            for (var i = 0; i < n; i++) sample[i] = rng.Next(n);
            macroSamples[it] = MacroF1(truth, pred, classes.Length, sample);
            topSamples[it] = sample.Average(i => (double)top2Hit[i]);
        }

        return new Summary(p.Name, p.UsedWeights, macro, Percentile(macroSamples, 2.5), Percentile(macroSamples, 97.5), accuracy,
            top2, Percentile(topSamples, 2.5), Percentile(topSamples, 97.5), logLoss, PerClassMetrics(truth, pred, classes));
    }

    private static List<ClassMetric> PerClassMetrics(int[] truth, int[] pred, string[] classes)
    {
        var list = new List<ClassMetric>();
        for (var c = 0; c < classes.Length; c++)
        {
            int tp = 0, fp = 0, fn = 0;
            for (var i = 0; i < truth.Length; i++)
            {
                if (truth[i] == c && pred[i] == c) tp++;
                else if (truth[i] != c && pred[i] == c) fp++;
                else if (truth[i] == c && pred[i] != c) fn++;
            }
            var precision = tp + fp == 0 ? 0 : tp / (double)(tp + fp);
            var recall = tp + fn == 0 ? 0 : tp / (double)(tp + fn);
            var f1 = 2 * tp + fp + fn == 0 ? 0 : 2.0 * tp / (2 * tp + fp + fn);
            list.Add(new ClassMetric(classes[c], tp + fn, precision, recall, f1));
        }
        return list;
    }

    /// <summary>F1 macro: promedio del F1 de cada clase con soporte. La predicción -1 (sin regla) cuenta como error.</summary>
    private static double MacroF1(int[] truth, int[] pred, int k, int[]? indices = null)
    {
        var tp = new int[k]; var fp = new int[k]; var fn = new int[k];
        var count = indices?.Length ?? truth.Length;
        for (var j = 0; j < count; j++)
        {
            var i = indices is null ? j : indices[j];
            var t = truth[i]; var p = pred[i];
            if (t == p) tp[t]++;
            else
            {
                fn[t]++;
                if (p >= 0) fp[p]++;
            }
        }
        double sum = 0; var classes = 0;
        for (var c = 0; c < k; c++)
        {
            if (tp[c] + fn[c] == 0) continue;
            classes++;
            var denominator = 2 * tp[c] + fp[c] + fn[c];
            sum += denominator == 0 ? 0 : 2.0 * tp[c] / denominator;
        }
        return classes == 0 ? 0 : sum / classes;
    }

    private static int ArgMax(double[] v)
    {
        var best = 0;
        for (var i = 1; i < v.Length; i++) if (v[i] > v[best]) best = i;
        return best;
    }

    private static int[] TopK(double[] v, int k) =>
        Enumerable.Range(0, v.Length).OrderByDescending(i => v[i]).Take(k).ToArray();

    private static double Percentile(double[] values, double percent)
    {
        var sorted = values.OrderBy(v => v).ToArray();
        var position = percent / 100.0 * (sorted.Length - 1);
        var low = (int)Math.Floor(position);
        var high = (int)Math.Ceiling(position);
        return sorted[low] + (sorted[high] - sorted[low]) * (position - low);
    }

    // ---------------------------------------------------------------- calibración

    private sealed record Calibration(List<(double Lower, double Upper, int Count, double MeanConfidence, double Accuracy)> Reliability,
        double Ece, List<(double Threshold, double Coverage, int Accepted, int Errors, double Risk)> CoverageRisk);

    private static Calibration Calibrate(Predictions p, int[] truth)
    {
        var n = truth.Length;
        var pred = p.Pred;
        var confidence = p.Probs.Select(r => r.Max()).ToArray();
        var correct = Enumerable.Range(0, n).Select(i => truth[i] == pred[i]).ToArray();

        var reliability = new List<(double, double, int, double, double)>();
        double ece = 0;
        for (var b = 0; b < 10; b++)
        {
            double lo = b / 10.0, hi = (b + 1) / 10.0;
            var idx = Enumerable.Range(0, n).Where(i => confidence[i] >= lo && (confidence[i] < hi || (b == 9 && confidence[i] <= hi))).ToArray();
            if (idx.Length == 0) { reliability.Add((lo, hi, 0, 0, 0)); continue; }
            var meanConf = idx.Average(i => confidence[i]);
            var acc = idx.Count(i => correct[i]) / (double)idx.Length;
            ece += idx.Length / (double)n * Math.Abs(acc - meanConf);
            reliability.Add((lo, hi, idx.Length, meanConf, acc));
        }

        var curve = new List<(double, double, int, int, double)>();
        foreach (var t in new[] { 0.30, 0.40, 0.50, 0.60, 0.65, 0.70, 0.75, 0.80, 0.85, 0.90, 0.95, 0.99 })
        {
            var accepted = Enumerable.Range(0, n).Where(i => confidence[i] >= t).ToArray();
            var errors = accepted.Count(i => !correct[i]);
            curve.Add((t, accepted.Length / (double)n, accepted.Length, errors, accepted.Length == 0 ? 0 : errors / (double)accepted.Length));
        }
        return new Calibration(reliability, ece, curve);
    }

    // ---------------------------------------------------------------- reglas

    private sealed record RulesReport(string ClassifierName, int RuleCount, double Coverage, double PrecisionOnCovered, double MacroF1, double MacroF1Lo, double MacroF1Hi,
        double Accuracy, double ClassifierMacroF1, double DiffMean, double DiffLo, double DiffHi, int UncoveredCount,
        double ClassifierAccuracyUncovered, double ClassifierMacroF1Uncovered, string ResamplingUnit, List<ClassMetric> PerClass);

    private static RulesReport CompareWithRules(string rulesPath, List<Example> validation, string[] classes, int[] truth, Predictions classifier, int iterations, int seed,
        string? exportDir = null)
    {
        var rules = LoadRules(rulesPath);
        Console.WriteLine($"\n[INFO] Motor de reglas: {rules.Count} reglas activas leídas de {rulesPath}");

        var rulePred = validation.Select(e =>
        {
            var match = rules.FirstOrDefault(r => e.Input.ErrorMessage.Contains(r.Pattern, StringComparison.OrdinalIgnoreCase));
            return match is null ? -1 : Array.IndexOf(classes, match.Category);
        }).ToArray();
        var classifierPred = classifier.Pred;
        var n = truth.Length;

        if (exportDir is not null)
        {
            Directory.CreateDirectory(exportDir);
            var csv = new StringBuilder("Mensaje,FechaOcurrencia,CategoriaReal,CategoriaRegla,ReglaOrden,ReglaPatron\n");
            for (var i = 0; i < n; i++)
            {
                var match = rules.FirstOrDefault(r => validation[i].Input.ErrorMessage.Contains(r.Pattern, StringComparison.OrdinalIgnoreCase));
                csv.AppendLine(string.Join(",", Csv(Mask(validation[i].Input.ErrorMessage)), validation[i].Input.OccurredAt,
                    validation[i].Label, match?.Category ?? Absent, match?.Id.ToString(Inv) ?? "", Csv(match?.Pattern ?? "")));
            }
            File.WriteAllText(Path.Combine(exportDir, "reglas_julio.csv"), csv.ToString(), new UTF8Encoding(true));
        }

        var covered = Enumerable.Range(0, n).Where(i => rulePred[i] >= 0).ToArray();
        var coverage = covered.Length / (double)n;
        var precision = covered.Length == 0 ? 0 : covered.Count(i => rulePred[i] == truth[i]) / (double)covered.Length;
        var rulesMacro = MacroF1(truth, rulePred, classes.Length);
        var classifierMacro = MacroF1(truth, classifierPred, classes.Length);
        var accuracy = Enumerable.Range(0, n).Count(i => rulePred[i] == truth[i]) / (double)n;

        // Remuestreo por documento si el archivo trae DocumentKey; si no, por mensaje.
        var hasDocuments = validation.All(e => !string.IsNullOrEmpty(e.Document));
        var groups = hasDocuments
            ? validation.Select((e, i) => (e.Document, i)).GroupBy(x => x.Document).Select(g => g.Select(x => x.i).ToArray()).ToArray()
            : Enumerable.Range(0, n).Select(i => new[] { i }).ToArray();

        var rng = new Random(seed);
        var diffs = new double[iterations];
        var rulesSamples = new double[iterations];
        var buffer = new List<int>(n);
        for (var it = 0; it < iterations; it++)
        {
            buffer.Clear();
            for (var g = 0; g < groups.Length; g++) buffer.AddRange(groups[rng.Next(groups.Length)]);
            var sample = buffer.ToArray();
            var m = MacroF1(truth, classifierPred, classes.Length, sample);
            var r = MacroF1(truth, rulePred, classes.Length, sample);
            diffs[it] = m - r;
            rulesSamples[it] = r;
        }

        var uncovered = Enumerable.Range(0, n).Where(i => rulePred[i] < 0).ToArray();
        var accUncovered = uncovered.Length == 0 ? 0 : uncovered.Count(i => classifierPred[i] == truth[i]) / (double)uncovered.Length;
        var macroUncovered = uncovered.Length == 0 ? 0 : MacroF1(truth, classifierPred, classes.Length, uncovered);

        var perClass = PerClassMetrics(truth, rulePred, classes);
        Console.WriteLine($"[RESULTADO] Reglas: cobertura {coverage:P2}, precisión sobre lo cubierto {precision:P2}, F1 macro {rulesMacro:F4}");
        Console.WriteLine($"[RESULTADO] Clasificador ({classifier.Name}): F1 macro {classifierMacro:F4}");
        Console.WriteLine($"[RESULTADO] Diferencia de F1 macro (clasificador - reglas): {diffs.Average():F4}  IC95% [{Percentile(diffs, 2.5):F4}, {Percentile(diffs, 97.5):F4}]");
        return new RulesReport(classifier.Name, rules.Count, coverage, precision, rulesMacro, Percentile(rulesSamples, 2.5), Percentile(rulesSamples, 97.5), accuracy,
            classifierMacro, diffs.Average(), Percentile(diffs, 2.5), Percentile(diffs, 97.5), uncovered.Length, accUncovered, macroUncovered,
            hasDocuments ? "documento" : "mensaje (el archivo no trae DocumentKey)", perClass);
    }

    private sealed record Rule(int Id, string Pattern, string Category);

    private static List<Rule> LoadRules(string path)
    {
        var lines = File.ReadAllLines(path, Encoding.UTF8);
        var rules = new List<Rule>();
        foreach (var line in lines.Skip(1))
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            var cols = Program.ParseCsvLine(line.TrimStart('﻿'));
            if (cols.Count < 3 || !int.TryParse(cols[0], NumberStyles.Integer, Inv, out var id)) continue;
            rules.Add(new Rule(id, cols[1], cols[2]));
        }
        return rules.OrderBy(r => r.Id).ToList();
    }

    // ---------------------------------------------------------------- exportación (enmascarada)

    private static void ExportPredictions(string exportDir, List<Predictions> results, List<Example> validation, string[] classes)
    {
        Directory.CreateDirectory(exportDir);
        foreach (var r in results)
        {
            var fileName = r.Name switch
            {
                "SDCA Maxent" => "predicciones_julio_sdca.csv",
                "Maxent L-BFGS" => "predicciones_julio_lbfgs.csv",
                "Naive Bayes" => "predicciones_julio_naivebayes.csv",
                "SVM lineal (uno contra todos)" => "predicciones_julio_svm.csv",
                "SDCA Maxent sin pesos (referencia)" => Path.Combine("referencias", "predicciones_julio_sdca_sin_pesos.csv"),
                _ => Path.Combine("referencias", "predicciones_julio_svm_sin_pesos.csv")
            };
            var csv = new StringBuilder("Mensaje,FechaOcurrencia,CategoriaReal,CategoriaPredicha,Confianza,SegundaCategoria,SegundaConfianza,"
                + string.Join(",", classes.Select(c => "Score_" + c)) + "\n");
            for (var i = 0; i < validation.Count; i++)
            {
                var order = TopK(r.Probs[i], 2);
                csv.AppendLine(string.Join(",", Csv(Mask(validation[i].Input.ErrorMessage)), validation[i].Input.OccurredAt, validation[i].Label,
                    classes[order[0]], r.Probs[i][order[0]].ToString("0.000000", Inv), classes[order[1]], r.Probs[i][order[1]].ToString("0.000000", Inv),
                    string.Join(",", r.Probs[i].Select(p => p.ToString("0.000000", Inv)))));
            }
            var target = Path.Combine(exportDir, fileName);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.WriteAllText(target, csv.ToString(), new UTF8Encoding(true));
            Console.WriteLine($"[INFO] Predicciones exportadas: {fileName}");
        }
    }

    /// <summary>Enmascara identificadores personales y nombres internos antes de escribir mensajes en un archivo.</summary>
    internal static string Mask(string message)
    {
        var text = System.Text.RegularExpressions.Regex.Replace(message, @"[A-Z]{2,5}_[A-Za-z0-9_]+", "[LOOKUP]");
        text = System.Text.RegularExpressions.Regex.Replace(text, @"\b\d{3}-\d{3}-\d{6,9}\b", "000-000-000000000");
        text = System.Text.RegularExpressions.Regex.Replace(text, @"(Cust Account Number\s*:\s*)\S+", "$1[ID]", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        text = System.Text.RegularExpressions.Regex.Replace(text, @"(Doc\s*:\s*)\S+", "$1[ID]", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        text = System.Text.RegularExpressions.Regex.Replace(text, @"\d{9,}", "[ID]");
        return System.Text.RegularExpressions.Regex.Replace(text, @"\s+", " ").Trim();
    }

    private static string Csv(string value) => "\"" + value.Replace("\"", "\"\"") + "\"";

    // ---------------------------------------------------------------- carga

    internal static List<Example> LoadExamples(string path, ErrorTextNormalizer normalizer)
    {
        var lines = File.ReadAllLines(path, Encoding.UTF8);
        var header = Program.ParseCsvLine(lines[0].TrimStart('﻿'));
        int Col(string name) => header.FindIndex(h => h.Equals(name, StringComparison.OrdinalIgnoreCase));
        var iMsg = Col("ErrorMessage"); var iLegacy = Col("LegacySystemCode"); var iBu = Col("BusinessUnitCode");
        var iType = Col("TransactionType"); var iOrigin = Col("IntegrationOrigin"); var iStatus = Col("StgStatusRaw");
        var iDate = Col("OccurredAt"); var iLabel = Col("Label"); var iDoc = Col("DocumentKey");

        string Get(List<string> c, int i) => i >= 0 && i < c.Count ? c[i] : string.Empty;
        var list = new List<Example>();
        foreach (var line in lines.Skip(1))
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            var c = Program.ParseCsvLine(line);
            var message = Get(c, iMsg);
            var label = Get(c, iLabel);
            if (string.IsNullOrWhiteSpace(message) || string.IsNullOrWhiteSpace(label)) continue;
            var row = new WeightedInput
            {
                ErrorMessage = message,
                LegacySystemCode = Get(c, iLegacy),
                BusinessUnitCode = Get(c, iBu),
                TransactionType = Get(c, iType),
                IntegrationOrigin = Get(c, iOrigin),
                StgStatusRaw = Get(c, iStatus),
                OccurredAt = Get(c, iDate),
                Label = label,
                NormalizedErrorMessage = normalizer.Normalize(message)
            };
            list.Add(new Example(row, label, Get(c, iDoc)));
        }
        return list;
    }

    private static string Pattern(string message)
    {
        var digits = System.Text.RegularExpressions.Regex.Replace(message, @"\d+", "#");
        return System.Text.RegularExpressions.Regex.Replace(digits, @"\s+", " ").Trim();
    }

    internal static string FindRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (Directory.Exists(Path.Combine(dir.FullName, "docs")) && Directory.Exists(Path.Combine(dir.FullName, "backend")))
                return dir.FullName;
            dir = dir.Parent;
        }
        return Directory.GetCurrentDirectory();
    }

    // ---------------------------------------------------------------- salida

    private static void WriteOutputs(string outDir, string[] trainMonths, string validationMonth, List<Example> train, List<Example> validation,
        Dictionary<string, int> classCounts, Dictionary<string, double> weights, int seenPatterns, int trainPatternCount, int validationPatternCount,
        int[] unseenIdx, List<Summary> summaries, Summary best, Predictions bestResult, int[] truth, string[] classes, Calibration calibration,
        RulesReport? rules, int iterations, int seed)
    {
        string F(double v) => v.ToString("0.0000", Inv);
        string P(double v) => (v * 100).ToString("0.00", Inv) + " %";

        var md = new StringBuilder();
        md.AppendLine("# Comparación de entrenadores (conjunto de validación)");
        md.AppendLine();
        md.AppendLine($"- Generado: {DateTime.Now:yyyy-MM-dd HH:mm}");
        md.AppendLine($"- Entrenamiento: {string.Join(" y ", trainMonths)} ({train.Count} mensajes). Validación: {validationMonth} ({validation.Count} mensajes).");
        md.AppendLine($"- Patrones distintos: entrenamiento {trainPatternCount}, validación {validationPatternCount}; {seenPatterns} de los {validationPatternCount} de validación ya aparecían en el entrenamiento.");
        md.AppendLine($"- Bootstrap: {iterations} repeticiones, semilla {seed}, remuestreo por mensaje. IC al 95 %.");
        md.AppendLine();
        md.AppendLine("## Peso por clase");
        md.AppendLine();
        md.AppendLine("| Categoría | Entrenamiento | Validación | Peso |");
        md.AppendLine("|---|---:|---:|---:|");
        foreach (var kv in classCounts.OrderByDescending(x => x.Value))
            md.AppendLine($"| {kv.Key} | {kv.Value} | {validation.Count(v => v.Label == kv.Key)} | {weights[kv.Key].ToString("0.00", Inv)} |");
        md.AppendLine();
        md.AppendLine("## Entrenadores");
        md.AppendLine();
        md.AppendLine("| Entrenador | Pesos | F1 macro | IC 95 % F1 macro | Exactitud | Top-2 | IC 95 % Top-2 | Pérdida logarítmica |");
        md.AppendLine("|---|:-:|---:|---|---:|---:|---|---:|");
        foreach (var s in summaries)
            md.AppendLine($"| {s.Name} | {(s.UsedWeights ? "sí" : "no")} | {F(s.MacroF1)} | [{F(s.MacroF1Lo)}; {F(s.MacroF1Hi)}] | {P(s.Accuracy)} | {P(s.Top2)} | [{P(s.Top2Lo)}; {P(s.Top2Hi)}] | {F(s.LogLoss)} |");
        md.AppendLine();
        md.AppendLine($"**Mejor entrenador por F1 macro:** {best.Name} ({F(best.MacroF1)}).");
        md.AppendLine();
        md.AppendLine($"## Métricas por categoría ({best.Name})");
        md.AppendLine();
        md.AppendLine("| Categoría | Soporte | Precisión | Sensibilidad | F1 |");
        md.AppendLine("|---|---:|---:|---:|---:|");
        foreach (var c in best.PerClass)
            md.AppendLine($"| {c.Class} | {c.Support} | {F(c.Precision)} | {F(c.Recall)} | {F(c.F1)} |");
        md.AppendLine();

        md.AppendLine("## Mensajes con patrón no visto en el entrenamiento");
        md.AppendLine();
        var pred = bestResult.Pred;
        var unseenCorrect = unseenIdx.Count(i => pred[i] == truth[i]);
        md.AppendLine($"Hay {unseenIdx.Length} mensajes de validación cuyo patrón no apareció en el entrenamiento; el clasificador acertó {unseenCorrect}. " +
                      "Con tan pocos casos no se calculan métricas por clase.");
        md.AppendLine();

        md.AppendLine("## Calibración (diagrama de confiabilidad)");
        md.AppendLine();
        md.AppendLine($"Error de calibración esperado (ECE): {F(calibration.Ece)}.");
        md.AppendLine();
        md.AppendLine("| Confianza | Mensajes | Confianza media | Exactitud observada |");
        md.AppendLine("|---|---:|---:|---:|");
        foreach (var r in calibration.Reliability.Where(r => r.Count > 0))
            md.AppendLine($"| {r.Lower.ToString("0.0", Inv)} - {r.Upper.ToString("0.0", Inv)} | {r.Count} | {F(r.MeanConfidence)} | {F(r.Accuracy)} |");
        md.AppendLine();
        md.AppendLine("## Cobertura y riesgo según el umbral");
        md.AppendLine();
        md.AppendLine("| Umbral | Cobertura | Casos aceptados | Errores | Riesgo |");
        md.AppendLine("|---:|---:|---:|---:|---:|");
        foreach (var r in calibration.CoverageRisk)
            md.AppendLine($"| {r.Threshold.ToString("0.00", Inv)} | {P(r.Coverage)} | {r.Accepted} | {r.Errors} | {P(r.Risk)} |");
        md.AppendLine();

        if (rules is not null)
        {
            md.AppendLine("## Clasificador frente al motor de reglas (mismo conjunto)");
            md.AppendLine();
            md.AppendLine($"- Reglas activas: {rules.RuleCount}. Cobertura: {P(rules.Coverage)}. Precisión sobre lo que cubren: {P(rules.PrecisionOnCovered)}.");
            md.AppendLine($"- F1 macro del motor de reglas: {F(rules.MacroF1)} [{F(rules.MacroF1Lo)}; {F(rules.MacroF1Hi)}] (un mensaje sin regla cuenta como error).");
            md.AppendLine($"- F1 macro del clasificador ({rules.ClassifierName}, con pesos por clase): {F(rules.ClassifierMacroF1)}.");
            md.AppendLine($"- Bootstrap pareado de la diferencia de F1 macro ({rules.ClassifierName} - motor de reglas), {iterations} repeticiones, semilla {seed}, " +
                          $"remuestreo por {rules.ResamplingUnit}: " +
                          $"{F(rules.DiffMean)}, IC 95 % [{F(rules.DiffLo)}; {F(rules.DiffHi)}].");
            md.AppendLine($"- Mensajes sin ninguna regla: {rules.UncoveredCount}. Exactitud del clasificador en ellos: {P(rules.ClassifierAccuracyUncovered)}.");
            md.AppendLine();
            md.AppendLine("| Categoría | Soporte | Precisión (reglas) | Sensibilidad (reglas) | F1 (reglas) |");
            md.AppendLine("|---|---:|---:|---:|---:|");
            foreach (var c in rules.PerClass)
                md.AppendLine($"| {c.Class} | {c.Support} | {F(c.Precision)} | {F(c.Recall)} | {F(c.F1)} |");
            md.AppendLine();
        }

        md.AppendLine("> Resultado de validación (julio). Sirve para elegir el entrenador y calibrar el umbral; la prueba de la hipótesis H2 se hace con los mensajes de agosto.");
        File.WriteAllText(Path.Combine(outDir, "comparacion-entrenadores.md"), md.ToString(), new UTF8Encoding(true));

        // Matriz de confusión del mejor entrenador
        var cm = new StringBuilder();
        cm.AppendLine("Real\\Predicho," + string.Join(",", classes));
        for (var t = 0; t < classes.Length; t++)
        {
            var row = classes.Select((_, p) => Enumerable.Range(0, truth.Length).Count(i => truth[i] == t && pred[i] == p));
            cm.AppendLine(classes[t] + "," + string.Join(",", row));
        }
        File.WriteAllText(Path.Combine(outDir, "matriz-confusion-mejor-entrenador.csv"), cm.ToString(), new UTF8Encoding(true));

        var json = new
        {
            Generado = DateTime.Now.ToString("O"),
            Entrenamiento = new { Meses = trainMonths, Mensajes = train.Count },
            Validacion = new { Mes = validationMonth, Mensajes = validation.Count },
            Bootstrap = new { Repeticiones = iterations, Semilla = seed },
            MejorEntrenador = best.Name,
            Entrenadores = summaries,
            Calibracion = calibration,
            ReglasVsClasificador = rules
        };
        File.WriteAllText(Path.Combine(outDir, "comparacion-entrenadores.json"),
            JsonSerializer.Serialize(json, new JsonSerializerOptions { WriteIndented = true }), new UTF8Encoding(true));

        Console.WriteLine($"\n[ÉXITO] Reporte: {Path.Combine(outDir, "comparacion-entrenadores.md")}");
    }
}
