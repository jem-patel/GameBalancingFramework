using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

public enum ManualBalanceSaveMode
{
    CreateNew,
    Overwrite
}

public static class ManualBalanceCsvRepository
{
    private const string SessionsSuffix = "_ManualBalanceSessions.csv";
    private const string ValuesSuffix = "_ManualBalanceValues.csv";

    public static string Save(
        ManualBalanceRunResult result,
        ManualBalanceSaveMode mode)
    {
        if (result == null)
            throw new ArgumentNullException(nameof(result));

        string sceneName = SafeFileName(result.SceneName);

        string folder = Path.Combine(
            Application.dataPath,
            "ManualTesting");

        Directory.CreateDirectory(folder);

        string sessionsPath =
            Path.Combine(folder, sceneName + SessionsSuffix);
        string valuesPath =
            Path.Combine(folder, sceneName + ValuesSuffix);

        if (mode == ManualBalanceSaveMode.Overwrite)
        {
            RemoveSessionRows(sessionsPath, result.SessionId);
            RemoveSessionRows(valuesPath, result.SessionId);
        }

        AppendSession(sessionsPath, result);
        AppendValues(valuesPath, result);

        result.SavedToCsv = true;
        result.CsvFolder = folder;
        ManualBalanceSessionStore.SaveResult(result);
        return folder;
    }

    private static void AppendSession(string path, ManualBalanceRunResult result)
    {
        bool writeHeader = !File.Exists(path) || new FileInfo(path).Length == 0;

        using var stream = new FileStream(
            path,
            FileMode.Append,
            FileAccess.Write,
            FileShare.Read);

        using var writer = new StreamWriter(
            stream,
            new UTF8Encoding(true));
        if (writeHeader)
        {
            writer.WriteLine("SessionId," +
                "GameName," +
                "SceneName," +
                "ParticipantId," +
                "Attempt," +
                "StartedUtc," +
                "CompletedUtc," +
                "EnvironmentCount," +
                "ObjectivesMet," +
                "TotalObjectives," +
                "OverallScore," +
                "AllObjectivesMet");
        }

        writer.WriteLine(string.Join(",", new[]
        {
            Csv(result.SessionId),
            Csv(result.GameName),
            Csv(result.SceneName),
            Csv(result.ParticipantId),
            result.Attempt.ToString(CultureInfo.InvariantCulture),
            Csv(result.StartedUtc.ToString("O", CultureInfo.InvariantCulture)),
            Csv(result.CompletedUtc.ToString("O", CultureInfo.InvariantCulture)),
            result.EnvironmentCount.ToString(CultureInfo.InvariantCulture),
            result.ObjectivesMet.ToString(CultureInfo.InvariantCulture),
            result.TotalObjectives.ToString(CultureInfo.InvariantCulture),
            result.OverallScore.ToString("0.####", CultureInfo.InvariantCulture),
            result.AllObjectivesMet ? "1" : "0"
        }));
    }

    private static void AppendValues(string path, ManualBalanceRunResult result)
    {
        bool writeHeader = !File.Exists(path) || new FileInfo(path).Length == 0;

        using var stream = new FileStream(
            path,
            FileMode.Append,
            FileAccess.Write,
            FileShare.Read);

        using var writer = new StreamWriter(
            stream,
            new UTF8Encoding(true));
        if (writeHeader)
        {
            writer.WriteLine("SessionId," +
                "ValueType," +
                "GroupName," +
                "ScriptClass," +
                "VariableName," +
                "EnvironmentIndex," +
                "EnvironmentName," +
                "Value," +
                "MinBound," +
                "MaxBound," +
                "LowerTarget," +
                "UpperTarget," +
                "Score," +
                "Met");
        }

        foreach (ManualBalanceParameterRecord parameter in result.Parameters)
        {
            writer.WriteLine(string.Join(",", new[]
            {
                Csv(result.SessionId), Csv("Parameter"), Csv(parameter.GroupName),
                Csv(parameter.ScriptClass), Csv(parameter.VariableName),
                string.Empty, string.Empty, Number(parameter.Value),
                Number(parameter.MinBound), Number(parameter.MaxBound),
                string.Empty, string.Empty, string.Empty, string.Empty
            }));
        }

        foreach (ManualBalanceObjectiveRecord objective in result.Objectives)
        {
            foreach (ManualBalanceEnvironmentObjectiveRecord environment in objective.Environments)
            {
                writer.WriteLine(string.Join(",", new[]
                {
                    Csv(result.SessionId), Csv("Objective"), Csv(objective.GroupName),
                    Csv(objective.ScriptClass), Csv(objective.VariableName),
                    environment.EnvironmentIndex.ToString(CultureInfo.InvariantCulture),
                    Csv(environment.EnvironmentName), Number(environment.MeasuredValue),
                    Number(objective.MinBound), Number(objective.MaxBound),
                    Number(objective.LowerTarget), Number(objective.UpperTarget),
                    Number(environment.Score), environment.Met ? "1" : "0"
                }));
            }
        }
    }

    private static void RemoveSessionRows(string path, string sessionId)
    {
        if (!File.Exists(path))
            return;

        string[] lines = File.ReadAllLines(path);
        if (lines.Length == 0)
            return;

        string quotedId = Csv(sessionId);
        IEnumerable<string> retained = lines.Take(1).Concat(
            lines.Skip(1).Where(line =>
                !line.StartsWith(quotedId + ",", StringComparison.Ordinal)));

        File.WriteAllLines(path, retained, new UTF8Encoding(true));
    }

    private static string Number(float value) =>
        value.ToString("0.####", CultureInfo.InvariantCulture);

    private static string Csv(string value)
    {
        string safe = value ?? string.Empty;
        return $"\"{safe.Replace("\"", "\"\"")}\"";
    }

    private static string SafeFileName(string value)
    {
        string safe = string.IsNullOrWhiteSpace(value) ? "Game" : value;
        foreach (char invalid in Path.GetInvalidFileNameChars())
            safe = safe.Replace(invalid, '_');
        return safe;
    }
}