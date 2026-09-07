using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json.Linq;
using UnityEngine;


[Serializable]
public sealed class ManualTestingAggregationResult
{
    public int TestConfiguration;
    public string AggregationMethod;
    public float SuccessRate;
    public bool HasGenerationMetadata;
    public int TotalGenerations;
}

public static class SequentialExperimentRepository
{
    private const string SummaryTableName = "SequentialAutomationSummary";

    public static void InsertSummary(string databaseName, SequentialExperimentResult result)
    {
        if (string.IsNullOrWhiteSpace(databaseName) || result == null)
            return;

        // The generic InsertDataOnly path requires an existing SQL table
        //the final arithmetic and max/min result matrices are still exported as CSV by ExportMatrix
        try
        {
            string safeDatabaseName = SanitiseFilePart(databaseName);
            string path = Path.Combine(Application.persistentDataPath, $"{safeDatabaseName}_SequentialAutomationSummary.jsonl");

            string json = JObject.FromObject(result).ToString(Newtonsoft.Json.Formatting.None);
            File.AppendAllText(path, json + Environment.NewLine, Encoding.UTF8);
        }
        catch (Exception exception)
        {
            Debug.LogError($"[Experiment] Summary persistence failed: {exception.Message}");
        }
    }

    public static string ExportMatrix(
        string databaseName,
        IReadOnlyCollection<SequentialExperimentResult> results,
        string aggregationName,
        Func<SequentialExperimentResult, float> successSelector)
    {
        string safeAggregation = SanitiseFilePart(aggregationName);
        string safeDatabaseName = SanitiseFilePart(databaseName);
        string fileName = $"{safeDatabaseName}_Sequential_{safeAggregation}_{DateTime.UtcNow:yyyyMMdd_HHmmss}.csv";
        string path = Path.Combine(Application.persistentDataPath, fileName);

        IReadOnlyCollection<SequentialExperimentResult> safeResults =
            results ?? Array.Empty<SequentialExperimentResult>();

        List<string> permutations = safeResults
            .Select(r => r.PermutationId)
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Distinct()
            .ToList();

        int maximumAttempt = safeResults.Count == 0 ? 0 : safeResults.Max(r => r.AttemptIndex);

        using (var writer = new StreamWriter(path, false, new UTF8Encoding(true)))
        {
            var header = new List<string> { "Attempt" };

            foreach (string permutation in permutations)
            {
                header.Add($"{permutation} Status");
                header.Add($"{permutation} SR (%)");
                header.Add($"{permutation} Gen");
            }

            writer.WriteLine(string.Join(",", header.Select(Csv)));

            for (int attempt = 1; attempt <= maximumAttempt; attempt++)
            {
                var row = new List<string> { attempt.ToString(CultureInfo.InvariantCulture) };

                foreach (string permutation in permutations)
                {
                    SequentialExperimentResult result = safeResults.FirstOrDefault(r =>
                        r.PermutationId == permutation &&
                        r.AttemptIndex == attempt);

                    if (result == null)
                    {
                        row.Add("N/A");
                        row.Add("N/A");
                        row.Add("N/A");
                    }
                    else if (!result.Balanced)
                    {
                        row.Add("Failed");
                        row.Add("N/A");
                        row.Add(result.TotalGenerations.ToString(CultureInfo.InvariantCulture));
                    }
                    else
                    {
                        row.Add("Success");
                        row.Add((successSelector(result) * 100f).ToString("0.##", CultureInfo.InvariantCulture));
                        row.Add(result.TotalGenerations.ToString(CultureInfo.InvariantCulture));
                    }
                }

                writer.WriteLine(string.Join(",", row.Select(Csv)));
            }
        }

        return path;
    }


    public static string ExportManualTestingMatrix(
        string databaseName,
        IReadOnlyCollection<ManualTestingAggregationResult> results,
        string aggregationMethod,
        string aggregationLabel = null)
    {
        string displayAggregation = string.IsNullOrWhiteSpace(aggregationLabel)
            ? aggregationMethod
            : aggregationLabel;

        string safeAggregation = SanitiseFilePart(displayAggregation);
        string safeDatabaseName = SanitiseFilePart(databaseName);
        string fileName =
            $"{safeDatabaseName}_ManualTesting_{safeAggregation}_{DateTime.UtcNow:yyyyMMdd_HHmmss}.csv";
        string path = Path.Combine(Application.persistentDataPath, fileName);

        List<ManualTestingAggregationResult> selectedResults =
            (results ?? Array.Empty<ManualTestingAggregationResult>())
            .Where(result =>
                result != null &&
                string.Equals(
                    result.AggregationMethod,
                    aggregationMethod,
                    StringComparison.Ordinal))
            .OrderBy(result => result.TestConfiguration)
            .ToList();

        using (var writer = new StreamWriter(path, false, new UTF8Encoding(true)))
        {
            writer.WriteLine(string.Join(",", new[]
            {
                Csv("Test Configuration"),
                Csv("Status"),
                Csv("SR (%)"),
                Csv("Gen")
            }));

            foreach (ManualTestingAggregationResult result in selectedResults)
            {
                string status = result.HasGenerationMetadata
                    ? "Success"
                    : "N/A";

                string generation = result.HasGenerationMetadata
                    ? result.TotalGenerations.ToString(CultureInfo.InvariantCulture)
                    : "N/A";

                writer.WriteLine(string.Join(",", new[]
                {
                    Csv(result.TestConfiguration.ToString(CultureInfo.InvariantCulture)),
                    Csv(status),
                    Csv((result.SuccessRate * 100f).ToString("0.##", CultureInfo.InvariantCulture)),
                    Csv(generation)
                }));
            }
        }

        return path;
    }

    private static string Csv(string value)
    {
        string safe = value ?? string.Empty;
        return $"\"{safe.Replace("\"", "\"\"")}\"";
    }

    private static string SanitiseFilePart(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return "Results";

        return new string(value.Select(c =>
            char.IsLetterOrDigit(c) || c == '_' || c == '-' ? c : '_').ToArray());
    }
}