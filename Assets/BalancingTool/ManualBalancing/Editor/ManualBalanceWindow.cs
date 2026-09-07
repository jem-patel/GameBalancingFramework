using GameBalancer.Framework;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class ManualBalanceWindow : EditorWindow
{
    private sealed class ParameterEntry
    {
        public string GroupName;
        public string ScriptClass;
        public string VariableName;
        public string SqlType;
        public float Min;
        public float Max;
        public float Value;
    }

    private static readonly Dictionary<string, Dictionary<string, float>>
        ExperimentInitialValues = new(StringComparer.OrdinalIgnoreCase)
        {
            ["DungeonEscape"] = new Dictionary<string, float>(StringComparer.Ordinal)
            {
                ["m_ActiveDragons"] = 1f,
                ["m_ActiveAgents"] = 3f,
                ["m_AgentRunSpeed"] = 5f,
                ["m_AgentRotationSpeed"] = 15f,
                ["m_DragonRunSpeed"] = 3f,
                ["m_DragonRotationSpeed"] = 10f
            },

            ["Pyramids"] = new Dictionary<string, float>(StringComparer.Ordinal)
            {
                ["m_AgentRunSpeed"] = 2f,
                ["m_AgentRotationSpeed"] = 200f,
                ["m_StonePyramidQuantity1"] = 1f,
                ["m_StonePyramidQuantity2"] = 1f,
                ["m_StonePyramidQuantity3"] = 1f,
                ["m_StonePyramidQuantity4"] = 1f,
                ["m_StonePyramidQuantity5"] = 1f,
                ["m_StonePyramidQuantity6"] = 1f
            },

            ["Soccer"] = new Dictionary<string, float>(StringComparer.Ordinal)
            {
                ["m_StrikerLateralSpeed"] = 0.3f,
                ["m_StrikerForwardSpeed"] = 1.3f,
                ["m_GoalieLateralSpeed"] = 1f,
                ["m_GoalieForwardSpeed"] = 1f,
                ["m_KickPowerForce"] = 1f
            },

            ["Match3"] = new Dictionary<string, float>(StringComparer.Ordinal)
            {
                ["m_BoardRows"] = 9f,
                ["m_BoardColumns"] = 8f,
                ["m_BasicCellPoints"] = 1f,
                ["m_SpecialCell1Points"] = 2f,
                ["m_SpecialCell2Points"] = 3f
            },

            ["Dodgeball"] = new Dictionary<string, float>(StringComparer.Ordinal)
            {
                ["m_BallSpawnRadius"] = 3f,
                ["m_NumberOfBallsToSpawn"] = 7f,
                ["m_PlayerMaxHitPoints"] = 5f,
                ["m_MaxBallsToPickup"] = 4f,
                ["m_AgentRunSpeed"] = 5f,
                ["m_ShootingRate"] = 0.02f,
                ["m_ThrowForce"] = 2f
            }
        };

    private GA_Balancer balancer;
    private ModeManager modeManager;
    private BalancerManager balancerManager;
    private BalancerConfiguration configuration;
    private TextAsset configurationJson;

    private readonly List<ParameterEntry> parameters = new();
    private List<ManualBalanceSavedAttempt> history = new();

    private Vector2 scroll;
    private Vector2 historyScroll;
    private string participantId = "P001";
    private string selectedSessionId;
    private string statusMessage;
    private MessageType statusType = MessageType.Info;
    private ManualBalanceRunResult latestResult;

    [MenuItem("Game Balancer/Manual Balance")]
    public static void Open() =>
        GetWindow<ManualBalanceWindow>("Manual Balance");

    private void OnEnable()
    {
        EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        EditorApplication.hierarchyChanged += RefreshScene;
        RefreshScene();
        LoadLatestResult();
    }

    private void OnDisable()
    {
        EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
        EditorApplication.hierarchyChanged -= RefreshScene;
        DestroyTemporaryConfiguration();
    }

    private void OnFocus()
    {
        RefreshScene();
        LoadLatestResult();
    }

    private void OnGUI()
    {
        DrawHeader();

        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorGUILayout.HelpBox("The one-shot manual simulation is running. Results will appear when Play Mode exits.", MessageType.Info);
            return;
        }

        if (!DrawResolvedObjects())
            return;

        scroll = EditorGUILayout.BeginScrollView(scroll);
        DrawParticipant();
        DrawParameters();
        DrawObjectives();
        DrawActions();
        DrawLatestResult();
        DrawHistory();
        EditorGUILayout.EndScrollView();
    }

    private void DrawHeader()
    {
        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField("Manual Balancing", EditorStyles.boldLabel);

        if (GUILayout.Button("Refresh", GUILayout.Width(80f)))
            RefreshScene();

        if (GUILayout.Button(
                new GUIContent(
                    "Reload Defaults",
                    "Restore the supplied participant-Experiment initial values for the current game."),
                GUILayout.Width(105f)))
        {
            ReloadParameterDefaults();
        }

        if (GUILayout.Button("Reload From Scene", GUILayout.Width(120f)))
        {
            ReloadValuesFromScene();
        }

        EditorGUILayout.EndHorizontal();

        if (!string.IsNullOrWhiteSpace(statusMessage))
            EditorGUILayout.HelpBox(statusMessage, statusType);
    }

    private void ReloadValuesFromScene()
    {
        foreach (ParameterEntry entry in parameters)
        {
            entry.Value = Mathf.Clamp(
                ReadSceneValue(
                    entry.ScriptClass,
                    entry.VariableName,
                    entry.Value),
                entry.Min,
                entry.Max);
        }

        SetStatus("Values reloaded from the active scene.", MessageType.Info);
    }
    private void ReloadParameterDefaults()
    {
        parameters.Clear();
        RebuildParametersFromConfiguration();

        string sceneName = SceneManager.GetActiveScene().name;
        string gameKey = ResolveExperimentGameKey(sceneName);

        if (string.IsNullOrEmpty(gameKey) ||
            !ExperimentInitialValues.TryGetValue(
                gameKey,
                out Dictionary<string, float> defaults))
        {
            SetStatus(
                $"No Experiment initial-value preset matched scene '{sceneName}'. " +
                "Values were reloaded from the game configuration instead.",
                MessageType.Warning);
            return;
        }

        int applied = 0;
        var missingPresetVariables = new List<string>();

        foreach (KeyValuePair<string, float> preset in defaults)
        {
            ParameterEntry entry = parameters.FirstOrDefault(
                parameter => ExperimentPresetVariableMatches(
                    gameKey,
                    preset.Key,
                    parameter.VariableName));

            if (entry == null)
            {
                missingPresetVariables.Add(preset.Key);
                continue;
            }

            entry.Value = Mathf.Clamp(
                preset.Value,
                entry.Min,
                entry.Max);

            applied++;
        }

        List<string> parametersWithoutPreset = parameters
            .Where(parameter => !defaults.Keys.Any(
                presetVariable => ExperimentPresetVariableMatches(
                    gameKey,
                    presetVariable,
                    parameter.VariableName)))
            .Select(parameter => parameter.VariableName)
            .Distinct()
            .ToList();

        bool complete =
            missingPresetVariables.Count == 0 &&
            parametersWithoutPreset.Count == 0 &&
            applied == defaults.Count;

        if (complete)
        {
            SetStatus(
                $"Experiment initial values restored for {gameKey} ({applied}/{defaults.Count}). " +
                "Click Simulate Once to apply them and run the baseline, or Apply Values to Scene to apply without running.",
                MessageType.Info);
            return;
        }

        var details = new List<string>();

        if (missingPresetVariables.Count > 0)
        {
            details.Add(
                "preset variables not present in the current configuration: " +
                string.Join(", ", missingPresetVariables));
        }

        if (parametersWithoutPreset.Count > 0)
        {
            details.Add(
                "configured parameters with no Experiment preset: " +
                string.Join(", ", parametersWithoutPreset));
        }

        SetStatus(
            $"Experiment initial values partially restored for {gameKey} ({applied}/{defaults.Count}). " +
            string.Join(" | ", details),
            MessageType.Warning);
    }


    private static bool ExperimentPresetVariableMatches(
        string gameKey,
        string presetVariable,
        string configuredVariable)
    {
        if (string.IsNullOrWhiteSpace(presetVariable) ||
            string.IsNullOrWhiteSpace(configuredVariable))
        {
            return false;
        }

        // Most historical GBF configs differ only by the optional Unity-style
        // "m_" prefix (for example m_StonePyramidQuantity1 vs
        // stonePyramidQuantity1). Treat those names as the same Experiment value.
        string presetNormalised = NormaliseExperimentVariableName(presetVariable);
        string configuredNormalised = NormaliseExperimentVariableName(configuredVariable);

        if (string.Equals(
                presetNormalised,
                configuredNormalised,
                StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        // Pyramids uses m_TurnSpeed in the current scene/configuration, while
        // the supplied Experiment sheet names the same parameter Agent Rotation Speed.
        if (string.Equals(gameKey, "Pyramids", StringComparison.OrdinalIgnoreCase) &&
            string.Equals(presetNormalised, "AgentRotationSpeed", StringComparison.OrdinalIgnoreCase) &&
            string.Equals(configuredNormalised, "TurnSpeed", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return false;
    }

    private static string NormaliseExperimentVariableName(string variableName)
    {
        string trimmed = variableName.Trim();

        if (trimmed.StartsWith("m_", StringComparison.OrdinalIgnoreCase))
            trimmed = trimmed.Substring(2);

        return trimmed;
    }

    private static string ResolveExperimentGameKey(string sceneName)
    {
        if (string.IsNullOrWhiteSpace(sceneName))
            return null;

        string normalised = sceneName
            .Replace(" ", string.Empty)
            .Replace("_", string.Empty)
            .Replace("-", string.Empty)
            .ToLowerInvariant();

        if (normalised.Contains("dungeon"))
            return "DungeonEscape";

        if (normalised.Contains("pyramid"))
            return "Pyramids";

        if (normalised.Contains("soccer"))
            return "Soccer";

        if (normalised.Contains("match3") ||
            normalised.Contains("matchthree"))
        {
            return "Match3";
        }

        if (normalised.Contains("dodgeball") ||
            normalised.Contains("capturetheflag"))
        {
            return "Dodgeball";
        }

        return null;
    }
    private void RebuildParametersFromConfiguration()
    {
        parameters.Clear();

        if (configuration?.balancerConfigItemGroupData == null)
            return;

        foreach (var group in configuration.balancerConfigItemGroupData)
        {
            if (group?.balancerConfigItemData == null)
                continue;

            foreach (var item in group.balancerConfigItemData)
            {
                if (item == null || !item.enabled)
                    continue;

                float min = Mathf.Min(item.MinBound, item.MaxBound);

                float max = Mathf.Max(item.MinBound, item.MaxBound);

                parameters.Add(new ParameterEntry
                {
                    GroupName = group.scriptClassName,
                    ScriptClass = group.scriptClassName,
                    VariableName = item.watchVariable,
                    SqlType = item.SQLType,
                    Min = min,
                    Max = max,
                    Value = Mathf.Clamp(
                        item.CurrentValue,
                        min,
                        max)
                });
            }
        }
    }

    private bool DrawResolvedObjects()
    {
        if (balancer == null)
        {
            EditorGUILayout.HelpBox("No GA_Balancer was found in the active scene.", MessageType.Warning);
            return false;
        }

        EditorGUILayout.ObjectField("GA Balancer", balancer, typeof(GA_Balancer), true);

        if (modeManager == null)
        {
            EditorGUILayout.HelpBox("No ModeManager was found.", MessageType.Warning);
            return false;
        }

        EditorGUILayout.ObjectField("Mode Manager", modeManager, typeof(ModeManager), true);

        if (balancerManager == null)
        {
            EditorGUILayout.HelpBox("No BalancerManager was found.", MessageType.Warning);
            return false;
        }

        EditorGUILayout.ObjectField("Balancer Manager", balancerManager, typeof(BalancerManager), true);
        EditorGUILayout.ObjectField("Configuration JSON", configurationJson, typeof(TextAsset), false);

        if (configuration == null)
        {
            EditorGUILayout.HelpBox("The ModeManager JSON configuration could not be loaded.", MessageType.Warning);
            return false;
        }

        return true;
    }

    private void DrawParticipant()
    {
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Research Session", EditorStyles.boldLabel);
        participantId = EditorGUILayout.TextField("Participant ID", participantId);
    }

    private void DrawParameters()
    {
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Values to Balance", EditorStyles.boldLabel);

        foreach (ParameterEntry entry in parameters)
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField(ObjectNames.NicifyVariableName(entry.VariableName), EditorStyles.boldLabel);
            EditorGUILayout.LabelField($"Allowed: {entry.Min:0.####} – {entry.Max:0.####}", EditorStyles.miniLabel);

            if (IsInteger(entry.SqlType))
            {
                entry.Value = Mathf.Clamp(
                    EditorGUILayout.IntField("Value", Mathf.RoundToInt(entry.Value)),
                    Mathf.CeilToInt(entry.Min),
                    Mathf.FloorToInt(entry.Max));
            }
            else
            {
                entry.Value = Mathf.Clamp(EditorGUILayout.FloatField("Value", entry.Value), entry.Min, entry.Max);
            }

            if (entry.Max > entry.Min)
            {
                entry.Value = EditorGUILayout.Slider(entry.Value, entry.Min, entry.Max);
                if (IsInteger(entry.SqlType))
                    entry.Value = Mathf.Round(entry.Value);
            }

            EditorGUILayout.EndVertical();
        }
    }

    private void DrawObjectives()
    {
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("User-Defined Objectives", EditorStyles.boldLabel);

        if (configuration?.balancerConfigObjectiveItemGroupData == null)
        {
            EditorGUILayout.HelpBox("No objectives were found in the current configuration.", MessageType.Info);
            return;
        }

        // Header
        EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);

        GUILayout.Label("Objective", GUILayout.MinWidth(180f));
        GUILayout.Label("Target", GUILayout.Width(100f));
        GUILayout.Label("Valid Range", GUILayout.Width(110f));

        EditorGUILayout.EndHorizontal();

        int objectiveCount = 0;

        foreach (var group in
                 configuration.balancerConfigObjectiveItemGroupData)
        {
            if (group?.balancerConfigObjectiveItemData == null)
                continue;

            foreach (var objective in
                     group.balancerConfigObjectiveItemData)
            {
                if (objective == null || !objective.enabled)
                    continue;

                objectiveCount++;

                EditorGUILayout.BeginHorizontal();

                GUILayout.Label(ObjectNames.NicifyVariableName(objective.objectiveVariableName), GUILayout.MinWidth(180f));
                GUILayout.Label($"{objective.lowerBound:0.####} – {objective.upperBound:0.####}", GUILayout.Width(100f));
                GUILayout.Label($"{objective.minBound:0.####} – {objective.maxBound:0.####}", GUILayout.Width(110f));

                EditorGUILayout.EndHorizontal();
            }
        }

        if (objectiveCount == 0)
        {
            EditorGUILayout.HelpBox("No objectives were found in the current configuration.", MessageType.Info);
        }
    }

    private void DrawActions()
    {
        EditorGUILayout.Space();
        EditorGUILayout.BeginHorizontal();

        GUI.enabled = parameters.Count > 0;

        if (GUILayout.Button("Apply Values to Scene", GUILayout.Height(32f)))
            ApplyValuesToScene();

        if (GUILayout.Button("Simulate Once", GUILayout.Height(32f)))
            BeginSimulation();

        GUI.enabled = true;
        EditorGUILayout.EndHorizontal();

        if (GUILayout.Button("Restart Manual Process", GUILayout.Height(28f)))
            RestartManualProcess();

        EditorGUILayout.HelpBox(
            "Simulate Once automatically applies the current Values to Balance to the scene, then runs them " +
            "one time across every configured concurrent environment. The separate Apply Values to Scene button " +
            "is still available when you want to apply values without starting a simulation. " +
            "It does not start GA generations, SQL test configurations, or repeated testing.\n\n" +
            "Restart Manual Process clears the current request/result while keeping the Participant ID, " +
            "current parameter values, Previous Attempts, and saved CSV history.",
            MessageType.Info);
    }

    private void DrawLatestResult()
    {
        if (latestResult == null)
            return;

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Latest Simulation", EditorStyles.boldLabel);

        EditorGUILayout.BeginVertical(EditorStyles.helpBox);

        EditorGUILayout.LabelField("Balanced", IsBalancedByTolerance(latestResult.OverallScore) ? "Yes" : "No");
        EditorGUILayout.LabelField("Objectives Met", $"{latestResult.ObjectivesMet}/{latestResult.TotalObjectives}");
        EditorGUILayout.LabelField("Overall Score", latestResult.OverallScore.ToString("0.0000"));

        EditorGUILayout.EndVertical();
    }

    private void DrawHistory()
    {
        EditorGUILayout.Space();

        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField("Previous Attempts", EditorStyles.boldLabel);

        if (GUILayout.Button("Refresh History", GUILayout.Width(110f)))
        {
            RefreshHistory();
        }

        EditorGUILayout.EndHorizontal();

        if (history == null || history.Count == 0)
        {
            EditorGUILayout.HelpBox("No manual attempts are stored for this game.", MessageType.Info);
            return;
        }

        List<HistoryParameterColumn> parameterColumns = BuildHistoryParameterColumns();

        float tableWidth =
            45f +   // attempt
            90f +   // participant
            (parameterColumns.Count * 105f) +
            85f +   // objectives
            80f +   // score
            70f +   // balanced
            145f +  // completed
            85f;    // reapply

        historyScroll = EditorGUILayout.BeginScrollView(
            historyScroll,
            true,
            false,
            GUILayout.Height(Mathf.Min(280f, 25f + history.Count * 22f)));

        EditorGUILayout.BeginVertical(GUILayout.Width(tableWidth));

        DrawHistoryHeader(parameterColumns);

        foreach (ManualBalanceSavedAttempt attempt in history)
            DrawHistoryRow(attempt, parameterColumns);

        EditorGUILayout.EndVertical();
        EditorGUILayout.EndScrollView();

        EditorGUILayout.HelpBox(
            "Each row shows the exact values used for that attempt. Click Reapply to load those saved values back into Values to Balance and apply them to the scene. Reapplying does not create a new attempt until Simulate Once is clicked. History merges this scene's current Assets/ManualTesting CSVs with compatible legacy manual-balance CSVs.",
            MessageType.Info);
    }

    private sealed class HistoryParameterColumn
    {
        public string Key;
        public string DisplayName;
    }

    private List<HistoryParameterColumn> BuildHistoryParameterColumns()
    {
        var columns = new List<HistoryParameterColumn>();
        var addedKeys = new HashSet<string>(
            StringComparer.Ordinal);

        foreach (ManualBalanceSavedAttempt attempt in history)
        {
            if (attempt?.Parameters == null)
                continue;

            foreach (ManualBalanceParameterRecord parameter
                     in attempt.Parameters)
            {
                if (parameter == null)
                    continue;

                string key = CreateParameterKey(parameter.ScriptClass, parameter.VariableName);

                if (!addedKeys.Add(key))
                    continue;

                columns.Add(new HistoryParameterColumn
                {
                    Key = key,
                    DisplayName = ObjectNames.NicifyVariableName(parameter.VariableName)
                });
            }
        }

        return columns;
    }

    private static void DrawHistoryHeader(IReadOnlyList<HistoryParameterColumn> columns)
    {
        EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);

        GUILayout.Label("Attempt", GUILayout.Width(45f));
        GUILayout.Label("Participant", GUILayout.Width(90f));

        foreach (HistoryParameterColumn column in columns)
        {
            GUILayout.Label(
                new GUIContent(
                    column.DisplayName,
                    column.DisplayName),
                GUILayout.Width(105f));
        }

        GUILayout.Label("Objectives", GUILayout.Width(85f));
        GUILayout.Label("Score", GUILayout.Width(80f));
        GUILayout.Label("Balanced", GUILayout.Width(70f));
        GUILayout.Label("Completed", GUILayout.Width(145f));
        GUILayout.Label("Action", GUILayout.Width(85f));

        EditorGUILayout.EndHorizontal();
    }

    private void DrawHistoryRow(
        ManualBalanceSavedAttempt attempt,
        IReadOnlyList<HistoryParameterColumn> columns)
    {
        EditorGUILayout.BeginHorizontal();

        GUILayout.Label(attempt.Attempt.ToString(), GUILayout.Width(45f));
        GUILayout.Label(attempt.ParticipantId, GUILayout.Width(90f));

        Dictionary<string, ManualBalanceParameterRecord> valuesByKey = BuildAttemptValueLookup(attempt);

        foreach (HistoryParameterColumn column in columns)
        {
            string displayedValue = "-";
            string tooltip = column.DisplayName;

            if (valuesByKey.TryGetValue(column.Key, out ManualBalanceParameterRecord parameter))
            {
                displayedValue = parameter.Value.ToString("0.####");

                tooltip = $"{column.DisplayName}: {displayedValue}\n" +
                    $"Allowed: {parameter.MinBound:0.####} – " +
                    $"{parameter.MaxBound:0.####}";
            }

            GUILayout.Label(
                new GUIContent(displayedValue, tooltip),
                GUILayout.Width(105f));
        }

        GUILayout.Label($"{attempt.ObjectivesMet}/{attempt.TotalObjectives}", GUILayout.Width(85f));
        GUILayout.Label(attempt.OverallScore.ToString("0.0000"), GUILayout.Width(80f));
        GUILayout.Label(IsBalancedByTolerance(attempt.OverallScore) ? "Yes" : "No", GUILayout.Width(70f));
        GUILayout.Label(attempt.CompletedUtc == DateTime.MinValue
                ? "-"
                : attempt.CompletedUtc
                    .ToLocalTime()
                    .ToString("g"),
            GUILayout.Width(145f));

        if (GUILayout.Button(
                new GUIContent(
                    "Reapply",
                    "Load this attempt's saved parameter values and apply them to the current scene."),
                GUILayout.Width(85f),
                GUILayout.Height(18f)))
        {
            ReapplyAttemptValues(attempt);
        }

        EditorGUILayout.EndHorizontal();
    }

    private void ReapplyAttemptValues(ManualBalanceSavedAttempt attempt)
    {
        if (attempt?.Parameters == null || attempt.Parameters.Count == 0)
        {
            SetStatus(
                "That previous attempt does not contain any saved parameter values.",
                MessageType.Warning);
            return;
        }

        Dictionary<string, ManualBalanceParameterRecord> savedValues =
            BuildAttemptValueLookup(attempt);

        int loaded = 0;
        int missing = 0;

        foreach (ParameterEntry entry in parameters)
        {
            string key = CreateParameterKey(
                entry.ScriptClass,
                entry.VariableName);

            if (!savedValues.TryGetValue(
                    key,
                    out ManualBalanceParameterRecord savedParameter))
            {
                missing++;
                continue;
            }

            entry.Value = Mathf.Clamp(
                savedParameter.Value,
                entry.Min,
                entry.Max);
            loaded++;
        }

        if (loaded == 0)
        {
            SetStatus(
                $"Attempt {attempt.Attempt} does not contain parameters that match the current scene configuration.",
                MessageType.Warning);
            return;
        }

        string sourceDescription =
            $"Reapplied {loaded} saved value{(loaded == 1 ? "" : "s")} " +
            $"from attempt {attempt.Attempt} ({attempt.ParticipantId}).";

        if (missing > 0)
        {
            sourceDescription +=
                $" {missing} current parameter{(missing == 1 ? "" : "s")} " +
                "had no saved value in that attempt.";
        }

        ApplyValuesToScene(sourceDescription);
        Repaint();
    }

    private static Dictionary<
        string,
        ManualBalanceParameterRecord>
        BuildAttemptValueLookup(ManualBalanceSavedAttempt attempt)
    {
        var lookup = new Dictionary<string, ManualBalanceParameterRecord>(StringComparer.Ordinal);

        if (attempt?.Parameters == null)
            return lookup;

        foreach (ManualBalanceParameterRecord parameter
                 in attempt.Parameters)
        {
            if (parameter == null)
                continue;

            string key =
                $"{parameter.ScriptClass}::{parameter.VariableName}";

            lookup[key] = parameter;
        }

        return lookup;
    }

    private bool ApplyValuesToScene(string sourceDescription = null, bool forSimulation = false)
    {
        if (!ValidateReady())
            return false;

        int writes = 0;
        var failures = new List<string>();

        Undo.RecordObject(
            configuration,
            "Manual balance configuration values");

        foreach (ParameterEntry entry in parameters)
        {
            Type targetType = ResolveType(entry.ScriptClass);
            FieldInfo field = targetType?.GetField(
                entry.VariableName,
                BindingFlags.Instance |
                BindingFlags.Public |
                BindingFlags.NonPublic);

            if (targetType == null || field == null)
            {
                failures.Add(
                    $"{entry.ScriptClass}.{entry.VariableName}");
                continue;
            }

            int entryWrites = 0;

            float clamped = Mathf.Clamp(entry.Value, entry.Min, entry.Max);

            entry.Value = clamped;

            // Keep the loaded BalancerConfiguration in sync
            // with the values being applied to the scene.
            UpdateConfigurationValue(entry.ScriptClass, entry.VariableName, clamped);

            foreach (GameObject environment in balancer.environments)
            {
                if (environment == null)
                    continue;

                foreach (MonoBehaviour component in
                         environment.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (component == null ||
                        !targetType.IsAssignableFrom(component.GetType()))
                    {
                        continue;
                    }

                    Undo.RecordObject(
                        component,
                        $"Manual balance: {entry.VariableName}");

                    object value;

                    if (field.FieldType == typeof(int))
                    {
                        value = Mathf.RoundToInt(clamped);
                    }
                    else if (field.FieldType == typeof(float))
                    {
                        value = clamped;
                    }
                    else
                    {
                        try
                        {
                            value = Convert.ChangeType(
                                clamped,
                                field.FieldType);
                        }
                        catch
                        {
                            failures.Add(
                                $"{entry.ScriptClass}.{entry.VariableName} " +
                                $"(unsupported type {field.FieldType.Name})");

                            continue;
                        }
                    }

                    field.SetValue(component, value);
                    EditorUtility.SetDirty(component);

                    entryWrites++;
                    writes++;
                }
            }

            if (entryWrites == 0)
            {
                failures.Add(
                    $"{entry.ScriptClass}.{entry.VariableName}");
            }
        }

        EditorUtility.SetDirty(configuration);

        if (writes > 0)
        {
            EditorSceneManager.MarkSceneDirty(
                SceneManager.GetActiveScene());
        }

        string applyResult =
            failures.Count == 0
                ? $"Applied values to {writes} scene components."
                : $"Applied values to {writes} components. " +
                  $"Unresolved: {string.Join(", ", failures.Distinct())}";

        bool success = failures.Count == 0 && writes > 0;

        if (forSimulation && !success)
        {
            applyResult += " Simulation was not started.";
        }

        SetStatus(
            string.IsNullOrWhiteSpace(sourceDescription)
                ? applyResult
                : $"{sourceDescription} {applyResult}",
            success ? MessageType.Info : MessageType.Warning);

        return success;
    }

    private void UpdateConfigurationValue(
    string scriptClass,
    string variableName,
    float newValue)
    {
        if (configuration?.balancerConfigItemGroupData == null)
            return;

        foreach (var group in
                 configuration.balancerConfigItemGroupData)
        {
            if (group?.balancerConfigItemData == null)
                continue;

            if (!string.Equals(group.scriptClassName, scriptClass, StringComparison.Ordinal))
            {
                continue;
            }

            foreach (var item in group.balancerConfigItemData)
            {
                if (item == null)
                    continue;

                if (!string.Equals(
                        item.watchVariable,
                        variableName,
                        StringComparison.Ordinal))
                {
                    continue;
                }

                item.CurrentValue = newValue;
                return;
            }
        }
    }
    private void RestartManualProcess()
    {
        bool confirmed = EditorUtility.DisplayDialog(
            "Restart Manual Process",
            "Restart the current manual run state?\n\n" +
            "Keeps Participant ID, parameter values, Previous Attempts, and CSV history.",
            "Restart",
            "Cancel");

        if (!confirmed)
            return;

        // Preserve the researcher's current inputs.
        string preservedParticipantId = participantId;

        var preservedValues = parameters.ToDictionary(
            entry => CreateParameterKey(entry.ScriptClass, entry.VariableName),
            entry => entry.Value);

        ManualBalanceSessionStore.ClearRequest();
        ManualBalanceSessionStore.ClearResult();

        latestResult = null;
        selectedSessionId = null;

        // Refresh references/history without losing what is currently entered.
        RefreshScene();

        participantId = preservedParticipantId;

        foreach (ParameterEntry entry in parameters)
        {
            string key = CreateParameterKey(
                entry.ScriptClass,
                entry.VariableName);

            if (preservedValues.TryGetValue(key, out float value))
                entry.Value = Mathf.Clamp(value, entry.Min, entry.Max);
        }

        SetStatus(
            "Manual run state restarted. Participant ID, parameter values, Previous Attempts, and CSV history were kept.",
            MessageType.Info);
    }

    private void BeginSimulation()
    {
        if (!ValidateReady())
            return;

        if (string.IsNullOrWhiteSpace(participantId))
        {
            SetStatus("Enter a participant ID.", MessageType.Warning);
            return;
        }

        string sceneName = SceneManager.GetActiveScene().name;

        // Continue attempt numbering from persisted history, not the
        // transient request file.
        RefreshHistory();

        int nextAttempt = history
            .Where(item =>
                item != null &&
                string.Equals(
                    item.ParticipantId,
                    participantId.Trim(),
                    StringComparison.Ordinal))
            .Select(item => item.Attempt)
            .DefaultIfEmpty(0)
            .Max() + 1;

        List<ManualBalanceObjectiveRecord> objectiveDefinitions =
            BuildObjectiveDefinitions();

        if (objectiveDefinitions.Count == 0)
        {
            TextAsset sourceJson = ResolveConfigurationJson();
            string sourceName = sourceJson == null ? "(no JSON assigned)" : sourceJson.name;

            SetStatus(
                $"No objectives were loaded from {sourceName}. Manual simulation was not started.",
                MessageType.Error);
            return;
        }

        List<string> missingFields = FindRenamedOrMissingFields(objectiveDefinitions);
        if (missingFields.Count > 0)
        {
            SetStatus(
                "The balancing JSON still references renamed or missing code fields: " +
                string.Join(", ", missingFields) +
                ". Update/regenerate the JSON so its variable names match the current C# fields.",
                MessageType.Error);
            return;
        }

        // Simulate Once is deliberately self-contained: always push the
        // current Values to Balance into the scene immediately before
        // creating the run request and entering Play Mode.
        if (!ApplyValuesToScene(
                "Simulate Once auto-apply:",
                forSimulation: true))
        {
            return;
        }

        var request = new ManualBalanceRunRequest
        {
            Active = true,
            SessionId = Guid.NewGuid().ToString("N"),
            GameName = sceneName,
            SceneName = sceneName,
            ParticipantId = participantId.Trim(),
            Attempt = nextAttempt,
            CreatedUtc = DateTime.UtcNow,
            OriginalBalancingMode = (int)modeManager.balancingMode,
            OriginalBalancerEnabled = balancer.enabled,
            EvaluationScoreTolerance = configuration.EvaluationScoreTolerance,
            Parameters = parameters.Select(entry => new ManualBalanceParameterRecord
            {
                GroupName = entry.GroupName,
                ScriptClass = entry.ScriptClass,
                VariableName = entry.VariableName,
                Value = Mathf.Clamp(entry.Value, entry.Min, entry.Max),
                MinBound = entry.Min,
                MaxBound = entry.Max,
                SqlType = entry.SqlType
            }).ToList(),
            Objectives = objectiveDefinitions
        };

        ManualBalanceSessionStore.ClearResult();
        ManualBalanceSessionStore.SaveRequest(request);

        SetStatus("Starting one-shot manual simulation...", MessageType.Info);
        EditorApplication.EnterPlaymode();
    }

    private List<ManualBalanceObjectiveRecord> BuildObjectiveDefinitions()
    {
        var definitions = new List<ManualBalanceObjectiveRecord>();

        if (configuration?.balancerConfigObjectiveItemGroupData == null)
            return definitions;

        foreach (var group in configuration.balancerConfigObjectiveItemGroupData)
        {
            if (group?.balancerConfigObjectiveItemData == null)
                continue;

            foreach (var objective in group.balancerConfigObjectiveItemData)
            {
                if (objective == null || !objective.enabled)
                    continue;

                if (string.IsNullOrWhiteSpace(group.scriptClassName) ||
                    string.IsNullOrWhiteSpace(objective.objectiveVariableName))
                {
                    continue;
                }

                definitions.Add(new ManualBalanceObjectiveRecord
                {
                    GroupName = group.scriptClassName,
                    ScriptClass = group.scriptClassName,
                    VariableName = objective.objectiveVariableName,
                    LowerTarget = objective.lowerBound,
                    UpperTarget = objective.upperBound,
                    MinBound = objective.minBound,
                    MaxBound = objective.maxBound
                });
            }
        }

        return definitions;
    }

    private TextAsset ResolveConfigurationJson()
    {
        if (modeManager == null)
            return configurationJson;

        if (modeManager.ConfigurationJson != null)
            configurationJson = modeManager.ConfigurationJson;

        return configurationJson;
    }

    private List<string> FindRenamedOrMissingFields(
        IReadOnlyList<ManualBalanceObjectiveRecord> objectives)
    {
        var missing = new List<string>();

        foreach (ParameterEntry entry in parameters)
        {
            Type targetType = ResolveType(entry.ScriptClass);
            FieldInfo field = targetType?.GetField(
                entry.VariableName,
                BindingFlags.Instance |
                BindingFlags.Public |
                BindingFlags.NonPublic);

            if (targetType == null || field == null)
                missing.Add($"{ShortTypeName(entry.ScriptClass)}.{entry.VariableName} (parameter)");
        }

        foreach (ManualBalanceObjectiveRecord objective in objectives)
        {
            Type targetType = ResolveType(objective.ScriptClass);
            FieldInfo field = targetType?.GetField(
                objective.VariableName,
                BindingFlags.Instance |
                BindingFlags.Public |
                BindingFlags.NonPublic);

            if (targetType == null || field == null)
                missing.Add($"{ShortTypeName(objective.ScriptClass)}.{objective.VariableName} (objective)");
        }

        return missing.Distinct().ToList();
    }

    private static string ShortTypeName(string configuredName)
    {
        if (string.IsNullOrWhiteSpace(configuredName))
            return "(unknown type)";

        return configuredName.Split(',')[0].Trim();
    }

    private void RefreshScene()
    {
        balancer = FindBalancerInActiveScene();
        modeManager = FindModeManager(balancer);
        balancerManager = FindBalancerManager(balancer);

        LoadConfiguration();
        RebuildParameters();
        RefreshHistory();
        Repaint();
    }

    private void LoadConfiguration()
    {
        DestroyTemporaryConfiguration();
        configuration = null;
        configurationJson = null;

        if (modeManager == null)
            return;

        configurationJson = ResolveConfigurationJson();

        if (modeManager.balancerConfiguration != null)
        {
            configuration = modeManager.balancerConfiguration;
            return;
        }

        if (configurationJson == null)
            return;

        configuration = CreateInstance<BalancerConfiguration>();

        string normalizedJson =
            ModeManager.NormalizeLegacyObjectiveJson(configurationJson.text);

        JsonUtility.FromJsonOverwrite(normalizedJson, configuration);
    }

    private void RebuildParameters()
    {
        // Preserve values currently entered in the window.
        Dictionary<string, float> existingValues =
            parameters.ToDictionary(
                entry => CreateParameterKey(
                    entry.ScriptClass,
                    entry.VariableName),
                entry => entry.Value);

        parameters.Clear();

        if (configuration?.balancerConfigItemGroupData == null)
            return;

        foreach (var group in configuration.balancerConfigItemGroupData)
        {
            if (group?.balancerConfigItemData == null)
                continue;

            foreach (var item in group.balancerConfigItemData)
            {
                if (item == null || !item.enabled)
                    continue;

                float min = Mathf.Min(item.MinBound, item.MaxBound);
                float max = Mathf.Max(item.MinBound, item.MaxBound);

                string key = CreateParameterKey(group.scriptClassName, item.watchVariable);
                float sceneValue = ReadSceneValue(group.scriptClassName, item.watchVariable, item.CurrentValue);

                float value = existingValues.TryGetValue(key, out float existingValue) ? existingValue : sceneValue;

                parameters.Add(new ParameterEntry
                {
                    GroupName = group.scriptClassName,
                    ScriptClass = group.scriptClassName,
                    VariableName = item.watchVariable,
                    SqlType = item.SQLType,
                    Min = min,
                    Max = max,
                    Value = Mathf.Clamp(value, min, max)
                });
            }
        }
    }

    private float ReadSceneValue(
    string scriptClass,
    string variableName,
    float fallbackValue)
    {
        if (balancer?.environments == null)
            return fallbackValue;

        Type targetType = ResolveType(scriptClass);

        if (targetType == null)
            return fallbackValue;

        FieldInfo field = targetType.GetField(variableName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

        if (field == null)
            return fallbackValue;

        foreach (GameObject environment in balancer.environments)
        {
            if (environment == null)
                continue;

            MonoBehaviour[] components = environment.GetComponentsInChildren<MonoBehaviour>(true);

            foreach (MonoBehaviour component in components)
            {
                if (component == null ||
                    !targetType.IsAssignableFrom(component.GetType()))
                {
                    continue;
                }

                object rawValue = field.GetValue(component);

                if (rawValue is int intValue)
                    return intValue;

                if (rawValue is float floatValue)
                    return floatValue;

                try
                {
                    return Convert.ToSingle(rawValue);
                }
                catch
                {
                    return fallbackValue;
                }
            }
        }

        return fallbackValue;
    }
    private static string CreateParameterKey(
    string scriptClass,
    string variableName)
    {
        return $"{scriptClass}::{variableName}";
    }

    private void RefreshHistory()
    {
        if (configuration == null)
        {
            history = new List<ManualBalanceSavedAttempt>();
            return;
        }

        string sceneName = SceneManager.GetActiveScene().name;

        try
        {
            history = ManualBalanceCsvReader.Load(sceneName);
        }
        catch (IOException exception)
        {
            Debug.LogWarning(
                "[Manual Balance] Could not refresh CSV history because the file is in use. " +
                "If it is open in Excel or another editor, close it and press Refresh History.\n" +
                exception.Message);

            SetStatus(
                "CSV history is currently in use. Close the CSV in Excel/another program, " +
                "then press Refresh History.",
                MessageType.Warning);

            // Keep the last successfully loaded history rather than clearing the UI.
            history ??= new List<ManualBalanceSavedAttempt>();
        }
    }

    private void LoadLatestResult()
    {
        latestResult = ManualBalanceSessionStore.LoadResult();
        if (latestResult != null)
        {
            RefreshHistory();
            bool balanced = IsBalancedByTolerance(latestResult.OverallScore);
            SetStatus(
                balanced
                    ? "Simulation is balanced within the configured evaluation tolerance and was recorded in CSV."
                    : "Simulation is outside the configured evaluation tolerance and was recorded in CSV. Continue balancing.",
                balanced ? MessageType.Info : MessageType.Warning);
        }
    }

    private void OnPlayModeStateChanged(PlayModeStateChange state)
    {
        if (state != PlayModeStateChange.EnteredEditMode)
            return;

        // Do this on the next editor update rather than during Play Mode
        // teardown. This avoids UI Toolkit/SerializedObject binding races.
        EditorApplication.delayCall += DeferredPostPlayModeRefresh;
    }

    private void DeferredPostPlayModeRefresh()
    {
        if (this == null)
            return;

        AssetDatabase.Refresh();
        RefreshScene();
        LoadLatestResult();
    }

    private bool ValidateReady()
    {
        if (balancer == null || modeManager == null ||
            balancerManager == null || configuration == null)
        {
            SetStatus("Required balancing components or configuration are missing.", MessageType.Error);
            return false;
        }

        if (balancer.environments == null || balancer.environments.Count == 0)
        {
            SetStatus("GA_Balancer has no environments assigned.", MessageType.Error);
            return false;
        }

        return true;
    }

    private void DestroyTemporaryConfiguration()
    {
        if (configuration != null &&
            configuration != modeManager?.balancerConfiguration)
        {
            DestroyImmediate(configuration);
        }
    }

    private static GA_Balancer FindBalancerInActiveScene()
    {
        Scene scene = SceneManager.GetActiveScene();

        if (!scene.IsValid() || !scene.isLoaded)
            return null;

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            GA_Balancer found = root.GetComponentInChildren<GA_Balancer>(true);
            if (found != null)
                return found;
        }

        return null;
    }

    private static ModeManager FindModeManager(GA_Balancer found) =>
        found == null ? null :
        found.modeManager ??
        found.GetComponent<ModeManager>() ??
        found.GetComponentInParent<ModeManager>(true) ??
        found.GetComponentInChildren<ModeManager>(true);

    private static BalancerManager FindBalancerManager(GA_Balancer found) =>
        found == null ? null :
        found.balancerManager ??
        found.GetComponent<BalancerManager>() ??
        found.GetComponentInParent<BalancerManager>(true) ??
        found.GetComponentInChildren<BalancerManager>(true);

    private static Type ResolveType(string configuredName)
    {
        if (string.IsNullOrWhiteSpace(configuredName))
            return null;

        Type type = Type.GetType(configuredName);
        if (type != null)
            return type;

        string fullName = configuredName.Split(',')[0].Trim();

        foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            type = assembly.GetType(fullName);
            if (type != null)
                return type;
        }

        return null;
    }

    private static bool IsInteger(string sqlType) =>
        string.Equals(sqlType, "int", StringComparison.OrdinalIgnoreCase);

    private float GetBalancedScoreThreshold()
    {
        float tolerance = configuration == null
            ? 0f
            : Mathf.Max(0f, configuration.EvaluationScoreTolerance);

        return 1f - tolerance;
    }

    private bool IsBalancedByTolerance(float overallScore)
    {
        return overallScore >= GetBalancedScoreThreshold();
    }

    private void SetStatus(string message, MessageType type)
    {
        statusMessage = message;
        statusType = type;
        Repaint();
    }
}