using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class EvaluationContext
{
    public BalancerConfiguration Config { get; }
    public GameObject Environment { get; }

    public EvaluationContext(BalancerConfiguration config, GameObject environment)
    {
        Config = config;
        Environment = environment;
    }

    public Dictionary<string, float> ExtractVariableSnapshot()
    {
        var snapshot = new Dictionary<string, float>();

        foreach (var group in Config.balancerConfigObjectiveItemGroupData)
        {
            foreach (var item in group.balancerConfigObjectiveItemData.Where(i => i.enabled))
            {
                float value = ObjectiveEvaluator.FindScriptValue(Environment, group.scriptClassName, item.objectiveVariableName);
                snapshot[item.objectiveVariableName] = value;
            }
        }

        return snapshot;
    }
}

public class ObjectiveScore
{
    public float Value { get; }
    public bool IsMaximized { get; }

    public ObjectiveScore(float value, bool isMaximized)
    {
        Value = value;
        IsMaximized = isMaximized;
    }
}
public class ObjectiveResult
{
    public float ScalarFitness { get; }
    public List<ObjectiveScore> Objectives { get; }

    public ObjectiveResult(float scalarFitness, List<ObjectiveScore> objectives)
    {
        ScalarFitness = scalarFitness;
        Objectives = objectives;
    }
}

public class DualTestingResult
{
    public float ArithmeticScore { get; }
    public float MaxMinScore { get; }
    public List<ObjectiveScore> Objectives { get; }

    public DualTestingResult(
        float arithmeticScore,
        float maxMinScore,
        List<ObjectiveScore> objectives)
    {
        ArithmeticScore = arithmeticScore;
        MaxMinScore = maxMinScore;
        Objectives = objectives;
    }
}

public class ObjectiveEvaluator
{
    public float CalculateObjectiveScore(EvaluationContext context)
    {
        var result = CalculateObjectiveResult(context);
        return result.ScalarFitness;
    }

    public ObjectiveResult CalculateObjectiveResult(EvaluationContext context)
    {
        var snapshot = context.ExtractVariableSnapshot();
        return CalculateObjectiveResult(context.Config, snapshot);
    }
    public float CalculateObjectiveFromSnapshot(BalancerConfiguration config, Dictionary<string, float> snapshot)
    {
        return CalculateObjectiveResult(config, snapshot).ScalarFitness;
    }

    public ObjectiveResult CalculateObjectiveResult(BalancerConfiguration config, Dictionary<string, float> snapshot)
    {
        var scores = ComputeScores(config, snapshot);

        // Compute scalar using the configured aggregation strategy
        float scalar = AggregateScores(config, scores);

        // In Pareto mode, GA will ignore 'scalar' for selection and use 'scores' instead,
        // but scalar is still for DB, logging, and stopping
        return new ObjectiveResult(scalar, scores);
    }

    public DualTestingResult CalculateDualTestingScores(
        BalancerConfiguration config,
        Dictionary<string, float> snapshot)
    {
        List<ObjectiveScore> scores = ComputeScores(config, snapshot);

        return new DualTestingResult(
            EvaluationStrategies.ArithmeticMean(scores),
            EvaluationStrategies.MaxMin(scores),
            scores);
    }

    public float CalculateObjectiveMainThreadSafe(EvaluationContext context, out Dictionary<string, float> snapshot)
    {
        snapshot = context.ExtractVariableSnapshot();
        return 0;
    }

    private List<ObjectiveScore> ComputeScores(BalancerConfiguration config, Dictionary<string, float> variableValues)
    {
        var scores = new List<ObjectiveScore>();

        foreach (var kvp in variableValues)
        {
            var itemData = config.balancerConfigObjectiveItemGroupData
                .SelectMany(g => g.balancerConfigObjectiveItemData)
                .FirstOrDefault(i => i.objectiveVariableName == kvp.Key);

            if (itemData == null) continue;

            float score = CalculateEvaluationScore(itemData, kvp.Value);
            scores.Add(new ObjectiveScore(score, itemData.maximisedMinimised));
        }

        return scores;
    }

    private float AggregateScores(BalancerConfiguration config, List<ObjectiveScore> scores)
    {
        return config.MultiObjectiveEvaluationMethod switch
        {
            "Arithmetic Mean (Simple Average)" => EvaluationStrategies.ArithmeticMean(scores),
            "Arithmetic" => EvaluationStrategies.ArithmeticMean(scores),
            "Geometric Mean (Multiplicative Aggregation)" => EvaluationStrategies.GeometricMean(scores),
            "Harmonic Mean (Low-Value Sensitivity)" => EvaluationStrategies.HarmonicMean(scores),
            "Minimum Value (Worst-Case Approach)" => EvaluationStrategies.MinValue(scores),
            "Root Mean Square (RMS - High Value Emphasis)" => EvaluationStrategies.RootMeanSquare(scores),
            "Softmax Scaling (Exponential Weighting)" => EvaluationStrategies.SoftmaxScaling(scores, config.softmaxFactor),
            "ThresholdBased EvaluationScore (Minimum Criteria)" => EvaluationStrategies.ThresholdBasedFitness(scores, config.threshold),
            "Median (Middle Value Selection)" => EvaluationStrategies.Median(scores),
            "MaxMin (Maximise Minimise)" => EvaluationStrategies.MaxMin(scores),
            "Min Max Mean" => EvaluationStrategies.MaxMin(scores),
            _ => EvaluationStrategies.ArithmeticMean(scores),
        };
    }

    public static float FindScriptValue(GameObject environment, string scriptClassName, string varName)
    {
        if (string.IsNullOrEmpty(scriptClassName) || environment == null)
            return -1;

        var type = Type.GetType(scriptClassName);
        if (type == null) return -1;

        var script = environment.GetComponentsInChildren<MonoBehaviour>(true)
            .FirstOrDefault(mb => mb.GetType() == type);

        return script != null ? VariableState(script, varName) : -1;
    }

    private static Dictionary<string, System.Reflection.FieldInfo> fieldCache = new();

    public static float VariableState(MonoBehaviour script, string varName)
    {
        string key = script.GetType().FullName + "." + varName;

        if (!fieldCache.TryGetValue(key, out var field))
        {
            field = script.GetType().GetField(varName);
            if (field != null) fieldCache[key] = field;
        }

        return field?.GetValue(script) switch
        {
            float fValue => fValue,
            int iValue => Convert.ToSingle(iValue),
            _ => -1
        };
    }

    private float CalculateEvaluationScore(BalancerConfigObjectiveData itemData, float currentValue)
    {
        float lowerBound = itemData.lowerBound;
        float upperBound = itemData.upperBound;
        float minBound = itemData.minBound;
        float maxBound = itemData.maxBound;

        if (currentValue < minBound || currentValue > maxBound)
            return 0;

        if (currentValue >= lowerBound && currentValue <= upperBound)
            return 1;

        if (currentValue < lowerBound)
        {
            float denominator = lowerBound - minBound;
            return denominator == 0 ? 0 : (currentValue - minBound) / denominator;
        }

        if (currentValue > upperBound)
        {
            float denominator = maxBound - upperBound;
            return denominator == 0 ? 0 : 1 - ((currentValue - upperBound) / denominator);
        }

        return 0;
    }
}

public static class EvaluationStrategies
{
    public static float ArithmeticMean(List<ObjectiveScore> scores) => scores == null || scores.Count == 0 ? 0f : scores.Average(s => s.Value);

    public static float GeometricMean(List<ObjectiveScore> scores)
    {
        if (scores == null || scores.Count == 0)
            return 0f;

        if (scores.Any(score => score.Value <= 0f))
            return 0f;

        double logSum = scores.Sum(score => Math.Log(score.Value));
        return (float)Math.Exp(logSum / scores.Count);
    }

    public static float HarmonicMean(List<ObjectiveScore> scores)
    {
        if (scores == null || scores.Count == 0 ||
            scores.Any(score => score.Value <= 0f))
        {
            return 0f;
        }

        return scores.Count / scores.Sum(score => 1f / score.Value);
    }

    public static float MinValue(List<ObjectiveScore> scores) => scores == null || scores.Count == 0 ? 0f : scores.Min(s => s.Value);

    public static float RootMeanSquare(List<ObjectiveScore> scores)
    {
        if (scores == null || scores.Count == 0)
            return 0f;

        float sumSquares = scores.Sum(s => s.Value * s.Value);
        return (float)Math.Sqrt(sumSquares / scores.Count);
    }

    public static float SoftmaxScaling(List<ObjectiveScore> scores, float factor = 1.0f)
    {
        if (scores == null || scores.Count == 0)
            return 0f;

        double maxInput = scores.Max(s => s.Value * factor);
        var expScores = scores.Select(s => Math.Exp((s.Value * factor) - maxInput)).ToList();
        double sumExp = expScores.Sum();
        if (sumExp <= 0d || double.IsNaN(sumExp) || double.IsInfinity(sumExp))
            return 0f;

        return scores.Select((s, i) => (float)((expScores[i] / sumExp) * s.Value)).Sum();
    }

    public static float ThresholdBasedFitness(List<ObjectiveScore> scores, float threshold)
    {
        if (scores == null || scores.Count == 0)
            return 0f;

        // Threshold evaluationScore: every objective must meet the minimum critera
        // Averaging only passing objectives can hide failures
        if (scores.Any(score => score.Value < threshold))
            return 0f;

        return scores.Average(score => score.Value);
    }

    public static float Median(List<ObjectiveScore> scores)
    {
        var sorted = scores.Select(s => s.Value).OrderBy(s => s).ToList();
        int count = sorted.Count;
        return count == 0 ? 0 : (count % 2 == 1 ? sorted[count / 2] : (sorted[count / 2 - 1] + sorted[count / 2]) / 2);
    }

    public static float MaxMin(List<ObjectiveScore> scores)
    {
        if (scores == null || scores.Count == 0)
            return 0f;

        float sumMax = 0f;
        float sumMin = 0f;
        int maxCount = 0;
        int minCount = 0;

        foreach (ObjectiveScore score in scores)
        {
            if (score.IsMaximized)
            {
                sumMax += score.Value;
                maxCount++;
            }
            else
            {
                sumMin += score.Value;
                minCount++;
            }
        }

        // This grouped scale is defined only when the configuration includes
        // at least one maximise and one minimise objective
        if (maxCount == 0 || minCount == 0)
            return 0f;

        float averageMax = sumMax / maxCount;
        float averageMin = sumMin / minCount;

        return 0.5f * (averageMax + averageMin);
    }
}