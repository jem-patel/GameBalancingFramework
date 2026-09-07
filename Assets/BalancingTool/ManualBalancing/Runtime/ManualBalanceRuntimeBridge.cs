using GameBalancer.Framework;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class ManualBalanceRuntimeBridge : MonoBehaviour
{
    private GA_Balancer balancer;
    private ManualBalanceRunRequest request;
    private DateTime startedUtc;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        ManualBalanceRunRequest activeRequest = ManualBalanceSessionStore.LoadRequest();
        if (activeRequest == null || !activeRequest.Active)
            return;

        Scene activeScene = SceneManager.GetActiveScene();
        if (!string.Equals(activeRequest.SceneName, activeScene.name, StringComparison.Ordinal))
        {
            Debug.LogError($"[Manual Balance] Requested scene '{activeRequest.SceneName}', " +
                $"but '{activeScene.name}' is open.");
            return;
        }

        GA_Balancer target = FindBalancer(activeScene);
        if (target == null)
        {
            Debug.LogError("[Manual Balance] No GA_Balancer found in the active scene.");
            return;
        }

        ManualBalanceRuntimeBridge bridge =
            target.GetComponent<ManualBalanceRuntimeBridge>();

        if (bridge == null)
            bridge = target.gameObject.AddComponent<ManualBalanceRuntimeBridge>();

        bridge.Initialize(target, activeRequest);
    }

    private static GA_Balancer FindBalancer(Scene scene)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            GA_Balancer found = root.GetComponentInChildren<GA_Balancer>(true);
            if (found != null)
                return found;
        }

        return null;
    }

    private void Initialize(
        GA_Balancer targetBalancer,
        ManualBalanceRunRequest activeRequest)
    {
        balancer = targetBalancer;
        request = activeRequest;
    }

    private IEnumerator Start()
    {
        if (balancer == null || request == null || !request.Active)
            yield break;

        startedUtc = DateTime.UtcNow;
        yield return null;

        if (balancer.balancerManager == null)
            balancer.balancerManager = balancer.GetComponent<BalancerManager>();

        if (balancer.balancerConfiguration == null)
        {
            ModeManager manager = balancer.modeManager ?? balancer.GetComponent<ModeManager>();
            if (manager != null)
                balancer.balancerConfiguration = manager.balancerConfiguration;
        }

        if (balancer.balancerManager == null || balancer.balancerConfiguration == null)
        {
            Debug.LogError("[Manual Balance] BalancerManager or configuration is unavailable.");
            FinishWithFailure();
            yield break;
        }

        if (request.Objectives == null || request.Objectives.Count == 0)
        {
            Debug.LogError(
                "[Manual Balance] No objective definitions were captured for this run. " +
                "The simulation was not recorded because there is nothing to test.");
            FinishWithFailure();
            yield break;
        }

        Debug.Log(
            $"[Manual Balance] Testing {request.Objectives.Count} objective(s) " +
            $"across {balancer.environments.Count} environment(s).");

        ResetCompletionFlags();
        ResetAllEnvironments();
        ApplyParticipantValues();
        StartAllEnvironments();

        yield return new WaitUntil(AllEnvironmentsCompleted);
        yield return null;

        ManualBalanceRunResult result = EvaluateResult();

        ManualBalanceCsvRepository.Save(
            result,
            ManualBalanceSaveMode.CreateNew);

        ManualBalanceSessionStore.SaveResult(result);
        ManualBalanceSessionStore.DeactivateRequest();

        if (balancer != null)
            balancer.EndManualRun();

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#endif
    }

    private void FinishWithFailure()
    {
        if (balancer != null)
            balancer.EndManualRun();

        ManualBalanceSessionStore.DeactivateRequest();

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#endif
    }

    private void ApplyParticipantValues()
    {
        foreach (ManualBalanceParameterRecord parameter in request.Parameters)
        {
            float clamped = Mathf.Clamp(
                parameter.Value,
                parameter.MinBound,
                parameter.MaxBound);

            balancer.balancerManager.UpdateAllScriptsInScene(
                parameter.ScriptClass,
                clamped,
                parameter.VariableName);
        }
    }

    private void ResetCompletionFlags()
    {
        int count = balancer.environments?.Count ?? 0;

        EnsureFlagList(balancer.completed, count);
        EnsureFlagList(balancer.success, count);
        EnsureFlagList(balancer.finishedCalculations, count);

        for (int i = 0; i < count; i++)
        {
            balancer.completed[i] = false;
            balancer.success[i] = false;
            balancer.finishedCalculations[i] = false;
        }
    }

    private static void EnsureFlagList(List<bool> flags, int requiredCount)
    {
        if (flags == null)
            throw new InvalidOperationException("GA_Balancer completion lists must be initialised in Awake.");

        while (flags.Count < requiredCount)
            flags.Add(false);
    }

    private void ResetAllEnvironments()
    {
        foreach (GameObject environment in balancer.environments)
        {
            if (environment == null)
                continue;

            ResettableEnvironment controller =
                environment.GetComponent<ResettableEnvironment>();

            if (controller == null)
            {
                Debug.LogWarning($"[Manual Balance] '{environment.name}' has no ResettableEnvironment.");
                continue;
            }

            controller.ResetEnvironment();
        }
    }

    private void StartAllEnvironments()
    {
        foreach (GameObject environment in balancer.environments)
        {
            if (environment == null)
                continue;

            ResettableEnvironment controller = environment.GetComponent<ResettableEnvironment>();

            if (controller != null)
                controller.StartSimulation();
        }
    }

    private bool AllEnvironmentsCompleted()
    {
        int count = balancer.environments?.Count ?? 0;
        return count > 0 &&
               balancer.completed != null &&
               balancer.completed.Count >= count &&
               balancer.completed.Take(count).All(value => value);
    }

    private ManualBalanceRunResult EvaluateResult()
    {
        var result = new ManualBalanceRunResult
        {
            SessionId = request.SessionId,
            GameName = request.GameName,
            SceneName = request.SceneName,
            ParticipantId = request.ParticipantId,
            Attempt = request.Attempt,
            StartedUtc = startedUtc,
            CompletedUtc = DateTime.UtcNow,
            EnvironmentCount = balancer.environments.Count,
            Parameters = request.Parameters.Select(CloneParameter).ToList()
        };

        foreach (ManualBalanceObjectiveRecord definition in request.Objectives)
        {
            if (definition == null ||
                string.IsNullOrWhiteSpace(definition.ScriptClass) ||
                string.IsNullOrWhiteSpace(definition.VariableName))
            {
                continue;
            }

            var objectiveResult = new ManualBalanceObjectiveRecord
            {
                GroupName = definition.GroupName,
                ScriptClass = definition.ScriptClass,
                VariableName = definition.VariableName,
                LowerTarget = definition.LowerTarget,
                UpperTarget = definition.UpperTarget,
                MinBound = definition.MinBound,
                MaxBound = definition.MaxBound
            };

            for (int i = 0; i < balancer.environments.Count; i++)
            {
                GameObject environment = balancer.environments[i];
                if (environment == null)
                    continue;

                float measured = ObjectiveEvaluator.FindScriptValue(
                    environment,
                    definition.ScriptClass,
                    definition.VariableName);

                float score = CalculateScore(definition, measured);
                bool met =
                    score >= 1f - Mathf.Max(0f, request.EvaluationScoreTolerance);

                objectiveResult.Environments.Add(
                    new ManualBalanceEnvironmentObjectiveRecord
                    {
                        EnvironmentIndex = i,
                        EnvironmentName = environment.name,
                        MeasuredValue = measured,
                        Score = score,
                        Met = met
                    });

                Debug.Log(
                    $"[Manual Balance] {environment.name}: " +
                    $"{definition.VariableName}={measured:0.####}, " +
                    $"target={definition.LowerTarget:0.####}-{definition.UpperTarget:0.####}, " +
                    $"score={score:0.####}, met={met}");
            }

            if (objectiveResult.Environments.Count > 0)
            {
                objectiveResult.AverageMeasuredValue =
                    objectiveResult.Environments.Average(item => item.MeasuredValue);
                objectiveResult.MinimumMeasuredValue =
                    objectiveResult.Environments.Min(item => item.MeasuredValue);
                objectiveResult.MaximumMeasuredValue =
                    objectiveResult.Environments.Max(item => item.MeasuredValue);
                objectiveResult.AverageScore =
                    objectiveResult.Environments.Average(item => item.Score);
                objectiveResult.MetAcrossAllEnvironments =
                    objectiveResult.Environments.All(item => item.Met);
            }

            result.Objectives.Add(objectiveResult);
        }

        result.TotalObjectives = result.Objectives.Count;
        result.ObjectivesMet =
            result.Objectives.Count(item => item.MetAcrossAllEnvironments);
        result.OverallScore = result.TotalObjectives == 0
            ? 0f
            : result.Objectives.Average(item => item.AverageScore);

        float balanceThreshold =
            1f - Mathf.Max(0f, request.EvaluationScoreTolerance);

        result.AllObjectivesMet =
            result.TotalObjectives > 0 &&
            result.OverallScore >= balanceThreshold;

        return result;
    }

    private static ManualBalanceParameterRecord CloneParameter(
        ManualBalanceParameterRecord source)
    {
        return new ManualBalanceParameterRecord
        {
            GroupName = source.GroupName,
            ScriptClass = source.ScriptClass,
            VariableName = source.VariableName,
            Value = source.Value,
            MinBound = source.MinBound,
            MaxBound = source.MaxBound,
            SqlType = source.SqlType
        };
    }

    private static float CalculateScore(
        ManualBalanceObjectiveRecord objective,
        float currentValue)
    {
        if (currentValue < objective.MinBound || currentValue > objective.MaxBound)
            return 0f;

        if (currentValue >= objective.LowerTarget &&
            currentValue <= objective.UpperTarget)
            return 1f;

        if (currentValue < objective.LowerTarget)
        {
            float range = objective.LowerTarget - objective.MinBound;
            return range <= 0f
                ? 0f
                : Mathf.Clamp01((currentValue - objective.MinBound) / range);
        }

        float upperRange = objective.MaxBound - objective.UpperTarget;
        return upperRange <= 0f
            ? 0f
            : Mathf.Clamp01(
                1f - ((currentValue - objective.UpperTarget) / upperRange));
    }
}