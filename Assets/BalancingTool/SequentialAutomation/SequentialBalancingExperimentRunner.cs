using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using UnityEngine;

public sealed class SequentialBalancingExperimentRunner : MonoBehaviour
{
    [Serializable]
    private sealed class ObjectiveDefinition
    {
        public string Code;
        public string VariableName;
    }

    [Serializable]
    public sealed class PermutationSelection
    {
        public string Code;
        public bool Selected = true;
    }

    public enum AutomationStage
    {
        Idle,
        Balancing,
        TestingArithmetic,
        TestingMaxMin,
        Paused,
        Complete
    }

    [Header("References")]
    [SerializeField] private GA_Balancer balancer;
    [SerializeField] private ModeManager automationModeManager;
    [SerializeField] private BalancerConfiguration automationConfiguration;

    [Header("Database Naming")]
    [Tooltip("Prefix before _TAD_Balancing. Leave blank to use BalancerConfiguration.DatabaseName.")]
    [SerializeField] private string databaseNamePrefix;

    [Header("Aggregation Values")]
    [Tooltip("Must match the Arithmetic dropdown value used by Evaluation module.")]
    [SerializeField] private string arithmeticAggregationValue = "Arithmetic Mean (Simple Average)";

    [Tooltip("Must match the Max Min dropdown value used by Evaluation module.")]
    [SerializeField] private string maxMinAggregationValue = "MaxMin (Maximise Minimise)";

    [Header("Launch")]
    [Tooltip("Start automatically whenever this scene enters Play Mode.")]
    [SerializeField] private bool startAutomatically = false;

    // Startup ownership set ONLY when the Sequential Runner's explicit Run/Resume button queued this Play launch
    public static bool ExplicitSequentialLaunchRequested { get; private set; }
    private static bool ExplicitSequentialResumeRequested { get; set; }

#if UNITY_EDITOR
    private const string ExplicitStartRequestKey = "GameBalancer.SequentialExperiment.ExplicitStartRequested";
    private const string ExplicitResumeRequestKey = "GameBalancer.SequentialExperiment.ExplicitResumeRequested";
#endif

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void CaptureExplicitSequentialLaunchRequest()
    {
        // RuntimeInitializeOnLoadMethod runs for every Play launch, including when
        // Domain Reload is disabled, so stale static state cannot leak between runs
        ExplicitSequentialLaunchRequested = false;
        ExplicitSequentialResumeRequested = false;

#if UNITY_EDITOR
        bool startRequested =
            UnityEditor.SessionState.GetBool(ExplicitStartRequestKey, false);
        bool resumeRequested =
            UnityEditor.SessionState.GetBool(ExplicitResumeRequestKey, false);

        UnityEditor.SessionState.EraseBool(ExplicitStartRequestKey);
        UnityEditor.SessionState.EraseBool(ExplicitResumeRequestKey);

        ExplicitSequentialResumeRequested = resumeRequested;
        ExplicitSequentialLaunchRequested = startRequested || resumeRequested;
#endif
    }

    [Header("Permutation Selection")]
    [Tooltip("When enabled, only checked permutations are executed.")]
    [SerializeField] private bool useSelectedPermutations = true;

    [Min(1)]
    [HideInInspector]
    [Tooltip("Number of unique permutations selected by Random Select or Balanced Select.")]
    [SerializeField] private int randomPermutationCount = 30;

    [HideInInspector]
    [Tooltip("Controls reproducible random sampling and deterministic balanced-selection tie-breaking.")]
    [SerializeField] private int randomPermutationSeed = 12345;

    [HideInInspector]
    [SerializeField] private List<PermutationSelection> permutationSelections = new();

    [HideInInspector]
    [SerializeField] private List<string> lastRandomlySelectedPermutationCodes = new();

    [HideInInspector]
    [SerializeField] private List<string> lastBalancedSelectedPermutationCodes = new();

    [HideInInspector]
    [SerializeField] private List<string> lastPublishedOofaSelectedPermutationCodes = new();

    [HideInInspector]
    [SerializeField] private bool lastPublishedOofaValidationPassed;

    [HideInInspector]
    [SerializeField] private string lastPublishedOofaValidationMessage = string.Empty;

    [HideInInspector]
    [SerializeField] private string lastAutomaticSelectionMethod = string.Empty;

    [HideInInspector]
    [SerializeField] private float lastBalancedPositionMaxDeviation;

    [HideInInspector]
    [SerializeField] private float lastBalancedPairwiseMaxDeviation;

    [HideInInspector]
    [SerializeField] private float lastBalancedAdjacencyMaxDeviation;

    [Header("Recovery and Watchdog")]
    [SerializeField] private bool saveCheckpoint = true;
    [Min(30f)][SerializeField] private float stuckTimeoutSeconds = 900f;
    [SerializeField] private bool automaticallyRetryStuckStage = false;
    [Min(0)][SerializeField] private int maximumAutomaticRetries = 1;

    [Header("Debug Validation")]
    [SerializeField] private bool forceAttemptTwoFailure = false;
    [SerializeField] private bool forceAllAttemptsFailure = false;

    [Serializable]
    private sealed class AutomationCheckpoint
    {
        public string ExperimentRunId;
        public AutomationStage Stage;
        public int PermutationIndex;
        public int AttemptIndex;
        public int SuccessfulCandidateCount;
        public int ConsecutiveFailureCount;
        public string ActivePermutationCode;
        public string ActiveBalancingDatabase;
        public string ActiveSuccessDatabase;
        public int RetryCount;
        public List<SequentialExperimentResult> Results = new();
    }

    private readonly List<SequentialExperimentResult> results = new();
    private readonly List<float[]> successfulCandidateGenes = new();
    private List<List<ObjectiveDefinition>> permutations = new();
    private AutomationStage stage;
    private int permutationIndex;
    private int attemptIndex;
    private int successfulCandidateCount;
    private int consecutiveFailureCount;
    private SequentialExperimentResult activeResult;
    private string activePermutationCode;
    private string activeBalancingDatabase;
    private string activeSuccessDatabase;
    private string experimentRunId;
    private string currentDatabase;
    private string lastStatusMessage = "Idle";
    private float lastProgressRealtime;
    private int retryCount;
    private AutomationStage stageBeforePause;

    // Joseph G. Voelkel, "The Design of Order-of-Addition Experiments",
    // Table 7, Design 6: an OofA-OA(24,6,2) design. Component labels 0 to 5
    // are mapped onto the six configured objectives in their configuration order.
    private static readonly int[][] PublishedOofa24Design6 =
    {
        new[] { 0, 1, 5, 2, 4, 3 },
        new[] { 0, 2, 4, 3, 5, 1 },
        new[] { 0, 3, 1, 5, 4, 2 },
        new[] { 0, 4, 5, 1, 3, 2 },
        new[] { 1, 0, 3, 2, 5, 4 },
        new[] { 1, 2, 3, 4, 0, 5 },
        new[] { 1, 4, 3, 2, 5, 0 },
        new[] { 1, 5, 3, 0, 2, 4 },
        new[] { 2, 0, 5, 1, 3, 4 },
        new[] { 2, 1, 4, 5, 0, 3 },
        new[] { 2, 3, 1, 0, 4, 5 },
        new[] { 2, 5, 0, 3, 4, 1 },
        new[] { 2, 5, 4, 3, 0, 1 },
        new[] { 3, 0, 4, 2, 1, 5 },
        new[] { 3, 4, 5, 0, 1, 2 },
        new[] { 3, 5, 2, 0, 1, 4 },
        new[] { 3, 5, 2, 4, 1, 0 },
        new[] { 4, 0, 2, 1, 3, 5 },
        new[] { 4, 0, 5, 3, 2, 1 },
        new[] { 4, 1, 5, 2, 0, 3 },
        new[] { 4, 3, 1, 2, 0, 5 },
        new[] { 5, 1, 0, 4, 2, 3 },
        new[] { 5, 3, 1, 4, 0, 2 },
        new[] { 5, 4, 2, 1, 3, 0 }
    };

    public bool IsRunning { get; private set; }
    public IReadOnlyList<SequentialExperimentResult> Results => results;
    public AutomationStage CurrentStage => stage;
    public string CurrentStageName => stage.ToString();
    public string ExperimentRunId => experimentRunId ?? string.Empty;
    public string CurrentPermutationCode => activePermutationCode ?? string.Empty;
    public int CurrentPermutationNumber => permutations.Count == 0 ? 0 : permutationIndex + 1;
    public int TotalPermutations => permutations.Count;
    public int CurrentCandidateNumber => stage == AutomationStage.Balancing ? successfulCandidateCount + 1 : 0;
    public int TotalCandidatesPerPermutation => Config == null ? 0 : CandidatesPerPermutation;
    public int CurrentAttemptNumber => stage == AutomationStage.Balancing ? attemptIndex + 1 : attemptIndex;
    public int MaximumAttempts => Config == null ? 0 : Mathf.Max(1, Config.MaxCandidates);
    public int SuccessfulCandidateCount => successfulCandidateCount;
    public int ConsecutiveFailureCount => consecutiveFailureCount;
    public int MaximumConsecutiveFailures => Config == null ? 0 : Mathf.Max(1, Config.ConcurrentFailedCandidates);
    public string CurrentDatabase => currentDatabase ?? string.Empty;
    public string LastStatusMessage => lastStatusMessage ?? string.Empty;
    public float SecondsSinceProgress => IsRunning ? Mathf.Max(0f, Time.realtimeSinceStartup - lastProgressRealtime) : 0f;
    public float StuckTimeoutSeconds => stuckTimeoutSeconds;
    public bool HasCheckpoint
    {
        get
        {
            try
            {
                return File.Exists(CheckpointPath);
            }
            catch
            {
                return false;
            }
        }
    }
    public bool IsPaused => stage == AutomationStage.Paused;

    public bool UseSelectedPermutations
    {
        get => useSelectedPermutations;
        set => useSelectedPermutations = value;
    }

    public int RandomPermutationCount
    {
        get => randomPermutationCount;
        set => randomPermutationCount = Mathf.Max(1, value);
    }

    public int RandomPermutationSeed
    {
        get => randomPermutationSeed;
        set => randomPermutationSeed = value;
    }

    public IReadOnlyList<PermutationSelection> PermutationSelections => permutationSelections;
    public IReadOnlyList<string> LastRandomlySelectedPermutationCodes =>
        lastRandomlySelectedPermutationCodes ?? (IReadOnlyList<string>)Array.Empty<string>();
    public IReadOnlyList<string> LastBalancedSelectedPermutationCodes =>
        lastBalancedSelectedPermutationCodes ?? (IReadOnlyList<string>)Array.Empty<string>();
    public IReadOnlyList<string> LastPublishedOofaSelectedPermutationCodes =>
        lastPublishedOofaSelectedPermutationCodes ?? (IReadOnlyList<string>)Array.Empty<string>();
    public bool LastPublishedOofaValidationPassed => lastPublishedOofaValidationPassed;
    public string LastPublishedOofaValidationMessage => lastPublishedOofaValidationMessage ?? string.Empty;
    public bool CanSelectPublishedOofa24 => permutationSelections != null && permutationSelections.Count == 720;
    public string LastAutomaticSelectionMethod => lastAutomaticSelectionMethod ?? string.Empty;
    public float LastBalancedPositionMaxDeviation => lastBalancedPositionMaxDeviation;
    public float LastBalancedPairwiseMaxDeviation => lastBalancedPairwiseMaxDeviation;
    public float LastBalancedAdjacencyMaxDeviation => lastBalancedAdjacencyMaxDeviation;

    public int SelectedPermutationCount => permutationSelections == null
        ? 0
        : permutationSelections.Count(item => item != null && item.Selected);

    public bool IsApplicable => enabled && ResolveReferences(false);
    public bool ClaimsStartupOwnership => ExplicitSequentialLaunchRequested;

    private BalancerConfiguration Config
    {
        get
        {
            if (Application.isPlaying &&
                automationModeManager != null &&
                automationModeManager.balancerConfiguration != null)
            {
                return automationModeManager.balancerConfiguration;
            }

            if (automationConfiguration != null)
                return automationConfiguration;

            if (automationModeManager != null &&
                automationModeManager.balancerConfiguration != null)
            {
                return automationModeManager.balancerConfiguration;
            }

            return balancer != null ? balancer.balancerConfiguration : null;
        }
    }
    private int CandidatesPerPermutation => Mathf.Max(1, Config.GenerateXCandidates);

    private void OnValidate()
    {
        ResolveReferences(false);
    }

    private void Awake()
    {
        ResolveSceneComponents();

        if (ExplicitSequentialLaunchRequested)
        {
            Debug.Log($"[Experiment] Explicit sequential launch request active. " +
                $"resume={ExplicitSequentialResumeRequested}.");
        }

        if (balancer == null)
        {
            Debug.LogError("[Experiment] GA_Balancer could not be resolved.");
            return;
        }

        balancer.SequentialBalanceCompleted += HandleBalanceCompleted;
        balancer.SequentialGenerationProgress += HandleSequentialGenerationProgress;
        balancer.AutomatedTestingCandidateScoresCompleted += HandleTestingCandidateScoresCompleted;
        balancer.AutomatedTestingBatchProgress += HandleTestingBatchProgress;
        balancer.AutomatedTestingCompleted += HandleTestingPassCompleted;
    }

    private void Start()
    {
        SynchroniseRuntimeConfiguration(true);

        bool shouldResume =
            ExplicitSequentialLaunchRequested && ExplicitSequentialResumeRequested;
        bool shouldStart =
            ExplicitSequentialLaunchRequested && !ExplicitSequentialResumeRequested;

        if (shouldResume && HasCheckpoint)
        {
            ResumeFromCheckpoint();
            return;
        }

        if (shouldStart)
        {
            StartExperiment();
            return;
        }

        if (startAutomatically)
        {
            Debug.LogWarning("[Experiment] Start Automatically is ignored by the button-only " +
                "startup ownership policy. Use the Sequential Runner Run button.");
        }
    }

    // This is the ONLY path that requests sequential startup ownership.
    public void QueueStartWhenPlayModeBegins()
    {
#if UNITY_EDITOR
        UnityEditor.SessionState.SetBool(ExplicitResumeRequestKey, false);
        UnityEditor.SessionState.SetBool(ExplicitStartRequestKey, true);
#else
        Debug.LogWarning(
            "[Experiment] QueueStartWhenPlayModeBegins is an Editor-only pre-Play launch helper.");
#endif
    }

    // This is also an explicit sequential launch and therefore owns startup
    public void QueueResumeWhenPlayModeBegins()
    {
#if UNITY_EDITOR
        UnityEditor.SessionState.SetBool(ExplicitStartRequestKey, false);
        UnityEditor.SessionState.SetBool(ExplicitResumeRequestKey, true);
#else
        Debug.LogWarning(
            "[Experiment] QueueResumeWhenPlayModeBegins is an Editor-only pre-Play launch helper.");
#endif
    }

    private void Update()
    {
        if (!IsRunning || IsPaused || stuckTimeoutSeconds <= 0f)
            return;

        if (SecondsSinceProgress < stuckTimeoutSeconds)
            return;

        SetStatus($"Watchdog detected no progress for {SecondsSinceProgress:0} seconds.");

        if (automaticallyRetryStuckStage && retryCount < maximumAutomaticRetries)
        {
            retryCount++;
            RetryCurrentStage();
        }
        else
        {
            PauseExperiment();
        }
    }

    private void OnDestroy()
    {
        if (balancer == null)
            return;

        balancer.SequentialBalanceCompleted -= HandleBalanceCompleted;
        balancer.SequentialGenerationProgress -= HandleSequentialGenerationProgress;
        balancer.AutomatedTestingCandidateScoresCompleted -= HandleTestingCandidateScoresCompleted;
        balancer.AutomatedTestingBatchProgress -= HandleTestingBatchProgress;
        balancer.AutomatedTestingCompleted -= HandleTestingPassCompleted;
    }

    private GA_Balancer ResolveBalancer()
    {
        ResolveReferences(false);
        return balancer;
    }

    private void ResolveSceneComponents()
    {
        if (balancer == null)
            balancer = GetComponent<GA_Balancer>();

        if (balancer == null)
            balancer = GetComponentInParent<GA_Balancer>(true);

        if (balancer == null)
            balancer = GetComponentInChildren<GA_Balancer>(true);

        if (balancer == null)
            balancer = FindObjectsOfType<GA_Balancer>(true).FirstOrDefault();

        if (automationModeManager == null && balancer != null)
            automationModeManager = balancer.modeManager;

        if (automationModeManager == null && balancer != null)
            automationModeManager = balancer.GetComponent<ModeManager>();

        if (automationModeManager == null)
            automationModeManager = GetComponent<ModeManager>();

        if (automationModeManager == null)
            automationModeManager = GetComponentInParent<ModeManager>(true);

        if (automationModeManager == null)
            automationModeManager = GetComponentInChildren<ModeManager>(true);

        if (automationModeManager == null)
            automationModeManager = FindObjectsOfType<ModeManager>(true).FirstOrDefault();
    }

    private bool SynchroniseRuntimeConfiguration(bool logDetails)
    {
        ResolveSceneComponents();

        BalancerConfiguration resolvedConfiguration = null;


        if (Application.isPlaying && automationModeManager != null)
            resolvedConfiguration = automationModeManager.balancerConfiguration;

        if (resolvedConfiguration == null)
            resolvedConfiguration = automationConfiguration;

        if (resolvedConfiguration == null && automationModeManager != null)
            resolvedConfiguration = automationModeManager.balancerConfiguration;

        if (resolvedConfiguration == null && balancer != null)
            resolvedConfiguration = balancer.balancerConfiguration;

        if (resolvedConfiguration != null)
        {
            automationConfiguration = resolvedConfiguration;

            if (automationModeManager != null)
                automationModeManager.balancerConfiguration = resolvedConfiguration;

            if (balancer != null)
            {
                balancer.modeManager = automationModeManager;
                balancer.balancerConfiguration = resolvedConfiguration;
            }

            RunManager.balancerConfiguration = resolvedConfiguration;
            RunManager.modeManager = automationModeManager;
        }

        bool valid = balancer != null &&
                     automationModeManager != null &&
                     resolvedConfiguration != null;

        if (!valid && logDetails)
        {
            Debug.LogError("[Experiment] Reference resolution failed. " +
                $"GA_Balancer={(balancer != null ? "found" : "missing")}, " +
                $"ModeManager={(automationModeManager != null ? "found" : "missing")}, " +
                $"runtime BalancerConfiguration={(resolvedConfiguration != null ? "found" : "missing")}. " +
                "Ensure ModeManager has a JSON file or configuration assigned.");
        }

        return valid;
    }

    private bool ResolveReferences(bool logDetails)
    {
        return SynchroniseRuntimeConfiguration(logDetails);
    }

    // Applies the mode, aggregation and database settings required for th current automation phase
    private void ConfigureForSequentialAutomation(
        string generatedDatabase,
        string successSourceDatabase,
        string aggregationMethod,
        bool testing)
    {
        if (!SynchroniseRuntimeConfiguration(true))
            throw new InvalidOperationException("Sequential automation could not resolve the shared runtime configuration.");

        BalancerConfiguration config = Config;
        ModeManager mode = automationModeManager;

        mode.balancingMode = testing
            ? ModeManager.BalancingMode.TESTING
            : ModeManager.BalancingMode.BALANCING;

        config.BalancingMode = "Sequence-Objective";
        config.MultiObjectiveEvaluationMethod = aggregationMethod;
        config.DatabaseNameGenerated = generatedDatabase;

        if (testing)
            config.SelectDatabase = successSourceDatabase;
    }

    //prepares the configuration without starting a run
    public bool PrepareConfigurationFromInspector()
    {
        if (!ValidateReferences())
            return false;

        automationModeManager.balancingMode = ModeManager.BalancingMode.BALANCING;
        Config.BalancingMode = "Sequence-Objective";
        Config.MultiObjectiveEvaluationMethod = arithmeticAggregationValue;

        Debug.Log("[Experiment] Configuration prepared: BALANCING, " +
            "Sequence-Objective, Arithmetic. Press Run to begin.");

        return true;
    }

    [ContextMenu("Start Sequential SQL Automation")]
    public void StartExperiment()
    {
        if (IsRunning || !ValidateConfiguration())
            return;

        List<ObjectiveDefinition> objectives = GetConfiguredObjectives();
        if (objectives.Count == 0)
        {
            Debug.LogError("[Experiment] No enabled objectives with IDs were configured.");
            return;
        }

        if (objectives.Any(objective => string.IsNullOrWhiteSpace(objective.Code)))
        {
            Debug.LogError("[Experiment] Every enabled objective needs a valid objective ID.");
            return;
        }

        if (objectives.Select(objective => objective.Code).Distinct().Count() != objectives.Count)
        {
            Debug.LogError("[Experiment] Every objective ID must be unique.");
            return;
        }

        permutations = BuildSelectedPermutations(objectives);
        if (permutations.Count == 0)
        {
            Debug.LogError("[Experiment] No permutations are selected. " +
                "Refresh the list and select at least one permutation.");
            return;
        }

        results.Clear();
        permutationIndex = 0;
        attemptIndex = 0;
        successfulCandidateCount = 0;
        consecutiveFailureCount = 0;
        successfulCandidateGenes.Clear();
        stage = AutomationStage.Balancing;
        IsRunning = true;
        experimentRunId = DateTime.UtcNow.ToString("yyyyMMdd_HHmmss");
        retryCount = 0;
        Time.timeScale = 1f;
        MarkProgress("Automation started.");
        SaveCheckpoint();

        StartPermutation();
    }

    public bool RefreshPermutationSelections()
    {
        if (!ValidateReferences())
            return false;

        List<ObjectiveDefinition> objectives = GetConfiguredObjectives();

        if (objectives.Count == 0)
        {
            Debug.LogError("[Experiment] No objectives with both objectiveVariableName " +
                "and permutationId were found in the resolved configuration.");
            return false;
        }

        List<List<ObjectiveDefinition>> generated =
            ObjectivePermutationGenerator.Generate(objectives);

        SynchronisePermutationSelections(generated, true);
        PruneLastAutomaticSelections();
        MarkRunnerDirty();

        Debug.Log($"[Experiment] Generated {permutationSelections.Count} permutation selections.");
        return true;
    }

    public void SelectAllPermutations()
    {
        EnsurePermutationSelectionsExist();
        foreach (PermutationSelection selection in permutationSelections)
            selection.Selected = true;
        MarkRunnerDirty();
    }

    public void DeselectAllPermutations()
    {
        EnsurePermutationSelectionsExist();
        foreach (PermutationSelection selection in permutationSelections)
            selection.Selected = false;
        MarkRunnerDirty();
    }

    public void RandomlySelectPermutations()
    {
        EnsurePermutationSelectionsExist();
        if (permutationSelections.Count == 0)
            return;

        int count = Mathf.Clamp(randomPermutationCount, 1, permutationSelections.Count);
        foreach (PermutationSelection selection in permutationSelections)
            selection.Selected = false;

        if (lastRandomlySelectedPermutationCodes == null)
            lastRandomlySelectedPermutationCodes = new List<string>();
        else
            lastRandomlySelectedPermutationCodes.Clear();

        if (lastBalancedSelectedPermutationCodes == null)
            lastBalancedSelectedPermutationCodes = new List<string>();
        else
            lastBalancedSelectedPermutationCodes.Clear();

        ClearPublishedOofaSelectionState();
        lastAutomaticSelectionMethod = "Random";
        ResetBalancedSelectionDiagnostics();

        var random = new System.Random(randomPermutationSeed);
        List<int> indices = Enumerable.Range(0, permutationSelections.Count).ToList();
        Shuffle(indices, random);

        for (int i = 0; i < count; i++)
        {
            PermutationSelection selection = permutationSelections[indices[i]];
            if (selection == null)
                continue;

            selection.Selected = true;
            if (!string.IsNullOrWhiteSpace(selection.Code))
                lastRandomlySelectedPermutationCodes.Add(selection.Code);
        }

        lastRandomlySelectedPermutationCodes.Sort(StringComparer.Ordinal);
        MarkRunnerDirty();
        Debug.Log($"[Experiment] Randomly selected {count}/{permutationSelections.Count} " +
            $"permutations using seed {randomPermutationSeed}.");
    }

    public void BalancedSelectPermutations()
    {
        if (!ValidateReferences())
            return;

        List<ObjectiveDefinition> objectives = GetConfiguredObjectives();
        if (objectives.Count == 0)
        {
            Debug.LogError("[Experiment] Cannot build a balanced subset without objectives.");
            return;
        }

        List<List<ObjectiveDefinition>> generated =
            ObjectivePermutationGenerator.Generate(objectives);

        if (generated == null || generated.Count == 0)
        {
            Debug.LogError("[Experiment] No permutations were generated for balanced selection.");
            return;
        }

        SynchronisePermutationSelections(generated, false);

        int count = Mathf.Clamp(randomPermutationCount, 1, generated.Count);
        int objectiveCount = objectives.Count;

        var objectiveIndex = objectives
            .Select((objective, index) => new { objective.VariableName, Index = index })
            .ToDictionary(item => item.VariableName, item => item.Index, StringComparer.Ordinal);

        var orders = new int[generated.Count][];
        for (int i = 0; i < generated.Count; i++)
        {
            orders[i] = generated[i]
                .Select(objective => objectiveIndex[objective.VariableName])
                .ToArray();
        }

        var positionCounts = new int[objectiveCount, objectiveCount];
        var precedenceCounts = new int[objectiveCount, objectiveCount];
        var adjacencyCounts = new int[objectiveCount, objectiveCount];

        float positionTarget = count / (float)objectiveCount;
        float precedenceTarget = count / 2f;
        float adjacencyTarget = count / (float)objectiveCount;

        var random = new System.Random(randomPermutationSeed);
        List<int> traversalOrder = Enumerable.Range(0, generated.Count).ToList();
        Shuffle(traversalOrder, random);

        var selectedIndices = new List<int>(count);
        var selectedFlags = new bool[generated.Count];

        // Greedily add whichever remaining permutation most reduces the final
        // normalised squared error across all three criteria
        for (int selectedNumber = 0; selectedNumber < count; selectedNumber++)
        {
            int bestIndex = -1;
            double bestDelta = double.PositiveInfinity;

            foreach (int candidateIndex in traversalOrder)
            {
                if (selectedFlags[candidateIndex])
                    continue;

                double delta = CalculateBalanceDeltaForAdd(
                    orders[candidateIndex],
                    positionCounts,
                    precedenceCounts,
                    adjacencyCounts,
                    positionTarget,
                    precedenceTarget,
                    adjacencyTarget);

                if (delta < bestDelta - 1e-12)
                {
                    bestDelta = delta;
                    bestIndex = candidateIndex;
                }
            }

            if (bestIndex < 0)
                break;

            selectedFlags[bestIndex] = true;
            selectedIndices.Add(bestIndex);
            ApplyPermutationToBalanceCounts(
                orders[bestIndex],
                positionCounts,
                precedenceCounts,
                adjacencyCounts,
                +1);
        }

        // Improve the greedy solution with deterministic seeded swaps
        // A swap is kept only when it strictly reduces the total representation error
        if (selectedIndices.Count > 0 && selectedIndices.Count < generated.Count)
        {
            double currentScore = CalculateBalanceScore(
                positionCounts,
                precedenceCounts,
                adjacencyCounts,
                positionTarget,
                precedenceTarget,
                adjacencyTarget);

            int improvementAttempts = Math.Min(5000, Math.Max(750, generated.Count));

            for (int attempt = 0; attempt < improvementAttempts; attempt++)
            {
                int selectedSlot = random.Next(selectedIndices.Count);
                int removeIndex = selectedIndices[selectedSlot];

                int addIndex;
                do
                {
                    addIndex = random.Next(generated.Count);
                }
                while (selectedFlags[addIndex]);

                ApplyPermutationToBalanceCounts(
                    orders[removeIndex], positionCounts, precedenceCounts, adjacencyCounts, -1);
                ApplyPermutationToBalanceCounts(
                    orders[addIndex], positionCounts, precedenceCounts, adjacencyCounts, +1);

                double proposedScore = CalculateBalanceScore(
                    positionCounts,
                    precedenceCounts,
                    adjacencyCounts,
                    positionTarget,
                    precedenceTarget,
                    adjacencyTarget);

                if (proposedScore < currentScore - 1e-12)
                {
                    selectedFlags[removeIndex] = false;
                    selectedFlags[addIndex] = true;
                    selectedIndices[selectedSlot] = addIndex;
                    currentScore = proposedScore;
                }
                else
                {
                    ApplyPermutationToBalanceCounts(
                        orders[addIndex], positionCounts, precedenceCounts, adjacencyCounts, -1);
                    ApplyPermutationToBalanceCounts(
                        orders[removeIndex], positionCounts, precedenceCounts, adjacencyCounts, +1);
                }
            }
        }

        var selectedCodes = new HashSet<string>(
            selectedIndices.Select(index => GetPermutationCode(generated[index])),
            StringComparer.Ordinal);

        foreach (PermutationSelection selection in permutationSelections)
        {
            if (selection != null)
                selection.Selected = selectedCodes.Contains(selection.Code);
        }

        if (lastBalancedSelectedPermutationCodes == null)
            lastBalancedSelectedPermutationCodes = new List<string>();
        else
            lastBalancedSelectedPermutationCodes.Clear();

        lastBalancedSelectedPermutationCodes.AddRange(
            selectedCodes.OrderBy(code => code, StringComparer.Ordinal));

        if (lastRandomlySelectedPermutationCodes == null)
            lastRandomlySelectedPermutationCodes = new List<string>();
        else
            lastRandomlySelectedPermutationCodes.Clear();

        ClearPublishedOofaSelectionState();
        lastAutomaticSelectionMethod = "Balanced";
        lastBalancedPositionMaxDeviation = CalculateMaximumDeviation(
            positionCounts, positionTarget, includeDiagonal: true);
        lastBalancedPairwiseMaxDeviation = CalculateMaximumDeviation(
            precedenceCounts, precedenceTarget, includeDiagonal: false);
        lastBalancedAdjacencyMaxDeviation = CalculateMaximumDeviation(
            adjacencyCounts, adjacencyTarget, includeDiagonal: false);

        MarkRunnerDirty();
        Debug.Log($"[Experiment] Balanced-selected {selectedIndices.Count}/{generated.Count} " +
            $"permutations using seed {randomPermutationSeed}. " +
            $"Max deviations: position={lastBalancedPositionMaxDeviation:0.##}, " +
            $"pairwise={lastBalancedPairwiseMaxDeviation:0.##}, " +
            $"adjacency={lastBalancedAdjacencyMaxDeviation:0.##}.");
    }

    // Selects the published 24-run six-component OofA orthogonal array from
    // Voelkel (2017), Table 7, Design 6. The design is validated at runtime
    // against the full 720-run permutation space for OofA-OA strength 2 before any checkboxes are changed
    public void SelectPublishedOofa24Design()
    {
        if (!ValidateReferences())
            return;

        List<ObjectiveDefinition> objectives = GetConfiguredObjectives();
        if (objectives.Count != 6)
        {
            SetPublishedOofaValidationFailure($"Published OofA 24 requires exactly 6 objectives; found {objectives.Count}.");
            Debug.LogError($"[Experiment] {lastPublishedOofaValidationMessage}");
            MarkRunnerDirty();
            return;
        }

        List<List<ObjectiveDefinition>> generated =
            ObjectivePermutationGenerator.Generate(objectives);

        if (generated == null || generated.Count != 720)
        {
            SetPublishedOofaValidationFailure($"Published OofA 24 requires the complete 6! = 720 permutation space; " +
                $"generated {(generated == null ? 0 : generated.Count)} permutations.");
            Debug.LogError($"[Experiment] {lastPublishedOofaValidationMessage}");
            MarkRunnerDirty();
            return;
        }

        SynchronisePermutationSelections(generated, false);

        int uniqueGeneratedCodeCount = generated
            .Select(GetPermutationCode)
            .Distinct(StringComparer.Ordinal)
            .Count();
        if (uniqueGeneratedCodeCount != generated.Count)
        {
            SetPublishedOofaValidationFailure($"Generated permutation display codes are not unique ({uniqueGeneratedCodeCount}/{generated.Count}). " +
                "Use permutation IDs whose concatenated codes uniquely identify all 720 orders before using checkbox selection.");
            Debug.LogError($"[Experiment] {lastPublishedOofaValidationMessage}");
            MarkRunnerDirty();
            return;
        }

        var objectiveIndex = objectives
            .Select((objective, index) => new { objective.VariableName, Index = index })
            .ToDictionary(item => item.VariableName, item => item.Index, StringComparer.Ordinal);

        int[][] fullOrders = generated
            .Select(permutation => permutation
                .Select(objective => objectiveIndex[objective.VariableName])
                .ToArray())
            .ToArray();

        var generatedByOrder = new Dictionary<string, List<ObjectiveDefinition>>(StringComparer.Ordinal);
        foreach (List<ObjectiveDefinition> permutation in generated)
        {
            int[] order = permutation
                .Select(objective => objectiveIndex[objective.VariableName])
                .ToArray();
            generatedByOrder[OrderKey(order)] = permutation;
        }

        var selectedPermutations = new List<List<ObjectiveDefinition>>(24);
        foreach (int[] publishedOrder in PublishedOofa24Design6)
        {
            if (!generatedByOrder.TryGetValue(OrderKey(publishedOrder), out List<ObjectiveDefinition> permutation))
            {
                SetPublishedOofaValidationFailure($"Published OofA row {OrderKey(publishedOrder)} was not found in the generated permutation space.");
                Debug.LogError($"[Experiment] {lastPublishedOofaValidationMessage}");
                MarkRunnerDirty();
                return;
            }

            selectedPermutations.Add(permutation);
        }

        int[][] selectedOrders = PublishedOofa24Design6
            .Select(order => order.ToArray())
            .ToArray();

        if (!ValidateOofaStrength2(fullOrders, selectedOrders, out string validationMessage))
        {
            SetPublishedOofaValidationFailure(validationMessage);
            Debug.LogError($"[Experiment] Published OofA 24 validation failed: {validationMessage}");
            MarkRunnerDirty();
            return;
        }

        var selectedCodes = new HashSet<string>(
            selectedPermutations.Select(GetPermutationCode),
            StringComparer.Ordinal);

        if (selectedCodes.Count != 24)
        {
            SetPublishedOofaValidationFailure($"Published OofA 24 produced {selectedCodes.Count} unique permutation codes instead of 24. " +
                "Ensure permutation IDs form unique codes.");
            Debug.LogError($"[Experiment] {lastPublishedOofaValidationMessage}");
            MarkRunnerDirty();
            return;
        }

        foreach (PermutationSelection selection in permutationSelections)
        {
            if (selection != null)
                selection.Selected = selectedCodes.Contains(selection.Code);
        }

        if (lastPublishedOofaSelectedPermutationCodes == null)
            lastPublishedOofaSelectedPermutationCodes = new List<string>();
        else
            lastPublishedOofaSelectedPermutationCodes.Clear();

        // keep the exact published Table 7 row order
        // This list is also used as the runtime execution order by BuildSelectedPermutations()
        lastPublishedOofaSelectedPermutationCodes.AddRange(
            selectedPermutations.Select(GetPermutationCode));

        if (lastRandomlySelectedPermutationCodes == null)
            lastRandomlySelectedPermutationCodes = new List<string>();
        else
            lastRandomlySelectedPermutationCodes.Clear();

        if (lastBalancedSelectedPermutationCodes == null)
            lastBalancedSelectedPermutationCodes = new List<string>();
        else
            lastBalancedSelectedPermutationCodes.Clear();

        randomPermutationCount = 24;
        lastAutomaticSelectionMethod = "Published OofA 24";
        lastPublishedOofaValidationPassed = true;
        lastPublishedOofaValidationMessage = "Validated OofA-OA(24,6,2): all PWO-factor pairs match the relative frequencies of the full 720-run design. " +
            "Execution order follows the published Table 7 row order shown below.";
        ResetBalancedSelectionDiagnostics();

        MarkRunnerDirty();
        Debug.Log("[Experiment] Selected published Voelkel Table 7 Design 6: " +
            "24/720 permutations. OofA-OA(24,6,2) strength-2 validation passed.");
    }

    private void ClearPublishedOofaSelectionState()
    {
        if (lastPublishedOofaSelectedPermutationCodes == null)
            lastPublishedOofaSelectedPermutationCodes = new List<string>();
        else
            lastPublishedOofaSelectedPermutationCodes.Clear();

        lastPublishedOofaValidationPassed = false;
        lastPublishedOofaValidationMessage = string.Empty;
    }

    private void SetPublishedOofaValidationFailure(string message)
    {
        ClearPublishedOofaSelectionState();
        lastPublishedOofaValidationMessage = message ?? "Published OofA validation failed.";
    }

    private static string OrderKey(IEnumerable<int> order) => string.Join(",", order);

    private static bool ValidateOofaStrength2(
        IReadOnlyList<int[]> fullOrders,
        IReadOnlyList<int[]> selectedOrders,
        out string message)
    {
        message = string.Empty;

        if (fullOrders == null || selectedOrders == null ||
            fullOrders.Count == 0 || selectedOrders.Count == 0)
        {
            message = "Full and selected permutation sets must both be non-empty.";
            return false;
        }

        if (fullOrders.Count % selectedOrders.Count != 0)
        {
            message = $"Full design size {fullOrders.Count} is not an integer multiple of selected size {selectedOrders.Count}.";
            return false;
        }

        int objectiveCount = fullOrders[0].Length;
        if (objectiveCount != 6 || selectedOrders.Any(order => order == null || order.Length != objectiveCount))
        {
            message = "Published OofA validation expected 24 permutations of 6 objectives.";
            return false;
        }

        if (selectedOrders.Count != 24 || selectedOrders.Select(OrderKey).Distinct().Count() != 24)
        {
            message = "Published OofA design must contain exactly 24 unique rows.";
            return false;
        }

        foreach (int[] order in selectedOrders)
        {
            if (order.Distinct().Count() != objectiveCount ||
                order.Any(value => value < 0 || value >= objectiveCount))
            {
                message = "Each published OofA row must be a permutation of component labels 0..5.";
                return false;
            }
        }

        int scale = fullOrders.Count / selectedOrders.Count;
        int pairFactorCount = objectiveCount * (objectiveCount - 1) / 2;
        int[][] fullPwo = fullOrders.Select(order => BuildPwoVector(order, objectiveCount)).ToArray();
        int[][] selectedPwo = selectedOrders.Select(order => BuildPwoVector(order, objectiveCount)).ToArray();

        // Strength 1 is included explicitly for clearer validation failures
        for (int factor = 0; factor < pairFactorCount; factor++)
        {
            int fullOnes = fullPwo.Count(row => row[factor] == 1);
            int selectedOnes = selectedPwo.Count(row => row[factor] == 1);
            if (selectedOnes * scale != fullOnes)
            {
                message = $"PWO factor {factor} does not match the full-design marginal frequency.";
                return false;
            }
        }

        // OofA-OA strength 2 - every pair of PWO columns must reproduce the
        // relative 2x2 frequency table from the complete 720-run design
        for (int firstFactor = 0; firstFactor < pairFactorCount; firstFactor++)
        {
            for (int secondFactor = firstFactor + 1; secondFactor < pairFactorCount; secondFactor++)
            {
                var fullCells = new int[4];
                var selectedCells = new int[4];

                foreach (int[] row in fullPwo)
                    fullCells[(row[firstFactor] << 1) | row[secondFactor]]++;

                foreach (int[] row in selectedPwo)
                    selectedCells[(row[firstFactor] << 1) | row[secondFactor]]++;

                for (int cell = 0; cell < 4; cell++)
                {
                    if (selectedCells[cell] * scale != fullCells[cell])
                    {
                        message =
                            $"PWO factors {firstFactor} and {secondFactor}, cell {cell}, " +
                            "do not match the full-design relative frequency.";
                        return false;
                    }
                }
            }
        }

        message = "OofA-OA(24,6,2) strength-2 validation passed.";
        return true;
    }

    private static int[] BuildPwoVector(int[] order, int objectiveCount)
    {
        var positions = new int[objectiveCount];
        for (int position = 0; position < order.Length; position++)
            positions[order[position]] = position;

        var vector = new int[objectiveCount * (objectiveCount - 1) / 2];
        int index = 0;
        for (int first = 0; first < objectiveCount; first++)
        {
            for (int second = first + 1; second < objectiveCount; second++)
                vector[index++] = positions[first] < positions[second] ? 1 : 0;
        }

        return vector;
    }

    private void ResetBalancedSelectionDiagnostics()
    {
        lastBalancedPositionMaxDeviation = 0f;
        lastBalancedPairwiseMaxDeviation = 0f;
        lastBalancedAdjacencyMaxDeviation = 0f;
    }

    private static void Shuffle(List<int> values, System.Random random)
    {
        for (int i = values.Count - 1; i > 0; i--)
        {
            int j = random.Next(i + 1);
            (values[i], values[j]) = (values[j], values[i]);
        }
    }

    private static double CalculateBalanceDeltaForAdd(
        int[] order,
        int[,] positionCounts,
        int[,] precedenceCounts,
        int[,] adjacencyCounts,
        float positionTarget,
        float precedenceTarget,
        float adjacencyTarget)
    {
        int n = order.Length;
        double positionDelta = 0d;
        double precedenceDelta = 0d;
        double adjacencyDelta = 0d;

        for (int position = 0; position < n; position++)
        {
            int objective = order[position];
            int before = positionCounts[objective, position];
            positionDelta += Squared(before + 1 - positionTarget) -
                             Squared(before - positionTarget);
        }

        for (int first = 0; first < n; first++)
        {
            for (int second = first + 1; second < n; second++)
            {
                int beforeObjective = order[first];
                int afterObjective = order[second];
                int before = precedenceCounts[beforeObjective, afterObjective];
                precedenceDelta += Squared(before + 1 - precedenceTarget) -
                                   Squared(before - precedenceTarget);
            }
        }

        for (int position = 0; position < n - 1; position++)
        {
            int from = order[position];
            int to = order[position + 1];
            int before = adjacencyCounts[from, to];
            adjacencyDelta += Squared(before + 1 - adjacencyTarget) -
                              Squared(before - adjacencyTarget);
        }

        return NormaliseBalanceComponent(positionDelta, n * n, positionTarget) +
               NormaliseBalanceComponent(precedenceDelta, n * (n - 1), precedenceTarget) +
               NormaliseBalanceComponent(adjacencyDelta, n * (n - 1), adjacencyTarget);
    }

    private static void ApplyPermutationToBalanceCounts(
        int[] order,
        int[,] positionCounts,
        int[,] precedenceCounts,
        int[,] adjacencyCounts,
        int delta)
    {
        int n = order.Length;

        for (int position = 0; position < n; position++)
            positionCounts[order[position], position] += delta;

        for (int first = 0; first < n; first++)
        {
            for (int second = first + 1; second < n; second++)
                precedenceCounts[order[first], order[second]] += delta;
        }

        for (int position = 0; position < n - 1; position++)
            adjacencyCounts[order[position], order[position + 1]] += delta;
    }

    private static double CalculateBalanceScore(
        int[,] positionCounts,
        int[,] precedenceCounts,
        int[,] adjacencyCounts,
        float positionTarget,
        float precedenceTarget,
        float adjacencyTarget)
    {
        int n = positionCounts.GetLength(0);
        double positionScore = 0d;
        double precedenceScore = 0d;
        double adjacencyScore = 0d;

        for (int objective = 0; objective < n; objective++)
        {
            for (int position = 0; position < n; position++)
                positionScore += Squared(positionCounts[objective, position] - positionTarget);
        }

        for (int from = 0; from < n; from++)
        {
            for (int to = 0; to < n; to++)
            {
                if (from == to)
                    continue;

                precedenceScore += Squared(precedenceCounts[from, to] - precedenceTarget);
                adjacencyScore += Squared(adjacencyCounts[from, to] - adjacencyTarget);
            }
        }

        return NormaliseBalanceComponent(positionScore, n * n, positionTarget) +
               NormaliseBalanceComponent(precedenceScore, n * (n - 1), precedenceTarget) +
               NormaliseBalanceComponent(adjacencyScore, n * (n - 1), adjacencyTarget);
    }

    private static double NormaliseBalanceComponent(
        double squaredError,
        int cellCount,
        float target)
    {
        double scale = Math.Max(1d, target * target);
        return squaredError / Math.Max(1, cellCount) / scale;
    }

    private static double Squared(double value) => value * value;

    private static float CalculateMaximumDeviation(
        int[,] counts,
        float target,
        bool includeDiagonal)
    {
        int rows = counts.GetLength(0);
        int columns = counts.GetLength(1);
        float maximum = 0f;

        for (int row = 0; row < rows; row++)
        {
            for (int column = 0; column < columns; column++)
            {
                if (!includeDiagonal && row == column)
                    continue;

                maximum = Mathf.Max(maximum, Mathf.Abs(counts[row, column] - target));
            }
        }

        return maximum;
    }

    public void SetPermutationSelected(int index, bool selected)
    {
        if (permutationSelections == null ||
            index < 0 || index >= permutationSelections.Count ||
            permutationSelections[index] == null)
        {
            return;
        }

        if (permutationSelections[index].Selected == selected)
            return;

        permutationSelections[index].Selected = selected;

        if (string.Equals(
                lastAutomaticSelectionMethod,
                "Published OofA 24",
                StringComparison.Ordinal))
        {
            lastPublishedOofaValidationPassed = false;
            lastPublishedOofaValidationMessage = "The published OofA 24 checkbox selection was manually modified. " +
                "Execution still follows published row order for the remaining published rows, " +
                "but the checked set is no longer the validated 24-run OofA design. " +
                "Click Select Published OofA 24 again to restore it.";
        }

        MarkRunnerDirty();
    }

    private List<List<ObjectiveDefinition>> BuildSelectedPermutations(
        List<ObjectiveDefinition> objectives)
    {
        List<List<ObjectiveDefinition>> generated =
            ObjectivePermutationGenerator.Generate(objectives);

        SynchronisePermutationSelections(generated, false);

        if (!useSelectedPermutations)
            return generated;

        var selectedCodes = new HashSet<string>(
            permutationSelections
                .Where(item => item != null && item.Selected)
                .Select(item => item.Code),
            StringComparer.Ordinal);

        // Inspector keeps the published OofA design fixed row order
        if (string.Equals(
                lastAutomaticSelectionMethod,
                "Published OofA 24",
                StringComparison.Ordinal) &&
            lastPublishedOofaSelectedPermutationCodes != null &&
            lastPublishedOofaSelectedPermutationCodes.Count > 0)
        {
            var generatedByCode = generated
                .GroupBy(permutation => GetPermutationCode(permutation), StringComparer.Ordinal)
                .ToDictionary(
                    group => group.Key,
                    group => group.First(),
                    StringComparer.Ordinal);

            var ordered = new List<List<ObjectiveDefinition>>(selectedCodes.Count);
            var remainingSelectedCodes = new HashSet<string>(
                selectedCodes,
                StringComparer.Ordinal);

            foreach (string code in lastPublishedOofaSelectedPermutationCodes)
            {
                if (!remainingSelectedCodes.Contains(code))
                    continue;

                if (!generatedByCode.TryGetValue(code, out List<ObjectiveDefinition> permutation))
                    continue;

                ordered.Add(permutation);
                remainingSelectedCodes.Remove(code);
            }

            // manually added extra checked permutations in ui
            if (remainingSelectedCodes.Count > 0)
            {
                foreach (List<ObjectiveDefinition> permutation in generated)
                {
                    string code = GetPermutationCode(permutation);
                    if (remainingSelectedCodes.Remove(code))
                        ordered.Add(permutation);
                }
            }

            return ordered;
        }

        return generated
            .Where(permutation => selectedCodes.Contains(GetPermutationCode(permutation)))
            .ToList();
    }

    private void SynchronisePermutationSelections(
        IReadOnlyCollection<List<ObjectiveDefinition>> generated,
        bool selectNewEntries)
    {
        if (permutationSelections == null)
            permutationSelections = new List<PermutationSelection>();

        Dictionary<string, bool> previous = permutationSelections
            .Where(item => item != null && !string.IsNullOrWhiteSpace(item.Code))
            .GroupBy(item => item.Code)
            .ToDictionary(group => group.Key, group => group.First().Selected);

        permutationSelections = generated
            .Select(permutation =>
            {
                string code = GetPermutationCode(permutation);
                return new PermutationSelection
                {
                    Code = code,
                    Selected = previous.TryGetValue(code, out bool selected)
                        ? selected
                        : selectNewEntries
                };
            })
            .OrderBy(item => item.Code, StringComparer.Ordinal)
            .ToList();
    }

    private void EnsurePermutationSelectionsExist()
    {
        if (permutationSelections == null || permutationSelections.Count == 0)
            RefreshPermutationSelections();
    }

    private void PruneLastAutomaticSelections()
    {
        var availableCodes = new HashSet<string>(
            permutationSelections
                .Where(item => item != null && !string.IsNullOrWhiteSpace(item.Code))
                .Select(item => item.Code),
            StringComparer.Ordinal);

        if (lastRandomlySelectedPermutationCodes != null)
        {
            lastRandomlySelectedPermutationCodes = lastRandomlySelectedPermutationCodes
                .Where(code => !string.IsNullOrWhiteSpace(code) && availableCodes.Contains(code))
                .Distinct(StringComparer.Ordinal)
                .OrderBy(code => code, StringComparer.Ordinal)
                .ToList();
        }

        if (lastBalancedSelectedPermutationCodes != null)
        {
            lastBalancedSelectedPermutationCodes = lastBalancedSelectedPermutationCodes
                .Where(code => !string.IsNullOrWhiteSpace(code) && availableCodes.Contains(code))
                .Distinct(StringComparer.Ordinal)
                .OrderBy(code => code, StringComparer.Ordinal)
                .ToList();
        }

        if (lastPublishedOofaSelectedPermutationCodes != null)
        {
            // Keep the published row order intact when pruning stale codes
            lastPublishedOofaSelectedPermutationCodes = lastPublishedOofaSelectedPermutationCodes
                .Where(code => !string.IsNullOrWhiteSpace(code) && availableCodes.Contains(code))
                .Distinct(StringComparer.Ordinal)
                .ToList();

            if (lastPublishedOofaSelectedPermutationCodes.Count != 24)
            {
                lastPublishedOofaValidationPassed = false;
                if (lastPublishedOofaSelectedPermutationCodes.Count > 0)
                {
                    lastPublishedOofaValidationMessage = "The configured objective/permutation list changed; " +
                        "reselect the published OofA 24 design.";
                }
            }
        }
    }

    private static string GetPermutationCode(
        IEnumerable<ObjectiveDefinition> permutation)
    {
        return string.Concat(permutation.Select(objective => objective.Code));
    }

    private void MarkRunnerDirty()
    {
#if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(this);
        if (gameObject.scene.IsValid())
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
#endif
    }

    private bool ValidateReferences()
    {
        return ResolveReferences(true);
    }

    private bool ValidateConfiguration()
    {
        if (!ValidateReferences())
            return false;

        PrepareConfigurationFromInspector();
        return true;
    }

    private List<ObjectiveDefinition> GetConfiguredObjectives()
    {
        BalancerConfiguration config = Config;

        if (config == null)
        {
            Debug.LogError("[Experiment] No BalancerConfiguration could be resolved.");
            return new List<ObjectiveDefinition>();
        }

        if (config.balancerConfigObjectiveItemGroupData == null)
        {
            Debug.LogError("[Experiment] The configuration has no objective groups.");
            return new List<ObjectiveDefinition>();
        }

        List<BalancerConfigObjectiveData> configuredItems =
            config.balancerConfigObjectiveItemGroupData
                .Where(group => group != null)
                .SelectMany(group =>
                    group.balancerConfigObjectiveItemData ??
                    Enumerable.Empty<BalancerConfigObjectiveData>())
                .Where(item => item != null)
                .ToList();

        if (configuredItems.Count == 0)
        {
            Debug.LogError("[Experiment] No objective items exist in the configuration.");
            return new List<ObjectiveDefinition>();
        }

        foreach (BalancerConfigObjectiveData item in configuredItems)
        {
            Debug.Log($"[Experiment] Objective found: " +
                $"Variable='{item.objectiveVariableName}', " +
                $"PermutationId='{item.permutationId}', " +
                $"Enabled={item.enabled}");
        }

        return configuredItems
            .Where(item =>
                !string.IsNullOrWhiteSpace(item.objectiveVariableName) &&
                !string.IsNullOrWhiteSpace(item.permutationId))
            .Select(item => new ObjectiveDefinition
            {
                Code = SanitiseCode(item.permutationId),
                VariableName = item.objectiveVariableName
            })
            .Where(item =>
                !string.IsNullOrWhiteSpace(item.Code) &&
                !string.IsNullOrWhiteSpace(item.VariableName))
            .GroupBy(
                item => item.VariableName,
                StringComparer.Ordinal)
            .Select(group => group.First())
            .ToList();
    }

    private IEnumerator DeferAction(Action action)
    {
        yield return null;
        yield return null;

        if (IsRunning)
            action?.Invoke();
    }

    private void StartDeferred(Action action)
    {
        StartCoroutine(DeferAction(action));
    }

    private void StartPermutation()
    {
        if (permutationIndex >= permutations.Count)
        {
            FinishExperiment();
            return;
        }

        List<ObjectiveDefinition> permutation = permutations[permutationIndex];
        activePermutationCode = string.Concat(permutation.Select(objective => objective.Code));
        string prefix = GetDatabasePrefix();
        activeBalancingDatabase = $"{prefix}_{activePermutationCode}_Balancing";
        activeSuccessDatabase = activeBalancingDatabase + "_Successes";

        attemptIndex = 0;
        successfulCandidateCount = 0;
        consecutiveFailureCount = 0;
        successfulCandidateGenes.Clear();
        stage = AutomationStage.Balancing;
        currentDatabase = activeBalancingDatabase;
        MarkProgress($"Starting permutation {activePermutationCode} " +
            $"({permutationIndex + 1}/{permutations.Count}).");
        SaveCheckpoint();

        StartBalancingCandidate();
    }

    private void StartBalancingCandidate()
    {
        List<ObjectiveDefinition> permutation = permutations[permutationIndex];
        List<string> variableOrder = permutation.Select(objective => objective.VariableName).ToList();

        int attemptNumber = attemptIndex + 1;

        activeResult = new SequentialExperimentResult
        {
            ExperimentId = Guid.NewGuid().ToString("N"),
            PermutationIndex = permutationIndex + 1,
            PermutationId = activePermutationCode,
            ObjectiveOrder = string.Join(" -> ",
                permutation.Select(objective => objective.Code)),

            CandidateIndex = 0,
            AttemptIndex = attemptNumber,
            StartedUtc = DateTime.UtcNow
        };

        ConfigureForSequentialAutomation(
            activeBalancingDatabase,
            activeSuccessDatabase,
            arithmeticAggregationValue,
            false);

        currentDatabase = activeBalancingDatabase;
        MarkProgress($"Balancing {activePermutationCode}: attempt {attemptNumber}/{Mathf.Max(1, Config.MaxCandidates)}, " +
            $"successful candidates {successfulCandidateCount}/{CandidatesPerPermutation}.");
        SaveCheckpoint();

        balancer.ConfigureAutomationBalancingDatabase(
            activeBalancingDatabase,
            attemptNumber,
            attemptIndex == 0);

        balancer.BeginSequentialBalance(variableOrder);
    }

    private void HandleBalanceCompleted(SequentialBalanceResult balance)
    {
        if (!IsRunning ||
            stage != AutomationStage.Balancing ||
            activeResult == null)
        {
            return;
        }

        int completedAttemptNumber = attemptIndex + 1;

        Debug.Log("[Experiment Debug] Completion received: attempt=" +
            completedAttemptNumber +
            ", balanced=" +
            balance.Balanced +
            ", forceAttemptTwo=" +
            forceAttemptTwoFailure +
            ", forceAll=" +
            forceAllAttemptsFailure +
            ".");

        // Apply any validation override before copying the result into the activeResult or storing candidate genes
        if (balance.Balanced)
        {
            bool forceThisAttemptToFail =
                forceAllAttemptsFailure ||
                (forceAttemptTwoFailure &&
                 completedAttemptNumber == 2);

            if (forceThisAttemptToFail)
            {
                string forcedReason = forceAllAttemptsFailure
                    ? "Forced failure of all attempts for validation."
                    : "Forced failure of attempt 2 for validation.";

                Debug.LogWarning(
                    "[Experiment Debug] Converting attempt " +
                    completedAttemptNumber +
                    " from SUCCESS to FAILURE.");

                Dictionary<string, int> objectiveGenerations =
                    balance.ObjectiveGenerations == null
                        ? new Dictionary<string, int>()
                        : new Dictionary<string, int>(
                            balance.ObjectiveGenerations);

                balance = SequentialBalanceResult.Failure(
                    balance.TotalGenerations,
                    balance.ElapsedSeconds,
                    objectiveGenerations,
                    forcedReason);
            }
        }

        // Copy the final outcome after any forced override
        activeResult.Balanced = balance.Balanced;
        activeResult.TotalGenerations = balance.TotalGenerations;
        activeResult.BalancingEvaluationScore = balance.EvaluationScore;
        activeResult.BalancingSeconds = balance.ElapsedSeconds;
        activeResult.FailureReason = balance.FailureReason;

        activeResult.CandidateGenesJson =
            balance.Balanced &&
            balance.CandidateGenes != null
                ? SequentialExperimentResult.SerializeGenes(
                    balance.CandidateGenes)
                : null;

        Dictionary<string, int> generationCounts =
            balance.ObjectiveGenerations == null
                ? new Dictionary<string, int>()
                : balance.ObjectiveGenerations.ToDictionary(
                    pair => pair.Key,
                    pair => pair.Value);

        activeResult.ObjectiveGenerationCountsJson =
            SequentialExperimentResult.SerializeGenerationCounts(
                generationCounts);

        activeResult.CompletedUtc = DateTime.UtcNow;

        attemptIndex++;

        if (balance.Balanced)
        {
            successfulCandidateCount++;
            consecutiveFailureCount = 0;
            activeResult.CandidateIndex = successfulCandidateCount;

            if (balance.CandidateGenes == null ||
                balance.CandidateGenes.Length == 0)
            {
                throw new InvalidOperationException("A balanced candidate completed without a gene vector.");
            }

            successfulCandidateGenes.Add(
                balance.CandidateGenes.ToArray());

            Debug.Log("[Experiment Validation] Stored attempt " + attemptIndex +
                " as testing candidate " + successfulCandidateCount + ".");

            MarkProgress("Balanced candidate " + successfulCandidateCount +
                "/" + CandidatesPerPermutation +
                " for " + activePermutationCode +
                ". Attempts: " + attemptIndex +
                "/" + Mathf.Max(1, Config.MaxCandidates) +
                ".");
        }
        else
        {
            consecutiveFailureCount++;
            activeResult.CandidateIndex = 0;
            activeResult.CandidateGenesJson = null;

            Debug.LogWarning("[Experiment Validation] Discarded attempt " + attemptIndex +
                ". Successful candidates remain " + successfulCandidateCount +
                "/" + CandidatesPerPermutation +
                ". Reason: " + balance.FailureReason);

            MarkProgress("Attempt " + attemptIndex +
                " failed for " + activePermutationCode +
                ". Consecutive failures: " + consecutiveFailureCount +
                "/" + Mathf.Max(1, Config.ConcurrentFailedCandidates) + ".");
        }

        results.Add(activeResult);
        activeResult = null;
        retryCount = 0;
        SaveCheckpoint();

        if (successfulCandidateCount >=
            CandidatesPerPermutation)
        {
            StartTestingOrSkipPermutation("Generated " + successfulCandidateCount + " successful candidates.");
            return;
        }

        if (attemptIndex >=
            Mathf.Max(1, Config.MaxCandidates))
        {
            StartTestingOrSkipPermutation("Reached maximum attempts (" + Config.MaxCandidates +
                ") with " + successfulCandidateCount + " successful candidates.");
            return;
        }

        if (consecutiveFailureCount >=
            Mathf.Max(
                1,
                Config.ConcurrentFailedCandidates))
        {
            StartTestingOrSkipPermutation("Reached consecutive failure limit (" + Config.ConcurrentFailedCandidates +
                ") with " + successfulCandidateCount + " successful candidates.");
            return;
        }

        StartDeferred(StartBalancingCandidate);
    }

    private void StartTestingOrSkipPermutation(string reason)
    {
        Debug.Log($"[Experiment] {activePermutationCode}: {reason}");

        if (successfulCandidateCount > 0)
        {
            StartDeferred(() => StartTestingPass(AutomationStage.TestingArithmetic));
            return;
        }

        MarkProgress($"No successful candidates were generated for {activePermutationCode}; testing skipped.");

        foreach (SequentialExperimentResult result in results.Where(
            result => result.PermutationIndex == permutationIndex + 1))
        {
            SequentialExperimentRepository.InsertSummary(
                activeBalancingDatabase,
                result);
        }

        permutationIndex++;
        SaveCheckpoint();
        StartDeferred(StartPermutation);
    }

    private void StartTestingPass(AutomationStage testingStage)
    {
        // Arithmetic and grouped MaxMin are both deterministic transforms of
        // the same objective snapshot. Run each candidate/repeat once and write
        // both scores, rather than launching a second stochastic simulation.
        stage = AutomationStage.TestingArithmetic;

        string arithmeticDatabase = $"{GetDatabasePrefix()}_{activePermutationCode}_Testing_Arithmetic";
        string maxMinDatabase = $"{GetDatabasePrefix()}_{activePermutationCode}_Testing_MaxMin";

        ConfigureForSequentialAutomation(
            arithmeticDatabase,
            activeSuccessDatabase,
            arithmeticAggregationValue,
            true);

        currentDatabase = arithmeticDatabase;
        retryCount = 0;

        MarkProgress($"Testing {activePermutationCode} once and calculating " +
            $"Arithmetic plus MaxMin from each shared snapshot; " +
            $"source {activeSuccessDatabase}.");

        SaveCheckpoint();

        List<int> successfulAttemptIndices = results
            .Where(result =>
                result.PermutationIndex == permutationIndex + 1 &&
                result.Balanced)
            .OrderBy(result => result.CandidateIndex)
            .Select(result => result.AttemptIndex)
            .ToList();

        if (successfulCandidateGenes.Count != successfulAttemptIndices.Count)
            throw new InvalidOperationException($"Successful candidate gene count ({successfulCandidateGenes.Count}) " +
                $"does not match successful attempt count ({successfulAttemptIndices.Count}).");

        balancer.BeginAutomatedDualTesting(
            arithmeticDatabase,
            maxMinDatabase,
            activeSuccessDatabase,
            successfulAttemptIndices,
            successfulCandidateGenes);
    }

    private void HandleSequentialGenerationProgress(
        int objectiveIndex,
        int objectiveGeneration,
        int totalGeneration)
    {
        if (!IsRunning || stage != AutomationStage.Balancing)
            return;

        MarkProgress($"Balancing {activePermutationCode}: objective {objectiveIndex + 1}, " +
            $"objective generation {objectiveGeneration}, " +
            $"total generation {totalGeneration}.");
    }

    private void HandleTestingBatchProgress(
        int testingCandidateIndex,
        int completedBatch,
        int totalBatches)
    {
        if (!IsRunning || stage != AutomationStage.TestingArithmetic)
            return;

        MarkProgress(
            $"Testing {activePermutationCode}: candidate {testingCandidateIndex}, " +
            $"batch {completedBatch}/{totalBatches}.");
    }

    private void HandleTestingCandidateScoresCompleted(
        int testingCandidateIndex,
        float arithmeticSuccessRate,
        float maxMinSuccessRate)
    {
        if (!IsRunning || stage != AutomationStage.TestingArithmetic)
            return;

        List<SequentialExperimentResult> balancedCandidates = results
            .Where(result =>
                result.PermutationIndex == permutationIndex + 1 &&
                result.Balanced)
            .OrderBy(result => result.CandidateIndex)
            .ToList();

        int resultIndex = testingCandidateIndex - 1;
        if (resultIndex < 0 || resultIndex >= balancedCandidates.Count)
        {
            Debug.LogWarning($"[Experiment] Testing candidate {testingCandidateIndex} has no matching " +
                $"balanced result for {activePermutationCode}.");
            return;
        }

        balancedCandidates[resultIndex].ArithmeticSuccessRate =
            arithmeticSuccessRate;
        balancedCandidates[resultIndex].MaxMinSuccessRate =
            maxMinSuccessRate;

        MarkProgress($"Paired testing candidate {testingCandidateIndex} for " +
            $"{activePermutationCode}: Arithmetic " +
            $"{arithmeticSuccessRate * 100f:0.##}%, MaxMin " +
            $"{maxMinSuccessRate * 100f:0.##}%.");

        SaveCheckpoint();
    }

    private void HandleTestingPassCompleted()
    {
        if (!IsRunning || stage != AutomationStage.TestingArithmetic)
            return;

        foreach (SequentialExperimentResult result in results.Where(
            result => result.PermutationIndex == permutationIndex + 1))
        {
            SequentialExperimentRepository.InsertSummary(
                activeBalancingDatabase,
                result);
        }

        MarkProgress($"Paired Arithmetic and MaxMin testing completed for " + $"{activePermutationCode}.");

        permutationIndex++;
        attemptIndex = 0;
        successfulCandidateCount = 0;
        consecutiveFailureCount = 0;
        SaveCheckpoint();
        StartDeferred(StartPermutation);
    }

    private void FinishExperiment()
    {
        stage = AutomationStage.Complete;
        IsRunning = false;
        currentDatabase = string.Empty;
        MarkProgress("Automation completed.");
        string database = GetDatabasePrefix();

        string arithmeticCsv = SequentialExperimentRepository.ExportMatrix(
            database,
            results,
            "Arithmetic",
            result => result.ArithmeticSuccessRate);

        string maxMinCsv = SequentialExperimentRepository.ExportMatrix(
            database,
            results,
            "MaxMin",
            result => result.MaxMinSuccessRate);

        Debug.Log($"[Experiment] Complete. Arithmetic CSV: {arithmeticCsv} | " +
            $"MaxMin CSV: {maxMinCsv}");

        DeleteCheckpoint();
    }

    public void PauseExperiment()
    {
        if (!IsRunning || IsPaused)
            return;

        stageBeforePause = stage;
        stage = AutomationStage.Paused;
        Time.timeScale = 0f;
        SetStatus("Automation paused. Current unit will be restarted when resumed.");
        SaveCheckpoint(stageBeforePause);
    }

    public void ResumeExperiment()
    {
        if (!IsPaused)
            return;

        Time.timeScale = 1f;
        stage = stageBeforePause;
        MarkProgress("Automation resumed; restarting current stage.");
        RestartCurrentUnit();
    }

    public void StopAndSave()
    {
        if (!IsRunning)
            return;

        SaveCheckpoint(IsPaused ? stageBeforePause : stage);
        IsRunning = false;
        stage = AutomationStage.Idle;
        Time.timeScale = 1f;
        SetStatus("Automation stopped. A recovery checkpoint was saved.");
    }

    public void RetryCurrentStage()
    {
        if (!IsRunning)
            return;

        Time.timeScale = 1f;
        MarkProgress($"Retrying {stage} for {activePermutationCode}.");
        RestartCurrentUnit();
    }

    public bool ResumeFromCheckpoint()
    {
        if (IsRunning || !ValidateConfiguration() || !File.Exists(CheckpointPath))
            return false;

        AutomationCheckpoint checkpoint;
        try
        {
            checkpoint = JsonUtility.FromJson<AutomationCheckpoint>(
                File.ReadAllText(CheckpointPath));
        }
        catch (Exception exception)
        {
            Debug.LogError($"[Experiment] Could not read checkpoint: {exception.Message}");
            return false;
        }

        List<ObjectiveDefinition> objectives = GetConfiguredObjectives();
        permutations = BuildSelectedPermutations(objectives);
        if (checkpoint.PermutationIndex < 0 || checkpoint.PermutationIndex >= permutations.Count)
        {
            Debug.LogError("[Experiment] Checkpoint permutation is no longer valid for this configuration.");
            return false;
        }

        results.Clear();
        if (checkpoint.Results != null)
            results.AddRange(checkpoint.Results);

        experimentRunId = checkpoint.ExperimentRunId;
        stage = checkpoint.Stage == AutomationStage.Paused
            ? AutomationStage.Balancing
            : checkpoint.Stage;
        permutationIndex = checkpoint.PermutationIndex;
        attemptIndex = checkpoint.AttemptIndex;
        successfulCandidateCount = checkpoint.SuccessfulCandidateCount;
        consecutiveFailureCount = checkpoint.ConsecutiveFailureCount;
        activePermutationCode = checkpoint.ActivePermutationCode;
        activeBalancingDatabase = checkpoint.ActiveBalancingDatabase;
        activeSuccessDatabase = checkpoint.ActiveSuccessDatabase;
        retryCount = checkpoint.RetryCount;
        IsRunning = true;
        Time.timeScale = 1f;

        MarkProgress($"Recovered checkpoint at {stage}, permutation {activePermutationCode}.");
        RestartCurrentUnit();
        return true;
    }

    public void ClearCheckpoint()
    {
        DeleteCheckpoint();
        SetStatus("Recovery checkpoint cleared.");
    }

    private void RestartCurrentUnit()
    {
        switch (stage)
        {
            case AutomationStage.Balancing:
                if (string.IsNullOrWhiteSpace(activePermutationCode))
                {
                    StartPermutation();
                    return;
                }

                StartBalancingCandidate();
                break;

            case AutomationStage.TestingArithmetic:
                StartTestingPass(AutomationStage.TestingArithmetic);
                break;

            case AutomationStage.TestingMaxMin:
                StartTestingPass(AutomationStage.TestingArithmetic);
                break;

            default:
                Debug.LogWarning($"[Experiment] Stage {stage} cannot be restarted.");
                break;
        }
    }

    private void MarkProgress(string message)
    {
        lastProgressRealtime = Time.realtimeSinceStartup;
        SetStatus(message);
    }

    private void SetStatus(string message)
    {
        lastStatusMessage = message;
        Debug.Log($"[Experiment] {message}");
    }

    private string CheckpointPath
    {
        get
        {
            string prefix = SanitiseCode(GetDatabasePrefix());

            if (string.IsNullOrWhiteSpace(prefix))
                prefix = "GameConfig";

            return Path.Combine(
                Application.persistentDataPath,
                $"SequentialAutomation_{prefix}.json");
        }
    }

    private void SaveCheckpoint(AutomationStage? stageOverride = null)
    {
        if (!saveCheckpoint || !IsRunning)
            return;

        var checkpoint = new AutomationCheckpoint
        {
            ExperimentRunId = experimentRunId,
            Stage = stageOverride ?? stage,
            PermutationIndex = permutationIndex,
            AttemptIndex = attemptIndex,
            SuccessfulCandidateCount = successfulCandidateCount,
            ConsecutiveFailureCount = consecutiveFailureCount,
            ActivePermutationCode = activePermutationCode,
            ActiveBalancingDatabase = activeBalancingDatabase,
            ActiveSuccessDatabase = activeSuccessDatabase,
            RetryCount = retryCount,
            Results = new List<SequentialExperimentResult>(results)
        };

        try
        {
            File.WriteAllText(CheckpointPath, JsonUtility.ToJson(checkpoint, true));
        }
        catch (Exception exception)
        {
            Debug.LogError($"[Experiment] Could not save checkpoint: {exception.Message}");
        }
    }

    private void DeleteCheckpoint()
    {
        try
        {
            if (File.Exists(CheckpointPath))
                File.Delete(CheckpointPath);
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"[Experiment] Could not delete checkpoint: {exception.Message}");
        }
    }

    private string GetDatabasePrefix()
    {
        if (!string.IsNullOrWhiteSpace(databaseNamePrefix))
            return databaseNamePrefix.Trim().TrimEnd('_');

        GA_Balancer resolvedBalancer = ResolveBalancer();
        BalancerConfiguration configuration =
            resolvedBalancer != null
                ? resolvedBalancer.balancerConfiguration
                : null;

        if (configuration == null &&
            resolvedBalancer != null &&
            automationModeManager != null)
        {
            configuration =
                automationModeManager.balancerConfiguration;
        }

        string configuredName = configuration != null
            ? configuration.DatabaseName
            : null;

        return string.IsNullOrWhiteSpace(configuredName)
            ? "GameConfig"
            : configuredName.Trim().TrimEnd('_');
    }

    private static string SanitiseCode(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return string.Empty;

        return new string(value.Trim().ToUpperInvariant()
            .Where(char.IsLetterOrDigit)
            .ToArray());
    }
}