using System;
using System.Collections.Generic;

[Serializable]
public sealed class ManualBalanceParameterRecord
{
    public string GroupName;
    public string ScriptClass;
    public string VariableName;
    public float Value;
    public float MinBound;
    public float MaxBound;
    public string SqlType;
}

[Serializable]
public sealed class ManualBalanceEnvironmentObjectiveRecord
{
    public int EnvironmentIndex;
    public string EnvironmentName;
    public float MeasuredValue;
    public float Score;
    public bool Met;
}

[Serializable]
public sealed class ManualBalanceObjectiveRecord
{
    public string GroupName;
    public string ScriptClass;
    public string VariableName;
    public float LowerTarget;
    public float UpperTarget;
    public float MinBound;
    public float MaxBound;
    public float AverageMeasuredValue;
    public float MinimumMeasuredValue;
    public float MaximumMeasuredValue;
    public float AverageScore;
    public bool MetAcrossAllEnvironments;
    public List<ManualBalanceEnvironmentObjectiveRecord> Environments = new();
}

[Serializable]
public sealed class ManualBalanceRunRequest
{
    public bool Active;
    public string SessionId;
    public string GameName;
    public string SceneName;
    public string ParticipantId;
    public int Attempt;
    public DateTime CreatedUtc;
    public int OriginalBalancingMode;
    public bool OriginalBalancerEnabled;
    public float EvaluationScoreTolerance;
    public List<ManualBalanceParameterRecord> Parameters = new();
    public List<ManualBalanceObjectiveRecord> Objectives = new();
}

[Serializable]
public sealed class ManualBalanceRunResult
{
    public string SessionId;
    public string GameName;
    public string SceneName;
    public string ParticipantId;
    public int Attempt;
    public DateTime StartedUtc;
    public DateTime CompletedUtc;
    public int EnvironmentCount;
    public int ObjectivesMet;
    public int TotalObjectives;
    public float OverallScore;
    public bool AllObjectivesMet;
    public bool SavedToCsv;
    public string CsvFolder;
    public List<ManualBalanceParameterRecord> Parameters = new();
    public List<ManualBalanceObjectiveRecord> Objectives = new();
}


[Serializable]
public sealed class ManualBalanceSavedAttempt
{
    public string SessionId;
    public string GameName;
    public string SceneName;
    public string ParticipantId;
    public int Attempt;
    public DateTime CompletedUtc;
    public int EnvironmentCount;
    public int ObjectivesMet;
    public int TotalObjectives;
    public float OverallScore;
    public bool AllObjectivesMet;
    public List<ManualBalanceParameterRecord> Parameters = new();
}