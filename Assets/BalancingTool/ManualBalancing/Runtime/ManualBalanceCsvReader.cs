using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using UnityEngine;

public static class ManualBalanceCsvReader
{
    private const string SessionsSuffix = "_ManualBalanceSessions.csv";
    private const string ValuesSuffix = "_ManualBalanceValues.csv";

    public static List<ManualBalanceSavedAttempt> Load(string sceneName)
    {
        string safeSceneName = SafeFileName(sceneName);

        var merged =
            new Dictionary<string, ManualBalanceSavedAttempt>(
                StringComparer.Ordinal);

        foreach ((string sessionsPath, string valuesPath) in
                 EnumerateHistorySources(safeSceneName))
        {
            if (!File.Exists(sessionsPath))
                continue;

            Dictionary<string, ManualBalanceSavedAttempt> sourceAttempts =
                ReadSessions(sessionsPath);

            if (File.Exists(valuesPath))
                ReadParameterValues(valuesPath, sourceAttempts);

            foreach (var pair in sourceAttempts)
            {
                if (!merged.ContainsKey(pair.Key))
                    merged.Add(pair.Key, pair.Value);
            }
        }

        return merged.Values
            .OrderByDescending(item => item.CompletedUtc)
            .ThenByDescending(item => item.Attempt)
            .ToList();
    }

    private static IEnumerable<(string sessionsPath, string valuesPath)>
        EnumerateHistorySources(string safeSceneName)
    {
        string currentFolder = Path.Combine(
            Application.dataPath,
            "ManualTesting");

        yield return (
            Path.Combine(currentFolder, safeSceneName + SessionsSuffix),
            Path.Combine(currentFolder, safeSceneName + ValuesSuffix));

        string legacyFolder = Path.Combine(
            Application.persistentDataPath,
            "ManualBalances",
            safeSceneName);

        yield return (
            Path.Combine(legacyFolder, "ManualBalanceSessions.csv"),
            Path.Combine(legacyFolder, "ManualBalanceValues.csv"));

        yield return (
            Path.Combine(legacyFolder, safeSceneName + SessionsSuffix),
            Path.Combine(legacyFolder, safeSceneName + ValuesSuffix));
    }

    private static Dictionary<string, ManualBalanceSavedAttempt> ReadSessions(
        string path)
    {
        var attempts =
            new Dictionary<string, ManualBalanceSavedAttempt>(
                StringComparer.Ordinal);

        string[] lines = ReadAllLinesShared(path);

        for (int i = 1; i < lines.Length; i++)
        {
            List<string> cells = ParseLine(lines[i]);
            if (cells.Count < 12)
                continue;

            var attempt = new ManualBalanceSavedAttempt
            {
                SessionId = cells[0],
                GameName = cells[1],
                SceneName = cells[2],
                ParticipantId = cells[3],
                Attempt = ParseInt(cells[4]),
                CompletedUtc = ParseDate(cells[6]),
                EnvironmentCount = ParseInt(cells[7]),
                ObjectivesMet = ParseInt(cells[8]),
                TotalObjectives = ParseInt(cells[9]),
                OverallScore = ParseFloat(cells[10]),
                AllObjectivesMet = cells[11] == "1" ||
                                   bool.TryParse(cells[11], out bool passed) && passed
            };

            if (!string.IsNullOrWhiteSpace(attempt.SessionId))
                attempts[attempt.SessionId] = attempt;
        }

        return attempts;
    }

    private static void ReadParameterValues(
        string path,
        Dictionary<string, ManualBalanceSavedAttempt> attempts)
    {
        string[] lines = ReadAllLinesShared(path);

        for (int i = 1; i < lines.Length; i++)
        {
            List<string> cells = ParseLine(lines[i]);
            if (cells.Count < 14)
                continue;

            string sessionId = cells[0];
            string valueType = cells[1];

            if (!string.Equals(
                    valueType,
                    "Parameter",
                    StringComparison.OrdinalIgnoreCase) ||
                !attempts.TryGetValue(sessionId, out var attempt))
            {
                continue;
            }

            attempt.Parameters.Add(new ManualBalanceParameterRecord
            {
                GroupName = cells[2],
                ScriptClass = cells[3],
                VariableName = cells[4],
                Value = ParseFloat(cells[7]),
                MinBound = ParseFloat(cells[8]),
                MaxBound = ParseFloat(cells[9])
            });
        }
    }

    private static List<string> ParseLine(string line)
    {
        var result = new List<string>();
        if (line == null)
            return result;

        var current = new System.Text.StringBuilder();
        bool quoted = false;

        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];

            if (c == '"')
            {
                if (quoted && i + 1 < line.Length && line[i + 1] == '"')
                {
                    current.Append('"');
                    i++;
                }
                else
                {
                    quoted = !quoted;
                }

                continue;
            }

            if (c == ',' && !quoted)
            {
                result.Add(current.ToString());
                current.Clear();
                continue;
            }

            current.Append(c);
        }

        result.Add(current.ToString());
        return result;
    }

    private static string[] ReadAllLinesShared(string path)
    {
        const int attempts = 5;
        const int retryDelayMs = 25;

        IOException lastException = null;

        for (int attempt = 1; attempt <= attempts; attempt++)
        {
            try
            {
                var lines = new List<string>();

                using var stream = new FileStream(
                    path,
                    FileMode.Open,
                    FileAccess.Read,
                    FileShare.ReadWrite | FileShare.Delete);

                using var reader = new StreamReader(stream);

                string line;
                while ((line = reader.ReadLine()) != null)
                    lines.Add(line);

                return lines.ToArray();
            }
            catch (IOException exception)
            {
                lastException = exception;

                if (attempt < attempts)
                    Thread.Sleep(retryDelayMs);
            }
        }

        throw new IOException(
            $"Manual Balance CSV is currently locked: {path}",
            lastException);
    }

    private static int ParseInt(string value) =>
        int.TryParse(
            value,
            NumberStyles.Integer,
            CultureInfo.InvariantCulture,
            out int parsed)
            ? parsed
            : 0;

    private static float ParseFloat(string value) =>
        float.TryParse(
            value,
            NumberStyles.Float,
            CultureInfo.InvariantCulture,
            out float parsed)
            ? parsed
            : 0f;

    private static DateTime ParseDate(string value) =>
        DateTime.TryParse(
            value,
            CultureInfo.InvariantCulture,
            DateTimeStyles.RoundtripKind,
            out DateTime parsed)
            ? parsed
            : DateTime.MinValue;

    private static string SafeFileName(string value)
    {
        string safe = string.IsNullOrWhiteSpace(value) ? "Game" : value;

        foreach (char invalid in Path.GetInvalidFileNameChars())
            safe = safe.Replace(invalid, '_');

        return safe;
    }
}