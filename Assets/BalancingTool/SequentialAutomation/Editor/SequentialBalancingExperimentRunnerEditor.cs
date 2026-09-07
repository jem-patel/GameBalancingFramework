#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(SequentialBalancingExperimentRunner))]
public sealed class SequentialBalancingExperimentRunnerEditor : Editor
{
    private double nextRepaint;
    private bool showPermutations = true;
    private Vector2 permutationScroll;
    private Vector2 automaticSelectionScroll;

    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        DrawDefaultInspector();
        serializedObject.ApplyModifiedProperties();

        var runner = (SequentialBalancingExperimentRunner)target;

        EditorGUILayout.Space(12f);
        DrawPermutationSelection(runner);
        EditorGUILayout.Space(12f);
        DrawStatus(runner);
        EditorGUILayout.Space(8f);
        DrawControls(runner);

        if (Application.isPlaying && EditorApplication.timeSinceStartup >= nextRepaint)
        {
            nextRepaint = EditorApplication.timeSinceStartup + 0.25d;
            Repaint();
        }
    }

    private void DrawPermutationSelection(SequentialBalancingExperimentRunner runner)
    {
        EditorGUILayout.LabelField("Permutation Selection", EditorStyles.boldLabel);

        EditorGUILayout.HelpBox(
            "Refresh the complete permutation list, then choose Random, heuristic Balanced, " +
            "or the published 24-run OofA design. For exactly six objectives (720 permutations), " +
            "Published OofA 24 uses Voelkel Table 7 Design 6 and validates its PWO strength-2 " +
            "orthogonal-array property against the complete permutation space before selection.",
            MessageType.Info);

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Refresh List"))
            {
                Undo.RecordObject(runner, "Refresh Permutation List");
                runner.RefreshPermutationSelections();
                EditorUtility.SetDirty(runner);
            }

            if (GUILayout.Button("Select All"))
            {
                Undo.RecordObject(runner, "Select All Permutations");
                runner.SelectAllPermutations();
                EditorUtility.SetDirty(runner);
            }

            if (GUILayout.Button("Deselect All"))
            {
                Undo.RecordObject(runner, "Deselect All Permutations");
                runner.DeselectAllPermutations();
                EditorUtility.SetDirty(runner);
            }
        }

        EditorGUILayout.Space(4f);

        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            int totalPermutations = runner.PermutationSelections.Count;
            int maximumRandomCount = Mathf.Max(1, totalPermutations);

            EditorGUI.BeginChangeCheck();
            int requestedRandomCount = EditorGUILayout.IntField("Subset Count", runner.RandomPermutationCount);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(runner, "Change Subset Count");
                runner.RandomPermutationCount = totalPermutations > 0
                    ? Mathf.Clamp(requestedRandomCount, 1, maximumRandomCount)
                    : Mathf.Max(1, requestedRandomCount);
                EditorUtility.SetDirty(runner);
            }

            EditorGUI.BeginChangeCheck();
            int requestedSeed = EditorGUILayout.IntField("Selection Seed", runner.RandomPermutationSeed);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(runner, "Change Selection Seed");
                runner.RandomPermutationSeed = requestedSeed;
                EditorUtility.SetDirty(runner);
            }

            int effectiveCount = totalPermutations > 0
                ? Mathf.Min(runner.RandomPermutationCount, totalPermutations)
                : runner.RandomPermutationCount;

            using (new EditorGUI.DisabledScope(totalPermutations == 0))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button($"Random Select {effectiveCount}", GUILayout.Height(26f)))
                    {
                        Undo.RecordObject(runner, "Randomly Select Permutations");
                        runner.RandomlySelectPermutations();
                        EditorUtility.SetDirty(runner);
                    }

                    if (GUILayout.Button($"Balanced Select {effectiveCount}", GUILayout.Height(26f)))
                    {
                        Undo.RecordObject(runner, "Balanced Select Permutations");
                        runner.BalancedSelectPermutations();
                        EditorUtility.SetDirty(runner);
                    }
                }
            }

            using (new EditorGUI.DisabledScope(!runner.CanSelectPublishedOofa24))
            {
                if (GUILayout.Button("Select Published OofA 24 (6 objectives)", GUILayout.Height(30f)))
                {
                    Undo.RecordObject(runner, "Select Published OofA 24");
                    runner.SelectPublishedOofa24Design();
                    EditorUtility.SetDirty(runner);
                }
            }

            if (totalPermutations > 0 && !runner.CanSelectPublishedOofa24)
            {
                EditorGUILayout.LabelField("Published OofA 24 is available when the refreshed list contains exactly 720 permutations.", EditorStyles.wordWrappedLabel);
            }
        }

        EditorGUILayout.Space(4f);
        EditorGUILayout.LabelField($"Selected: {runner.SelectedPermutationCount} / {runner.PermutationSelections.Count}");

        showPermutations = EditorGUILayout.Foldout(showPermutations, "Available Permutations", true);

        if (showPermutations)
        {
            const float rowHeight = 20f;
            const float verticalPadding = 8f;
            const float maximumHeight = 420f;

            int visibleItemCount = 0;

            for (int i = 0; i < runner.PermutationSelections.Count; i++)
            {
                if (runner.PermutationSelections[i] != null)
                    visibleItemCount++;
            }

            float contentHeight =
                visibleItemCount > 0
                    ? visibleItemCount * rowHeight + verticalPadding
                    : EditorGUIUtility.singleLineHeight + verticalPadding;

            float scrollHeight = Mathf.Min(contentHeight, maximumHeight);

            permutationScroll = EditorGUILayout.BeginScrollView(permutationScroll, GUILayout.Height(scrollHeight));

            if (visibleItemCount == 0)
            {
                EditorGUILayout.LabelField("No permutations available.", EditorStyles.miniLabel);
            }
            else
            {
                for (int i = 0; i < runner.PermutationSelections.Count; i++)
                {
                    SequentialBalancingExperimentRunner.PermutationSelection selection =
                        runner.PermutationSelections[i];

                    if (selection == null)
                        continue;

                    bool selected = EditorGUILayout.ToggleLeft(selection.Code, selection.Selected, GUILayout.Height(rowHeight));

                    if (selected != selection.Selected)
                    {
                        Undo.RecordObject(runner, "Toggle Permutation");
                        runner.SetPermutationSelected(i, selected);
                        EditorUtility.SetDirty(runner);
                    }
                }
            }

            EditorGUILayout.EndScrollView();
        }

        DrawAutomaticSelectionList(runner);

        if (runner.UseSelectedPermutations && runner.SelectedPermutationCount == 0)
        {
            EditorGUILayout.HelpBox("No permutations are selected. The experiment will not start.", MessageType.Warning);
        }
    }

    private void DrawAutomaticSelectionList(SequentialBalancingExperimentRunner runner)
    {
        EditorGUILayout.Space(6f);

        bool balanced = runner.LastAutomaticSelectionMethod == "Balanced";
        bool publishedOofa = runner.LastAutomaticSelectionMethod == "Published OofA 24";

        IReadOnlyList<string> originalCodes = publishedOofa
            ? runner.LastPublishedOofaSelectedPermutationCodes
            : balanced
                ? runner.LastBalancedSelectedPermutationCodes
                : runner.LastRandomlySelectedPermutationCodes;

        var currentlySelectedCodes = new HashSet<string>(
            runner.PermutationSelections
                .Where(item => item != null && item.Selected)
                .Select(item => item.Code),
            StringComparer.Ordinal);

        List<string> codes = originalCodes
            .Where(code => currentlySelectedCodes.Contains(code))
            .ToList();

        string method = string.IsNullOrWhiteSpace(runner.LastAutomaticSelectionMethod) ? "Automatic" : runner.LastAutomaticSelectionMethod;

        EditorGUILayout.LabelField(publishedOofa ? $"Published OofA 24 Execution Order ({codes.Count})" : $"{method} Subset ({codes.Count})", EditorStyles.boldLabel);

        if (codes.Count == 0)
        {
            EditorGUILayout.LabelField(
                "No automatic subset has been selected yet.",
                EditorStyles.miniLabel);
            return;
        }

        if (balanced)
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField("Maximum deviation from ideal counts", EditorStyles.miniBoldLabel);
                EditorGUILayout.LabelField("Objective x position", runner.LastBalancedPositionMaxDeviation.ToString("0.##"));
                EditorGUILayout.LabelField("Pairwise before/after", runner.LastBalancedPairwiseMaxDeviation.ToString("0.##"));
                EditorGUILayout.LabelField("Immediate adjacency", runner.LastBalancedAdjacencyMaxDeviation.ToString("0.##"));
            }
        }

        if (publishedOofa)
        {
            EditorGUILayout.HelpBox(
                runner.LastPublishedOofaValidationMessage,
                runner.LastPublishedOofaValidationPassed
                    ? MessageType.Info
                    : MessageType.Error);

            EditorGUILayout.LabelField("Note: OofA-OA strength-2 balance is defined on pair-wise ordering (PWO) " +
                "factors. The published design is not required to place every objective " +
                "exactly four times in every sequence position.",
                EditorStyles.wordWrappedLabel);
        }

        const float rowHeight = 18f;
        const float maximumHeight = 180f;
        float contentHeight = codes.Count * rowHeight + 8f;
        float scrollHeight = Mathf.Min(contentHeight, maximumHeight);

        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            automaticSelectionScroll = EditorGUILayout.BeginScrollView(
                automaticSelectionScroll,
                GUILayout.Height(scrollHeight));

            for (int i = 0; i < codes.Count; i++)
            {
                string label = publishedOofa ? $"{i + 1:00}. {codes[i]}" : codes[i];

                EditorGUILayout.LabelField(label, GUILayout.Height(rowHeight));
            }

            EditorGUILayout.EndScrollView();
        }
    }

    private static void DrawStatus(SequentialBalancingExperimentRunner runner)
    {
        EditorGUILayout.LabelField("Live Automation Status", EditorStyles.boldLabel);

        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            EditorGUILayout.LabelField("Run ID", Empty(runner.ExperimentRunId));
            EditorGUILayout.LabelField("Stage", runner.CurrentStageName);
            EditorGUILayout.LabelField(
                "Permutation",
                runner.TotalPermutations == 0
                    ? "—"
                    : $"{Empty(runner.CurrentPermutationCode)} " +
                      $"({runner.CurrentPermutationNumber}/{runner.TotalPermutations})");

            string candidate = runner.CurrentCandidateNumber <= 0
                ? "—"
                : $"{runner.CurrentCandidateNumber}/{runner.TotalCandidatesPerPermutation}";
            EditorGUILayout.LabelField("Next successful candidate", candidate);

            string attempt = runner.CurrentAttemptNumber <= 0
                ? "—"
                : $"{runner.CurrentAttemptNumber}/{runner.MaximumAttempts}";
            EditorGUILayout.LabelField("Attempt", attempt);
            EditorGUILayout.LabelField(
                "Successful candidates",
                $"{runner.SuccessfulCandidateCount}/{runner.TotalCandidatesPerPermutation}");
            EditorGUILayout.LabelField(
                "Consecutive failures",
                $"{runner.ConsecutiveFailureCount}/{runner.MaximumConsecutiveFailures}");

            EditorGUILayout.LabelField("Database", Empty(runner.CurrentDatabase));
            EditorGUILayout.LabelField("Last update", $"{runner.SecondsSinceProgress:0}s ago");
            EditorGUILayout.LabelField("Status", Empty(runner.LastStatusMessage), EditorStyles.wordWrappedLabel);

            if (runner.IsRunning && !runner.IsPaused &&
                runner.SecondsSinceProgress > runner.StuckTimeoutSeconds * 0.75f)
            {
                EditorGUILayout.HelpBox("The current stage is approaching the watchdog timeout.", MessageType.Warning);
            }
        }
    }

    private static void DrawControls(SequentialBalancingExperimentRunner runner)
    {
        EditorGUILayout.LabelField("Controls", EditorStyles.boldLabel);

        bool checkpointAvailable = SafeHasCheckpoint(runner);
        bool noPermutationSelected =
            runner.UseSelectedPermutations && runner.SelectedPermutationCount == 0;

        if (!Application.isPlaying)
        {
            using (new EditorGUI.DisabledScope(noPermutationSelected))
            {
                if (GUILayout.Button("Run Sequential Automation", GUILayout.Height(34f)))
                {
                    runner.QueueStartWhenPlayModeBegins();
                    EnterPlayMode();
                }
            }

            using (new EditorGUI.DisabledScope(!checkpointAvailable))
            {
                if (GUILayout.Button("Resume Saved Experiment", GUILayout.Height(28f)))
                {
                    runner.QueueResumeWhenPlayModeBegins();
                    EnterPlayMode();
                }
            }

            if (checkpointAvailable)
            {
                EditorGUILayout.HelpBox("A checkpoint is available. Resume will enter Play Mode and restart the saved work unit.", MessageType.Info);
            }

            return;
        }

        if (!runner.IsRunning)
        {
            using (new EditorGUI.DisabledScope(noPermutationSelected))
            {
                if (GUILayout.Button("Run New Sequential Experiment", GUILayout.Height(32f)))
                    runner.StartExperiment();
            }

            using (new EditorGUI.DisabledScope(!checkpointAvailable))
            {
                if (GUILayout.Button("Resume From Checkpoint", GUILayout.Height(28f)))
                    runner.ResumeFromCheckpoint();
            }
        }
        else if (runner.IsPaused)
        {
            if (GUILayout.Button("Resume", GUILayout.Height(30f)))
                runner.ResumeExperiment();
            if (GUILayout.Button("Retry Current Stage"))
                runner.RetryCurrentStage();
            if (GUILayout.Button("Stop and Keep Checkpoint"))
                runner.StopAndSave();
        }
        else
        {
            if (GUILayout.Button("Pause", GUILayout.Height(28f)))
                runner.PauseExperiment();
            if (GUILayout.Button("Retry Current Stage"))
                runner.RetryCurrentStage();
            if (GUILayout.Button("Stop and Keep Checkpoint"))
                runner.StopAndSave();
        }

        using (new EditorGUI.DisabledScope(runner.IsRunning || !checkpointAvailable))
        {
            if (GUILayout.Button("Clear Saved Checkpoint"))
                runner.ClearCheckpoint();
        }
    }

    private static bool SafeHasCheckpoint(SequentialBalancingExperimentRunner runner)
    {
        try
        {
            return runner != null && runner.HasCheckpoint;
        }
        catch
        {
            return false;
        }
    }

    private static void EnterPlayMode()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        EditorApplication.delayCall += () =>
        {
            if (!EditorApplication.isPlayingOrWillChangePlaymode)
                EditorApplication.isPlaying = true;
        };
    }

    private static string Empty(string value) =>
        string.IsNullOrWhiteSpace(value) ? "—" : value;
}
#endif