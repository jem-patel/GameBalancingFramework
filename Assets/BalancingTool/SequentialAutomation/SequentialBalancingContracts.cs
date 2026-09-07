using System.Collections.Generic;
using System.Linq;

public sealed class SequentialBalanceResult
{
    public bool Balanced { get; }
    public float[] CandidateGenes { get; }
    public int TotalGenerations { get; }
    public float EvaluationScore { get; }
    public double ElapsedSeconds { get; }
    public IReadOnlyDictionary<string, int> ObjectiveGenerations { get; }
    public string FailureReason { get; }

    private SequentialBalanceResult(
        bool balanced,
        float[] candidateGenes,
        int totalGenerations,
        float evaluationScore,
        double elapsedSeconds,
        IReadOnlyDictionary<string, int> objectiveGenerations,
        string failureReason)
    {
        Balanced = balanced;
        CandidateGenes = candidateGenes;
        TotalGenerations = totalGenerations;
        EvaluationScore = evaluationScore;
        ElapsedSeconds = elapsedSeconds;
        ObjectiveGenerations = objectiveGenerations;
        FailureReason = failureReason;
    }

    public static SequentialBalanceResult Success(
        float[] genes,
        int generations,
        float fitness,
        double elapsedSeconds,
        IReadOnlyDictionary<string, int> objectiveGenerations)
    {
        return new SequentialBalanceResult(
            true,
            genes?.ToArray(),
            generations,
            fitness,
            elapsedSeconds,
            Copy(objectiveGenerations),
            null);
    }

    public static SequentialBalanceResult Failure(
        int generations,
        double elapsedSeconds,
        IReadOnlyDictionary<string, int> objectiveGenerations,
        string reason)
    {
        return new SequentialBalanceResult(
            false,
            null,
            generations,
            0f,
            elapsedSeconds,
            Copy(objectiveGenerations),
            reason);
    }

    private static IReadOnlyDictionary<string, int> Copy(
        IReadOnlyDictionary<string, int> source)
    {
        return source == null
            ? new Dictionary<string, int>()
            : new Dictionary<string, int>(source);
    }
}

public sealed class CandidateTestResult
{
    public int SuccessfulRuns { get; }
    public int TotalRuns { get; }
    public double ElapsedSeconds { get; }

    public CandidateTestResult(int successfulRuns, int totalRuns, double elapsedSeconds)
    {
        SuccessfulRuns = successfulRuns;
        TotalRuns = totalRuns;
        ElapsedSeconds = elapsedSeconds;
    }
}
