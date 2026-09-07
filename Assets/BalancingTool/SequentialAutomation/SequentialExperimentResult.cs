using System;
using System.Collections.Generic;
using Newtonsoft.Json;

[Serializable]
public sealed class SequentialExperimentResult
{
    public string ExperimentId;
    public int PermutationIndex;
    public string PermutationId;
    public string ObjectiveOrder;
    public int CandidateIndex;
    public int AttemptIndex;
    public bool Balanced;
    public int TotalGenerations;
    public float BalancingEvaluationScore;
    public double BalancingSeconds;
    public string CandidateGenesJson;
    public string ObjectiveGenerationCountsJson;
    public string FailureReason;
    public float ArithmeticSuccessRate;
    public float MaxMinSuccessRate;
    public DateTime StartedUtc;
    public DateTime CompletedUtc;

    public static string SerializeGenes(float[] genes) =>
        JsonConvert.SerializeObject(genes);

    public static string SerializeGenerationCounts(Dictionary<string, int> counts) =>
        JsonConvert.SerializeObject(counts);
}
