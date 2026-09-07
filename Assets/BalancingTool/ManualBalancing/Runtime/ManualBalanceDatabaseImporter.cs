using System;
using Newtonsoft.Json.Linq;

public static class ManualBalanceDatabaseImporter
{
    public static void Import(
        string databaseName,
        ManualBalanceRunResult result,
        int precision = 4)
    {
        if (string.IsNullOrWhiteSpace(databaseName))
            throw new ArgumentException("A database name is required.", nameof(databaseName));
        if (result == null)
            throw new ArgumentNullException(nameof(result));

        JObject session = JObject.FromObject(new
        {
            result.SessionId,
            result.GameName,
            result.SceneName,
            result.ParticipantId,
            result.Attempt,
            StartedUtc = result.StartedUtc.ToString("O"),
            CompletedUtc = result.CompletedUtc.ToString("O"),
            result.EnvironmentCount,
            result.ObjectivesMet,
            result.TotalObjectives,
            result.OverallScore,
            result.AllObjectivesMet
        });

        CreateDatabaseTables.InsertDataOnly(
            databaseName,
            session.ToString(),
            "ManualBalanceSessions",
            precision);

        foreach (ManualBalanceParameterRecord parameter in result.Parameters)
        {
            JObject row = JObject.FromObject(parameter);
            row["SessionId"] = result.SessionId;
            row["ValueType"] = "Parameter";

            CreateDatabaseTables.InsertDataOnly(
                databaseName,
                row.ToString(),
                "ManualBalanceValues",
                precision);
        }

        foreach (ManualBalanceObjectiveRecord objective in result.Objectives)
        {
            foreach (ManualBalanceEnvironmentObjectiveRecord environment in objective.Environments)
            {
                JObject row = new JObject
                {
                    ["SessionId"] = result.SessionId,
                    ["ValueType"] = "Objective",
                    ["GroupName"] = objective.GroupName,
                    ["ScriptClass"] = objective.ScriptClass,
                    ["VariableName"] = objective.VariableName,
                    ["EnvironmentIndex"] = environment.EnvironmentIndex,
                    ["EnvironmentName"] = environment.EnvironmentName,
                    ["Value"] = environment.MeasuredValue,
                    ["MinBound"] = objective.MinBound,
                    ["MaxBound"] = objective.MaxBound,
                    ["LowerTarget"] = objective.LowerTarget,
                    ["UpperTarget"] = objective.UpperTarget,
                    ["Score"] = environment.Score,
                    ["Met"] = environment.Met
                };

                CreateDatabaseTables.InsertDataOnly(
                    databaseName,
                    row.ToString(),
                    "ManualBalanceValues",
                    precision);
            }
        }
    }
}
