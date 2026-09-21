using GameBalancer.Framework;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using Newtonsoft.Json.Linq;
using System.Collections;
using System.Threading.Tasks;

public static class TaskExtensions
{
    public static IEnumerator AsCoroutine(this Task task)
    {
        while (!task.IsCompleted)
            yield return null;

        if (task.IsFaulted)
            Debug.LogException(task.Exception);
    }
}
public class GA_Balancer : MonoBehaviour
{
    [Header("GeneticAlgorithm")]
    public int ga_PopulationSize = 200;
    public float ga_MutationRate = 0.01f;
    public int ga_Elitism = 5;

    private GeneticAlgorithm<float> ga;
    private System.Random random = new System.Random();

    [Header("Settings")]
    [SerializeField]
    public const int runAmount = 2;
    public int iterationAmount;
    public float percentageSucessRate;

    [Header("WatchValues")]
    public int runCounter = 0;
    public int iterationCounter = 0;
    public bool[] runSuccessRate = new bool[runAmount];
    public BalancerManager balancerManager;
    public BalancerConfiguration balancerConfiguration;
    public JsonManager jsonManager;

    public List<EndTimer> timer = new List<EndTimer>();
    public int counter;
    public List<GameObject> environments;

    public bool _triggerNewGeneration = false;
    public bool gatherResults = false;

    public DateTime startTime;
    public DateTime endTime;

    public int isSingleObjective;
    private bool isPareto;
    private StreamWriter logWriter;
    public bool IsPareto => isPareto;

    public int TotalExperimentGenerations { get; private set; }
    public int CurrentObjectiveGenerations { get; private set; }
    public bool IsSequentialExperimentActive => sequentialExperimentActive;
    public bool IsExternalSequentialTestActive => externalSequentialTestActive;

    public event Action<SequentialBalanceResult> SequentialBalanceCompleted;
    public event Action<int, int, int> SequentialGenerationProgress;
    public event Action<int, float> AutomatedTestingCandidateCompleted;
    public event Action<int, float, float> AutomatedTestingCandidateScoresCompleted;
    public event Action<int, int, int> AutomatedTestingBatchProgress;
    public event Action AutomatedTestingCompleted;

    private bool automatedTestingActive;
    private readonly List<int> automatedTestingSourceAttemptIndices = new();
    private readonly List<float[]> automatedTestingCandidateGenes = new();
    private string automatedArithmeticTestingDatabase;
    private string automatedMaxMinTestingDatabase;
    private bool IsDualAutomatedTesting =>
        automatedTestingActive &&
        !string.IsNullOrWhiteSpace(automatedArithmeticTestingDatabase) &&
        !string.IsNullOrWhiteSpace(automatedMaxMinTestingDatabase);

    public bool IsAutomatedTestingActive => automatedTestingActive;
    public int CurrentAutomatedTestingIndex => runManager == null ? 0 : runManager.testRun;
    public int TotalAutomatedTestingItems => GetTestingItemCount();
    private readonly Dictionary<string, int> objectiveGenerationCounts = new();
    private bool sequentialExperimentActive;
    private bool externalSequentialTestActive;

    private int sequentialOperationEpoch;
    private bool sequentialCompletionInProgress;

    public bool IsManualRunActive { get; private set; }
    public enum SimulationState
    {
        Idle,
        Evaluating,
        WaitingForCompletion,
        PreparingNextRun,
        ReadyToFinalize
    }

    public SimulationState currentState = SimulationState.Idle;

    public List<bool> success;
    public List<bool> completed;
    public List<bool> finishedCalculations;
    public ModeManager modeManager;
    public bool autoPlay;
    private float evaluationScore;
    public float elapsedTimePerRun = 0f;

    public int totalTestRuns = 10;
    private int totalCandidates;
    private int generations;
    RunManager runManager;

    float totalSQLElemets = 0;
    float totalSuccessEvaluationScore = 0;
    float totalArithmeticSuccessEvaluationScore = 0;
    float totalMaxMinSuccessEvaluationScore = 0;
    int testingRuns = 0;

    // Manual testing can evaluate multiple aggregation methods from the same objectiveS
    private readonly Dictionary<string, float> manualTestingSuccessByAggregation =
        new Dictionary<string, float>(StringComparer.Ordinal);

    private readonly List<ManualTestingAggregationResult> manualTestingCsvResults =
        new List<ManualTestingAggregationResult>();

    public struct EndTimer
    {
        float minutes;
        float seconds;
        float milliseconds;

        public EndTimer(float minutes, float seconds, float milliseconds) : this()
        {
            this.minutes = minutes;
            this.seconds = seconds;
            this.milliseconds = milliseconds;
        }
    }

    private int GetTestingBatchCount()
    {
        if (balancerConfiguration == null)
            throw new InvalidOperationException(
                "Cannot calculate testing batches without a BalancerConfiguration.");

        int requestedRows = Mathf.Max(1, balancerConfiguration.TestingMaxReruns);
        int rowsPerBatch =
            environments != null && environments.Count > 0
                ? environments.Count
                : Mathf.Max(1, balancerConfiguration.MaxRunCount);

        if (requestedRows % rowsPerBatch != 0)
        {
            throw new InvalidOperationException(
                $"TestingMaxReruns ({requestedRows}) must be divisible by the active " +
                $"environment count ({rowsPerBatch}) so every testing table receives " +
                "exactly the requested number of rows.");
        }

        if (balancerConfiguration.MaxRunCount != rowsPerBatch)
        {
            Debug.LogWarning(
                $"[Testing] MaxRunCount is {balancerConfiguration.MaxRunCount}, but " +
                $"there are {rowsPerBatch} active environments. Testing row counts " +
                "are based on the actual environment count.");
        }

        return requestedRows / rowsPerBatch;
    }

    void Awake()
    {
        startTime = DateTime.Now;

        if (modeManager == null)
        {
            modeManager = GetComponent<ModeManager>();
        }

        if (TryBeginManualRun())
            return;

        runManager = RunManager.GetInstance();
        balancerConfiguration = modeManager != null
            ? modeManager.balancerConfiguration
            : null;

        if (balancerConfiguration == null)
        {
            Debug.LogError("GA_Balancer could not obtain ModeManager's runtime BalancerConfiguration.");
            enabled = false;
            return;
        }

        RunManager.balancerConfiguration = balancerConfiguration;
        RunManager.modeManager = modeManager;
        autoPlay = balancerConfiguration.AutoRun;
        totalTestRuns = balancerConfiguration.RepeatEntireTest;
        totalCandidates = balancerConfiguration.GenerateXCandidates;
        generations = balancerConfiguration.ignoreConcurrentRuns
            ? balancerConfiguration.MaxGenerations
            : balancerConfiguration.MaxGenerations / Mathf.RoundToInt(balancerConfiguration.CompleteXSuccessfulRuns);

        balancerManager.CacheInitialSceneValues();
        //isSingleObjective = balancerConfiguration.BalancingMode.Contains("Single-Objective");

        if (balancerConfiguration.BalancingMode.Contains("Single-Objective"))
            isSingleObjective = 0;
        else if (balancerConfiguration.BalancingMode.Contains("Multi-Objective"))
            isSingleObjective = 1;
        else if (balancerConfiguration.BalancingMode.Contains("Sequence-Objective"))
            isSingleObjective = 2;

        isPareto = balancerConfiguration.MultiObjectiveMode.Contains("Pareto");

        // Initialize success tracking lists
        success.AddRange(Enumerable.Repeat(false, environments.Count));
        completed.AddRange(Enumerable.Repeat(false, environments.Count));
        finishedCalculations.AddRange(Enumerable.Repeat(false, environments.Count));

        if (modeManager.balancingMode == ModeManager.BalancingMode.TESTING)
        {
            testingRuns = GetTestingBatchCount();

            if (SequentialTestingRepairRunner.ExplicitRepairLaunchRequested)
            {
                try
                {
                    int mappingCount = PrepareAutomatedTestingGeneMappings();
                    Debug.Log(
                        $"[Testing Repair] Prepared {mappingCount} gene mapping(s) " +
                        "before repair validation.");
                }
                catch (Exception exception)
                {
                    Debug.LogError(
                        $"[Testing Repair] Could not prepare gene mappings: {exception}");
                }
            }
        }
        else if (modeManager.balancingMode == ModeManager.BalancingMode.BALANCING)
        {
            ga = new GeneticAlgorithm<float>(
                ga_PopulationSize,
                balancerConfiguration.totalBalancingObjectives,
                random,
                balancerManager.GetRandomValue,
                ga_Elitism,
                this,
                ga_MutationRate
            );

            ga.repeatRunMax = balancerConfiguration.MaxRunCount;

            if (isSingleObjective == 0)
            {
                // Single-objective: all objectives enabled
                balancerConfiguration.balancerConfigObjectiveItemGroupData
                    .SelectMany(item => item.balancerConfigObjectiveItemData)
                    .ToList()
                    .ForEach(data => data.enabled = true);

                ga.EnableObjectiveItems();
            }
            else if (isSingleObjective == 1)
            {
                // Multi-Objective: let GA decide which one to enable first
                ga.EnableObjectiveItems();
            }
            else if (isSingleObjective == 2)
            {
                // Sequence-Objective: let GA decide which one to enable first
                ga.EnableObjectiveItems();
            }
        }

        string logPath = Path.Combine(Application.persistentDataPath, balancerConfiguration.DatabaseNameGenerated + ".txt");
        Debug.Log(logPath);
        logWriter = new StreamWriter(logPath, append: true);
        logWriter.AutoFlush = true;
        Application.logMessageReceived += HandleLogs;

        totalTestRuns--;
        totalCandidates--;
    }

    private bool TryBeginManualRun()
    {
        ManualBalanceRunRequest request =
            ManualBalanceSessionStore.LoadRequest();

        if (request == null ||
            !request.Active ||
            !string.Equals(
                request.SceneName,
                SceneManager.GetActiveScene().name,
                StringComparison.Ordinal))
        {
            return false;
        }

        InitialiseManualRunDependencies();
        IsManualRunActive = true;
        currentState = SimulationState.Idle;
        elapsedTimePerRun = 0f;

        Debug.Log("[Manual Balance] GA/testing/sequential startup skipped.");
        return true;
    }

    private void InitialiseManualRunDependencies()
    {
        startTime = DateTime.Now;

        if (modeManager == null)
            modeManager = GetComponent<ModeManager>();

        if (balancerManager == null)
            balancerManager = GetComponent<BalancerManager>();

        if (modeManager != null)
            balancerConfiguration = modeManager.balancerConfiguration;

        if (success == null)
            success = new List<bool>();

        if (completed == null)
            completed = new List<bool>();

        if (finishedCalculations == null)
            finishedCalculations = new List<bool>();

        int environmentCount = environments?.Count ?? 0;

        success.Clear();
        completed.Clear();
        finishedCalculations.Clear();

        success.AddRange(
            Enumerable.Repeat(false, environmentCount));

        completed.AddRange(
            Enumerable.Repeat(false, environmentCount));

        finishedCalculations.AddRange(
            Enumerable.Repeat(false, environmentCount));
    }

    private bool logResourcesReleased;

    private void ReleaseLogResources()
    {
        if (logResourcesReleased)
            return;

        logResourcesReleased = true;
        Application.logMessageReceived -= HandleLogs;

        if (logWriter == null)
            return;

        try
        {
            logWriter.Flush();
            logWriter.Dispose();
        }
        catch (Exception exception)
        {
            Debug.LogWarning("[GA] Could not close the experiment log cleanly: " + exception.Message);
        }
        finally
        {
            logWriter = null;
        }
    }

    private void OnDestroy()
    {
        ReleaseLogResources();
    }

    private void OnApplicationQuit()
    {
        ReleaseLogResources();
    }

    private void HandleLogs(
        string logString,
        string stackTrace,
        LogType type)
    {
        if (logWriter == null || logResourcesReleased)
            return;

        try
        {
            logWriter.WriteLine(
                $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] " +
                $"[{type}] {logString}");

            if (type == LogType.Exception ||
                type == LogType.Error)
            {
                logWriter.WriteLine(stackTrace);
            }
        }
        catch (ObjectDisposedException)
        {
            logWriter = null;
        }
        catch (IOException exception)
        {
            Debug.LogWarning("[GA] Experiment log write failed: " + exception.Message);
            ReleaseLogResources();
        }
    }

    private IEnumerator DelayedTestingStart()
    {
        yield return null; // wait one frame

        ResetEnvironmentFlags();

        foreach (var env in environments)
        {
            var controller = env.GetComponent<ResettableEnvironment>();
            controller?.ResetEnvironment();
        }

        SetTestingValues();

        currentState = SimulationState.Evaluating;

        foreach (var env in environments)
        {
            var controller = env.GetComponent<ResettableEnvironment>();
            controller?.StartSimulation();
        }
    }
    void Start()
    {
        if (IsManualRunActive)
            return;

        if (SequentialBalancingExperimentRunner.ExplicitSequentialLaunchRequested ||
            SequentialTestingRepairRunner.ExplicitRepairLaunchRequested)
        {
            return;
        }

        if (modeManager.balancingMode == ModeManager.BalancingMode.BALANCING)
        {
            if (ga != null)
            {
                StartCoroutine(DelayedStart());
            }
            else
            {
                Debug.LogWarning("GA not yet assigned in Start(). Delaying first generation.");
            }
        }
        else if (modeManager.balancingMode == ModeManager.BalancingMode.TESTING)
        {
            StartCoroutine(DelayedInitialTestingStart());
        }
    }

    private IEnumerator DelayedInitialTestingStart()
    {
        // Let every components Start() complete before test 01 is prepared
        yield return null;

        if (modeManager == null ||
            modeManager.balancingMode != ModeManager.BalancingMode.TESTING)
        {
            yield break;
        }

        if (runManager == null)
            runManager = RunManager.GetInstance();

        if (runManager == null)
        {
            Debug.LogError("[Testing] Cannot start test 01 because RunManager is unavailable.");
            currentState = SimulationState.Idle;
            yield break;
        }

        runManager.testRun = 1;

        if (!automatedTestingActive)
            manualTestingCsvResults.Clear();

        RunManager.balancerConfiguration = balancerConfiguration;
        RunManager.modeManager = modeManager;

        // Create Candidate_01 in every manually selected aggregation database before simulation
        // Sequential automation initializes its own paired destinations in BeginAutomatedDualTesting()
        if (!automatedTestingActive)
        {
            InitialiseManualTestingTables();
        }
        else
        {
            Debug.Log($"[Testing] Initialising database/table for candidate {runManager.testRun:D2}: {balancerConfiguration.DatabaseNameGenerated}");
            runManager.InitTestingDatabase();
        }

        ResetEnvironmentFlags();

        foreach (var env in environments)
        {
            var controller = env.GetComponent<ResettableEnvironment>();
            controller?.ResetEnvironment();
        }

        SetTestingValues();

        currentState = SimulationState.Evaluating;

        foreach (var env in environments)
        {
            var controller = env.GetComponent<ResettableEnvironment>();
            controller?.StartSimulation();
        }
    }

    private IEnumerator DelayedStart()
    {
        yield return null;

        if (modeManager.balancingMode == ModeManager.BalancingMode.BALANCING)
        {
            if (runManager == null)
                runManager = RunManager.GetInstance();

            if (runManager == null)
            {
                Debug.LogError("[GA] Cannot start balancing because RunManager is unavailable.");
                currentState = SimulationState.Idle;
                yield break;
            }

            RunManager.balancerConfiguration = balancerConfiguration;
            RunManager.modeManager = modeManager;

            Debug.Log($"[GA] Initialising balancing database for run {runManager.run:D2}: " +
                $"{balancerConfiguration.DatabaseNameGenerated}");

            runManager.InitBalanacingDatabase();

            currentState = SimulationState.Evaluating;
            StartCoroutine(EvaluateEnvironmentsCoroutine(
                ga.initialDNA,
                shouldApplyDNA: true));
        }
    }


    void SetTestingValues()
    {
        int testingIndex = Mathf.Max(0, runManager.testRun - 1);

        // Automated testing must use the exact DNA produced by balancing
        if (automatedTestingActive && automatedTestingCandidateGenes.Count > 0)
        {
            if (testingIndex >= automatedTestingCandidateGenes.Count)
                throw new InvalidOperationException($"Testing index {testingIndex} exceeds the exact candidate gene list " +
                    $"({automatedTestingCandidateGenes.Count}).");

            ApplyAutomatedCandidateGenes(
                automatedTestingCandidateGenes[testingIndex],
                testingIndex);
            return;
        }

        // Manual testing/import continues to use the configurations populated in balancerConfigTestingItem
        TestingConfigurationApplicator.Apply(
            balancerConfiguration,
            balancerManager,
            testingIndex);
    }

    private List<string> GetManualTestingAggregationMethods()
    {
        var methods = new List<string>();

        if (balancerConfiguration?.TestingAggregationMethods != null)
        {
            methods.AddRange(
                balancerConfiguration.TestingAggregationMethods
                    .Where(method => !string.IsNullOrWhiteSpace(method))
                    .Distinct(StringComparer.Ordinal));
        }

        if (methods.Count == 0 &&
            !string.IsNullOrWhiteSpace(
                balancerConfiguration?.MultiObjectiveEvaluationMethod))
        {
            methods.Add(
                balancerConfiguration.MultiObjectiveEvaluationMethod);
        }

        return methods;
    }

    private static string GetAggregationDatabaseSuffix(string aggregationMethod)
    {
        if (string.IsNullOrWhiteSpace(aggregationMethod))
            return "Aggregation";

        string method = aggregationMethod.Trim();

        // values match the aggregation choices used by the Balancer UI
        if (method.StartsWith("Arithmetic Mean", StringComparison.Ordinal))
            return "Arithmetic";
        if (method.StartsWith("MaxMin", StringComparison.Ordinal))
            return "MaxMin";
        if (method.StartsWith("Geometric Mean", StringComparison.Ordinal))
            return "Geometric";
        if (method.StartsWith("Harmonic Mean", StringComparison.Ordinal))
            return "Harmonic";
        if (method.StartsWith("Minimum Value", StringComparison.Ordinal))
            return "Minimum";
        if (method.StartsWith("Root Mean Square", StringComparison.Ordinal))
            return "RMS";
        if (method.StartsWith("Softmax Scaling", StringComparison.Ordinal))
            return "Softmax";
        if (method.StartsWith("ThresholdBased EvaluationScore", StringComparison.Ordinal))
            return "Threshold";
        if (method.StartsWith("Median", StringComparison.Ordinal))
            return "Median";

        string cleaned = new string(method.Where(char.IsLetterOrDigit).ToArray());
        return string.IsNullOrWhiteSpace(cleaned) ? "Aggregation" : cleaned;
    }

    private string GetManualTestingDatabaseName(string aggregationMethod)
    {
        string baseName =
            !string.IsNullOrWhiteSpace(balancerConfiguration?.DatabaseName)
                ? balancerConfiguration.DatabaseName.Trim().TrimEnd('_')
                : "GameConfig";

        return $"{baseName}_Testing_{GetAggregationDatabaseSuffix(aggregationMethod)}";
    }

    private static string TryExtractSequentialPermutationCode(string sourceDatabase)
    {
        if (string.IsNullOrWhiteSpace(sourceDatabase))
            return null;

        string value = sourceDatabase.Trim();
        string[] knownSuffixes =
        {
            "_Balancing_Successes",
            "_Balancing"
        };

        foreach (string suffix in knownSuffixes)
        {
            if (!value.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                continue;

            string withoutSuffix = value.Substring(0, value.Length - suffix.Length);
            int separator = withoutSuffix.LastIndexOf('_');
            if (separator < 0 || separator >= withoutSuffix.Length - 1)
                return null;

            return withoutSuffix.Substring(separator + 1);
        }

        return null;
    }

    private bool TryResolveManualTestingGeneration(
        int testingConfigurationIndex,
        out int totalGenerations)
    {
        totalGenerations = 0;

        string permutationCode = TryExtractSequentialPermutationCode(
            balancerConfiguration?.SelectDatabase);

        if (string.IsNullOrWhiteSpace(permutationCode))
            return false;

        SequentialBalancingExperimentRunner runner =
            GetComponent<SequentialBalancingExperimentRunner>();

        if (runner == null)
            runner = GetComponentInParent<SequentialBalancingExperimentRunner>(true);

        if (runner == null)
            runner = FindObjectsOfType<SequentialBalancingExperimentRunner>(true)
                .FirstOrDefault();

        if (runner?.Results == null || runner.Results.Count == 0)
            return false;

        List<SequentialExperimentResult> matchingCandidates = runner.Results
            .Where(result =>
                result != null &&
                result.Balanced &&
                string.Equals(
                    result.PermutationId,
                    permutationCode,
                    StringComparison.OrdinalIgnoreCase))
            .OrderBy(result => result.CandidateIndex)
            .ToList();

        int zeroBasedIndex = testingConfigurationIndex - 1;
        if (zeroBasedIndex < 0 || zeroBasedIndex >= matchingCandidates.Count)
            return false;

        totalGenerations = matchingCandidates[zeroBasedIndex].TotalGenerations;
        return totalGenerations >= 0;
    }

    private void InitialiseManualTestingTables()
    {
        if (automatedTestingActive || runManager == null ||
            balancerConfiguration == null)
        {
            return;
        }

        List<string> methods = GetManualTestingAggregationMethods();
        if (methods.Count == 0)
        {
            Debug.LogError("[Testing DB] No testing aggregation method is selected.");
            return;
        }

        string primaryDatabase =
            GetManualTestingDatabaseName(methods[0]);

        try
        {
            foreach (string method in methods)
            {
                string database =
                    GetManualTestingDatabaseName(method);

                balancerConfiguration.DatabaseNameGenerated = database;
                runManager.InitTestingDatabase();

                Debug.Log($"[Testing DB] Initialised candidate {runManager.testRun:D2} for {method}: {database}.");
            }
        }
        finally
        {
            balancerConfiguration.DatabaseNameGenerated = primaryDatabase;
        }
    }

    private void ApplyAutomatedCandidateGenes(
        IReadOnlyList<float> genes,
        int candidateIndex)
    {
        if (genes == null || genes.Count == 0)
            throw new InvalidOperationException($"Automated candidate {candidateIndex + 1} has no genes.");

        if (balancerManager?.combinedIndexs == null)
            throw new InvalidOperationException("BalancerManager combinedIndexs is not initialized.");

        if (genes.Count != balancerManager.combinedIndexs.Count)
            throw new InvalidOperationException($"Automated candidate {candidateIndex + 1} has {genes.Count} genes, " +
                $"but the active configuration expects " +
                $"{balancerManager.combinedIndexs.Count}.");

        for (int geneIndex = 0; geneIndex < genes.Count; geneIndex++)
        {
            var mapping = balancerManager.combinedIndexs[geneIndex];
            int groupIndex = mapping._2;
            int itemIndex = mapping._3;

            if (groupIndex < 0 ||
                groupIndex >= balancerConfiguration.balancerConfigItemGroupData.Count)
            {
                throw new InvalidOperationException($"Invalid group mapping {groupIndex} for gene {geneIndex}.");
            }

            var group = balancerConfiguration
                .balancerConfigItemGroupData[groupIndex];

            if (itemIndex < 0 || itemIndex >= group.balancerConfigItemData.Count)
            {
                throw new InvalidOperationException($"Invalid item mapping {itemIndex} for gene {geneIndex}.");
            }

            var item = group.balancerConfigItemData[itemIndex];
            float value = genes[geneIndex];

            balancerManager.UpdateAllScriptsInScene(
                group.scriptClassName,
                value,
                item.watchVariable);

            Debug.Log($"[Automated Testing] Candidate {candidateIndex + 1}: " +
                $"{group.scriptClassName}.{item.watchVariable} = {value}");
        }
    }

    public IEnumerator EvaluateEnvironmentsCoroutine(
        DNA<float> dna,
        bool shouldApplyDNA,
        int expectedSequentialEpoch = -1)
    {
        if (balancingEvaluationInProgress)
        {
            Debug.LogWarning("[GA] Ignoring duplicate overlapping environment evaluation.");
            yield break;
        }

        balancingEvaluationInProgress = true;
        bool guardSequentialEpoch = sequentialExperimentActive;
        if (expectedSequentialEpoch < 0)
            expectedSequentialEpoch = sequentialOperationEpoch;

        ResetEnvironmentFlags();

        ApplyDNAAndStartEnvironments(dna, shouldApplyDNA);

        currentState = SimulationState.WaitingForCompletion;

        // Wait until all environments complete - only obort if this evaluation belongs
        // to a previous automated attempt that has already completed or failed
        while (!completed.All(c => c))
        {
            if (guardSequentialEpoch &&
                expectedSequentialEpoch != sequentialOperationEpoch)
            {
                balancingEvaluationInProgress = false;
                yield break;
            }

            yield return null;
        }

        if (guardSequentialEpoch &&
            expectedSequentialEpoch != sequentialOperationEpoch)
        {
            balancingEvaluationInProgress = false;
            yield break;
        }

        // The epoch is checked again inside the async path before results are queued or the GA is finalized
        yield return EvaluateEvaluationScoreAcrossEnvironmentsAsync(
            dna,
            expectedSequentialEpoch,
            guardSequentialEpoch).AsCoroutine();

        balancingEvaluationInProgress = false;
    }
    private void ResetEnvironmentFlags()
    {
        hasPreparedNextRun = false;
        gatherResults = false;

        if (modeManager.balancingMode == ModeManager.BalancingMode.BALANCING && ga != null)
            ga.m_concurrentRunPopulation.Clear();

        for (int i = 0; i < environments.Count; i++)
        {
            completed[i] = false;
            success[i] = false;
            finishedCalculations[i] = false;
        }
    }

    private void ApplyDNAAndStartEnvironments(DNA<float> dna, bool shouldApplyDNA)
    {
        foreach (var env in environments)
        {
            StartCoroutine(StartEnvironmentAsync(env, dna, shouldApplyDNA));
        }
    }

    private IEnumerator StartEnvironmentAsync(GameObject env, DNA<float> dna, bool shouldApplyDNA)
    {
        yield return null;

        var controller = env.GetComponent<ResettableEnvironment>();
        if (controller != null)
        {
            controller.Initialize(dna, balancerManager, shouldApplyDNA);
            controller.StartSimulation();
        }
    }
    private async Task EvaluateEvaluationScoreAcrossEnvironmentsAsync(
        DNA<float> dna,
        int expectedSequentialEpoch,
        bool guardSequentialEpoch)
    {
        hasPreparedNextRun = false;
        gatherResults = false;
        ga.m_concurrentRunPopulation.Clear();

        var evaluationTasks = new List<Task>();
        var mainThreadResultTasks = new List<Task>();

        for (int i = 0; i < environments.Count; i++)
        {
            int index = i;
            var env = environments[index];

            var resultTcs = new TaskCompletionSource<bool>();
            mainThreadResultTasks.Add(resultTcs.Task);

            var dnaClone = ga.CreateNewDNA(false);
            Array.Copy(dna.Genes, dnaClone.Genes, dna.Genes.Length);

            var task = Task.Run(async () =>
            {
                Dictionary<string, float> snapshot = null;

                await AwaitMainThread(() =>
                {
                    var context = new EvaluationContext(balancerConfiguration, env);
                    var evaluator = new ObjectiveEvaluator();
                    evaluator.CalculateObjectiveMainThreadSafe(context, out snapshot);
                });

                var evaluatorForResult = new ObjectiveEvaluator();
                var result = evaluatorForResult.CalculateObjectiveResult(
                    balancerConfiguration,
                    snapshot
                );

                UnityMainThreadDispatcher.Instance().Enqueue(() =>
                {
                    try
                    {
                        if (guardSequentialEpoch &&
                            expectedSequentialEpoch != sequentialOperationEpoch)
                        {
                            resultTcs.TrySetResult(true);
                            return;
                        }

                        if (IsPareto)
                        {
                            dnaClone.Objectives = result.Objectives;

                            float avgObj = result.Objectives.Average(o => o.Value);
                            dnaClone.m_evaluationScore = avgObj;

                            ga.m_concurrentRunPopulation.Add(dnaClone);
                            UpdateResultsManager(true, index, avgObj);
                        }
                        else
                        {
                            dnaClone.m_evaluationScore = result.ScalarFitness;
                            dnaClone.Objectives = result.Objectives;

                            ga.m_concurrentRunPopulation.Add(dnaClone);
                            UpdateResultsManager(true, index, result.ScalarFitness);
                        }

                        resultTcs.TrySetResult(true);
                    }
                    catch (Exception ex)
                    {
                        resultTcs.TrySetException(ex);
                    }
                });
            });

            evaluationTasks.Add(task);
        }

        // Wait until background evaluationScore calculations have queued main-thread updates
        await Task.WhenAll(evaluationTasks);

        //wait until UpdateResultsManager has actually run for every env
        await Task.WhenAll(mainThreadResultTasks);

        if (guardSequentialEpoch &&
            expectedSequentialEpoch != sequentialOperationEpoch)
        {
            return;
        }

        jsonManager.FlushResultsToJson();
        //Debug.Log("[JSON] Flushed JSON");

        if (guardSequentialEpoch &&
            expectedSequentialEpoch != sequentialOperationEpoch)
        {
            return;
        }

        ga.PrepareData(environments.Count);

        if (guardSequentialEpoch &&
            expectedSequentialEpoch != sequentialOperationEpoch)
        {
            return;
        }

        elapsedTimePerRun = 0f;

        balancingEvaluationInProgress = false;
        currentState = SimulationState.ReadyToFinalize;
    }


    private Task AwaitMainThread(Action action)
    {
        if (UnityMainThreadDispatcher.IsMainThread)
        {
            action?.Invoke();
            return Task.CompletedTask;
        }

        var tcs = new TaskCompletionSource<bool>();

        UnityMainThreadDispatcher.Instance().Enqueue(() =>
        {
            try
            {
                action?.Invoke();
                tcs.TrySetResult(true);
            }
            catch (Exception ex)
            {
                tcs.TrySetException(ex);
            }
        });

        return tcs.Task;
    }

    private bool hasHandledTestingRun = false;
    private bool hasHandledNewGeneration = false;

    public void EndManualRun()
    {
        IsManualRunActive = false;
        elapsedTimePerRun = 0f;
    }

    void Update()
    {
        if (IsManualRunActive)
        {
            elapsedTimePerRun += Time.deltaTime;
            return;
        }

        if (externalSequentialTestActive)
            return;

        if (!gatherResults)
            elapsedTimePerRun += Time.deltaTime;

        if (AllEnvironmentsActiveButNotFinished())
            gatherResults = false;

        switch (modeManager.balancingMode)
        {
            case ModeManager.BalancingMode.BALANCING:

                // The active evaluation coroutine owns the complete balancing
                // lifecycle. Once all five environments have completed, it
                // calculates evaluationScore and ReadyToFinalize
                //
                // FinalizeBalancingRun() then chooses exactly one next action
                //   - HandleNewGeneration()
                //   - HandleSequentialObjectiveTransition()
                //   - HandleNewCandidate()
                //   - completion/failur
                if (currentState == SimulationState.ReadyToFinalize)
                {
                    HandleBalancingMode();
                }

                break;

            case ModeManager.BalancingMode.TESTING:

                // Once the final candidate completes, do not allow stale completion flags from candidate N
                // to restart the state machine as candidate N+1.
                if (!automatedTestingActive &&
                    automatedTestingCandidateGenes.Count == 0 &&
                    currentState == SimulationState.Idle)
                {
                    break;
                }

                if (completed.All(v => v) &&
                    !finishedCalculations.All(f => f) &&
                    !testingResultProcessing)
                {
                    testingResultProcessing = true;
                    testingDatabaseWriteComplete = false;
                    _ = UpdateResults(0);
                }

                // UpdateResultsManager marks the environment calculations as finished
                if (finishedCalculations.All(f => f) &&
                    testingDatabaseWriteComplete &&
                    currentState != SimulationState.ReadyToFinalize)
                {
                    currentState = SimulationState.PreparingNextRun;
                }

                if (currentState == SimulationState.PreparingNextRun &&
                    !hasHandledTestingRun)
                {
                    hasHandledTestingRun = true;
                    HandleTestingMode();
                }

                break;
        }

        if (finishedCalculations.All(f => f) && gatherResults)
        {
            gatherResults = false;
        }
    }

    private void HandleBalancingMode()
    {
        if (currentState != SimulationState.ReadyToFinalize)
            return;

        FinalizeBalancingRun();
    }

    private enum CandidateOutcome
    {
        NewGeneration,
        ReevaluateCurrentCandidate,
        NewCandidate,
        Complete,
        AutomationHandled
    }

    private void FinalizeBalancingRun()
    {
        if (sequentialCompletionInProgress)
        {
            hasPreparedNextRun = true;
            gatherResults = false;
            currentState = SimulationState.Idle;
            return;
        }

        CandidateOutcome outcome = EvaluateCandidateOutcome();

        if (outcome == CandidateOutcome.AutomationHandled)
        {
            hasPreparedNextRun = true;
            gatherResults = false;
            currentState = SimulationState.Idle;
            return;
        }

        switch (outcome)
        {
            case CandidateOutcome.NewCandidate:
                HandleNewCandidate();
                break;

            case CandidateOutcome.NewGeneration:
                HandleNewGeneration();
                break;

            case CandidateOutcome.ReevaluateCurrentCandidate:
                HandleSequentialObjectiveTransition();
                break;

            case CandidateOutcome.Complete:
                HandleCompletion();
                break;
        }
    }
    private CandidateOutcome EvaluateCandidateOutcome()
    {
        bool isSuccess = ga.completedBalancing;
        int maximumCandidateGenerations =
            balancerConfiguration.ignoreConcurrentRuns
                ? Mathf.Max(
                    1,
                    balancerConfiguration.MaxGenerations)
                : Mathf.Max(
                    1,
                    balancerConfiguration.MaxGenerations /
                    Mathf.Max(
                        1,
                        Mathf.RoundToInt(
                            balancerConfiguration.CompleteXSuccessfulRuns)));

        bool candidateGenerationLimitReached =
            TotalExperimentGenerations >= maximumCandidateGenerations;

        if (sequentialExperimentActive &&
            candidateGenerationLimitReached &&
            !isSuccess)
        {
            Debug.LogWarning($"[GA] Sequential candidate failed after " +
                $"{TotalExperimentGenerations}/{maximumCandidateGenerations} generations.");

            FailSequentialBalance($"Maximum candidate generations reached " +
                $"({TotalExperimentGenerations}/{maximumCandidateGenerations}).");

            return CandidateOutcome.AutomationHandled;
        }

        if (isSuccess && isSingleObjective == 2)
        {
            RecordCurrentObjectiveGenerations();

            if (ga.MoveToNextSequenceObjective())
            {
                ga.completedBalancing = false;
                ga.repeatRunCounter = 0;
                runCounter = 0;
                CurrentObjectiveGenerations = 0;

                Debug.Log($"[GA] Sequential objective completed. Moving to objective " +
                    $"{ga.sequenceObjectiveIndex + 1}/{ga.SequenceObjectiveOrder.Count}: " +
                    $"{ga.SequenceObjectiveOrder[ga.sequenceObjectiveIndex]}.");

                return CandidateOutcome.ReevaluateCurrentCandidate;
            }

            Debug.Log("[GA] Final sequential objective completed; finalizing candidate.");
        }

        if (sequentialExperimentActive)
        {
            if (isSuccess)
            {
                CompleteSequentialBalance();
                return CandidateOutcome.AutomationHandled;
            }

            return CandidateOutcome.NewGeneration;
        }

        bool lastGeneration = runCounter + 1 >= generations;

        if (isSuccess)
        {
            runManager.successfulCandidates++;
            ga.sequenceObjectiveIndex = 0;
            runManager.concurrentFailures = 0;
            SaveSuccessResults();
            return ShouldStop() ? CandidateOutcome.Complete : CandidateOutcome.NewCandidate;
        }

        if (lastGeneration)
        {
            runManager.concurrentFailures++;
            return ShouldStop() ? CandidateOutcome.Complete : CandidateOutcome.NewCandidate;
        }

        return CandidateOutcome.NewGeneration;
    }

    private void RecordCurrentObjectiveGenerations()
    {
        var order = ga.SequenceObjectiveOrder;
        if (order == null || ga.sequenceObjectiveIndex < 0 || ga.sequenceObjectiveIndex >= order.Count)
            return;

        objectiveGenerationCounts[order[ga.sequenceObjectiveIndex]] = CurrentObjectiveGenerations;
    }

    public void ConfigureAutomationBalancingDatabase(
        string databaseName,
        int candidateIndex,
        bool resetPermutationCounters)
    {
        EnsureAutomationDependencies(requireGeneticAlgorithm: true);

        if (string.IsNullOrWhiteSpace(databaseName))
            throw new ArgumentException("A balancing database name is required.", nameof(databaseName));

        balancerConfiguration.DatabaseNameGenerated = databaseName;
        balancerConfiguration.BalancingMode = "Sequence-Objective";
        modeManager.balancingMode = ModeManager.BalancingMode.BALANCING;
        isSingleObjective = 2;
        autoPlay = true;
        enabled = true;
        Time.timeScale = 1f;

        if (resetPermutationCounters)
        {
            runManager.successfulCandidates = 0;
            runManager.totalAttempts = 0;
            runManager.concurrentFailures = 0;
        }

        runManager.run = Mathf.Max(1, candidateIndex);
        runManager.InitBalanacingDatabase();
    }
    public int PrepareAutomatedTestingGeneMappings()
    {
        EnsureAutomationDependencies(requireGeneticAlgorithm: true);

        int mappingCount = balancerManager?.combinedIndexs?.Count ?? 0;
        if (mappingCount <= 0)
        {
            throw new InvalidOperationException(
                "Automated testing gene mappings could not be initialised.");
        }

        return mappingCount;
    }
    public void BeginAutomatedTesting(
        string testingDatabaseName,
        string successfulBalancingDatabaseName,
        string aggregationMethod)
    {
        BeginAutomatedTesting(
            testingDatabaseName,
            successfulBalancingDatabaseName,
            aggregationMethod,
            null);
    }

    public void BeginAutomatedTesting(
        string testingDatabaseName,
        string successfulBalancingDatabaseName,
        string aggregationMethod,
        IReadOnlyList<int> successfulAttemptIndices)
    {
        BeginAutomatedTesting(
            testingDatabaseName,
            successfulBalancingDatabaseName,
            aggregationMethod,
            successfulAttemptIndices,
            null);
    }

    public void BeginAutomatedTesting(
        string testingDatabaseName,
        string successfulBalancingDatabaseName,
        string aggregationMethod,
        IReadOnlyList<int> successfulAttemptIndices,
        IReadOnlyList<float[]> successfulCandidateGenes)
    {
        EnsureAutomationDependencies(requireGeneticAlgorithm: false);

        if (string.IsNullOrWhiteSpace(testingDatabaseName))
            throw new ArgumentException("A testing database name is required.", nameof(testingDatabaseName));
        if (string.IsNullOrWhiteSpace(successfulBalancingDatabaseName))
            throw new ArgumentException("A successful balancing source database is required.", nameof(successfulBalancingDatabaseName));
        automatedTestingSourceAttemptIndices.Clear();
        if (successfulAttemptIndices != null)
        {
            automatedTestingSourceAttemptIndices.AddRange(
                successfulAttemptIndices.Where(index => index > 0));

            if (automatedTestingSourceAttemptIndices.Count == 0)
                throw new ArgumentException("At least one valid successful attempt index is required.", nameof(successfulAttemptIndices));
        }

        automatedTestingCandidateGenes.Clear();
        if (successfulCandidateGenes != null)
        {
            foreach (float[] genes in successfulCandidateGenes)
            {
                if (genes == null || genes.Length == 0)
                    throw new ArgumentException("Every successful candidate must include a gene vector.", nameof(successfulCandidateGenes));

                automatedTestingCandidateGenes.Add(genes.ToArray());
            }

            if (automatedTestingSourceAttemptIndices.Count > 0 &&
                automatedTestingCandidateGenes.Count !=
                automatedTestingSourceAttemptIndices.Count)
            {
                throw new ArgumentException("The successful candidate gene count must match the successful attempt index count.", nameof(successfulCandidateGenes));
            }
        }

        if (automatedTestingCandidateGenes.Count == 0 && GetTestingItemCount() <= 0)
        {
            throw new InvalidOperationException("No exact automated candidate genes or manual testing configurations are available.");
        }

        StopAllCoroutines();
        automatedTestingActive = true;
        sequentialExperimentActive = false;
        modeManager.balancingMode = ModeManager.BalancingMode.TESTING;
        balancerConfiguration.DatabaseNameGenerated = testingDatabaseName;
        balancerConfiguration.SelectDatabase = successfulBalancingDatabaseName;
        balancerConfiguration.MultiObjectiveEvaluationMethod = aggregationMethod;
        autoPlay = true;
        enabled = true;
        Time.timeScale = 1f;

        // One completed batch writes one row per active environment
        testingRuns = GetTestingBatchCount();
        totalTestRuns = testingRuns;

        int rowsPerBatch =
            environments != null && environments.Count > 0
                ? environments.Count
                : Mathf.Max(1, balancerConfiguration.MaxRunCount);

        Debug.Log(
            $"[Testing] Automated candidate will run {testingRuns} batches x " +
            $"{rowsPerBatch} environments = " +
            $"{testingRuns * rowsPerBatch} rows per table.");

        runCounter = 0;
        totalSuccessEvaluationScore = 0f;
        totalArithmeticSuccessEvaluationScore = 0f;
        totalMaxMinSuccessEvaluationScore = 0f;
        totalSQLElemets = 0f;
        hasHandledTestingRun = false;
        runManager.testRun = 1;
        runManager.InitTestingDatabase();
        startTime = DateTime.Now;
        currentState = SimulationState.Idle;
        StartCoroutine(DelayedTestingStart());
    }


    public void BeginAutomatedDualTesting(
        string arithmeticTestingDatabaseName,
        string maxMinTestingDatabaseName,
        string successfulBalancingDatabaseName,
        IReadOnlyList<int> successfulAttemptIndices,
        IReadOnlyList<float[]> successfulCandidateGenes)
    {
        if (string.IsNullOrWhiteSpace(arithmeticTestingDatabaseName))
            throw new ArgumentException("An Arithmetic testing database name is required.", nameof(arithmeticTestingDatabaseName));

        if (string.IsNullOrWhiteSpace(maxMinTestingDatabaseName))
            throw new ArgumentException("A MaxMin testing database name is required.", nameof(maxMinTestingDatabaseName));

        automatedArithmeticTestingDatabase = arithmeticTestingDatabaseName;
        automatedMaxMinTestingDatabase = maxMinTestingDatabaseName;

        // Initialise the shared automated-testing state and the Arithmetic DB.
        BeginAutomatedTesting(
            arithmeticTestingDatabaseName,
            successfulBalancingDatabaseName,
            "Arithmetic Mean (Simple Average)",
            successfulAttemptIndices,
            successfulCandidateGenes);

        // Ensure candidate 01 exists in both paired testing databases.
        InitialisePairedTestingTables();
    }


    private void InitialisePairedTestingTables()
    {
        string originalDatabase =
            balancerConfiguration.DatabaseNameGenerated;

        string arithmeticDatabase =
            !string.IsNullOrWhiteSpace(automatedArithmeticTestingDatabase)
                ? automatedArithmeticTestingDatabase
                : originalDatabase;

        try
        {
            balancerConfiguration.DatabaseNameGenerated =
                arithmeticDatabase;
            runManager.InitTestingDatabase();

            if (!string.IsNullOrWhiteSpace(
                    automatedMaxMinTestingDatabase) &&
                !string.Equals(
                    automatedMaxMinTestingDatabase,
                    arithmeticDatabase,
                    StringComparison.OrdinalIgnoreCase))
            {
                balancerConfiguration.DatabaseNameGenerated =
                    automatedMaxMinTestingDatabase;
                runManager.InitTestingDatabase();
            }
        }
        finally
        {
            // Arithmetic remains the main runtime database
            balancerConfiguration.DatabaseNameGenerated =
                arithmeticDatabase;
        }

        Debug.Log($"[Testing DB] Initialised paired candidate tables for " +
            $"candidate {runManager.testRun:D2}.");
    }

    private void ClearTestingJsonBatch()
    {
        string path = ResultsManager.m_JsonUpdatedFile;

        if (string.IsNullOrWhiteSpace(path))
            return;

        try
        {
            File.WriteAllText(path, "[]");
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[Testing DB] Could not clear the temporary JSON batch: " + $"{ex.Message}");
        }
    }

    public void CancelAutomatedOperation()
    {
        StopAllCoroutines();
        automatedTestingActive = false;
        automatedTestingSourceAttemptIndices.Clear();
        automatedTestingCandidateGenes.Clear();
        automatedArithmeticTestingDatabase = null;
        automatedMaxMinTestingDatabase = null;
        sequentialExperimentActive = false;
        currentState = SimulationState.Idle;
        Time.timeScale = 1f;
        ResetEnvironmentFlags();
    }


    public void BeginSequentialBalance(IReadOnlyList<string> objectiveOrder)
    {
        EnsureAutomationDependencies(requireGeneticAlgorithm: true);

        if (modeManager == null ||
            modeManager.balancingMode != ModeManager.BalancingMode.BALANCING)
        {
            throw new InvalidOperationException("Sequential automation requires BALANCING mode.");
        }

        if (balancerConfiguration == null ||
            balancerConfiguration.BalancingMode == null ||
            !balancerConfiguration.BalancingMode.Contains("Sequence-Objective"))
        {
            throw new InvalidOperationException("Sequential automation requires Sequence-Objective configuration.");
        }

        if (externalSequentialTestActive)
            throw new InvalidOperationException("Candidate testing is currently active.");

        if (ga == null)
            throw new InvalidOperationException("The genetic algorithm has not been initialized.");

        if (objectiveOrder == null || objectiveOrder.Count == 0)
            throw new ArgumentException("At least one objective is required.", nameof(objectiveOrder));

        // Invalidate and stop any coroutine left from the previous attempt
        // Async work also checks this epoch before it can queue/finalize result
        StopAllCoroutines();
        sequentialOperationEpoch++;
        sequentialCompletionInProgress = false;
        sequentialExperimentActive = true;
        isSingleObjective = 2;

        runCounter = 0;
        TotalExperimentGenerations = 1;
        CurrentObjectiveGenerations = 1;
        objectiveGenerationCounts.Clear();

        balancerManager.ResetSceneValuesToOriginal();
        ResetEnvironmentFlags();

        // Reset all per candidate sequential state before starting a fresh attempt
        ga.NewCandidate();
        ga.completedBalancing = false;
        ga.sequenceObjectiveIndex = 0;
        ga.repeatRunCounter = 0;
        ga.SetSequenceObjectiveOrder(objectiveOrder);

        startTime = DateTime.Now;
        currentState = SimulationState.Evaluating;

        Debug.Log($"[GA] Beginning sequential balance. Objectives={string.Join(" -> ", objectiveOrder)}, " +
            $"listeners={SequentialBalanceCompleted?.GetInvocationList().Length ?? 0}.");

        Debug.Log($"[GA] Starting sequential candidate evaluation. " +
            $"Epoch={sequentialOperationEpoch}, environments={environments?.Count ?? 0}.");

        StartCoroutine(EvaluateEnvironmentsCoroutine(
            ga.initialDNA,
            true,
            sequentialOperationEpoch));
    }


    public void SetExternalSequentialTestActive(bool active)
    {
        if (active &&
            (modeManager == null ||
             modeManager.balancingMode != ModeManager.BalancingMode.BALANCING ||
             balancerConfiguration == null ||
             balancerConfiguration.BalancingMode == null ||
             !balancerConfiguration.BalancingMode.Contains("Sequence-Objective")))
        {
            throw new InvalidOperationException("External sequential testing can only run in BALANCING mode with Sequence-Objective configured.");
        }

        externalSequentialTestActive = active;

        if (active)
            currentState = SimulationState.Idle;
    }

    private void CompleteSequentialBalance()
    {
        // only the strict stopping condition may create a successful candidate result.
        if (ga == null || !ga.completedBalancing)
        {
            Debug.LogError("[GA] Success finalization was requested without a completed candidate.");
            FailSequentialBalance("Internal error: candidate was finalized without satisfying the stopping condition.");
            return;
        }

        RecordCurrentObjectiveGenerations();

        DNA<float> candidate = ga.SuccessfulDNA ?? ga.GetCurrentDNA();
        if (candidate == null || candidate.Genes == null || candidate.Genes.Length == 0)
        {
            FailSequentialBalance("Candidate satisfied the stopping condition but contained no gene vector.");
            return;
        }

        runManager.successfulCandidates++;
        SaveSuccessResults();

        var result = SequentialBalanceResult.Success(
            candidate.Genes.ToArray(),
            TotalExperimentGenerations,
            candidate.m_evaluationScore,
            (DateTime.Now - startTime).TotalSeconds,
            objectiveGenerationCounts);

        sequentialExperimentActive = false;
        sequentialCompletionInProgress = true;
        sequentialOperationEpoch++;
        hasPreparedNextRun = true;
        gatherResults = false;
        currentState = SimulationState.Idle;

        int listenerCount = SequentialBalanceCompleted?.GetInvocationList().Length ?? 0;
        Debug.Log($"[GA] Raising SequentialBalanceCompleted success. " +
            $"Generations={result.TotalGenerations}, listeners={listenerCount}.");

        SequentialBalanceCompleted?.Invoke(result);
        Debug.Log("[GA] SequentialBalanceCompleted success callback finished.");
    }

    private void FailSequentialBalance(string reason)
    {
        var result = SequentialBalanceResult.Failure(
            TotalExperimentGenerations,
            (DateTime.Now - startTime).TotalSeconds,
            objectiveGenerationCounts,
            reason);

        sequentialExperimentActive = false;
        sequentialCompletionInProgress = true;
        sequentialOperationEpoch++;
        hasPreparedNextRun = true;
        gatherResults = false;
        currentState = SimulationState.Idle;

        int listenerCount = SequentialBalanceCompleted?.GetInvocationList().Length ?? 0;
        Debug.Log($"[GA] Raising SequentialBalanceCompleted failure. " +
            $"Reason={reason}, generations={result.TotalGenerations}, listeners={listenerCount}.");

        SequentialBalanceCompleted?.Invoke(result);
        Debug.Log("[GA] SequentialBalanceCompleted failure callback finished.");
    }


    private void SaveSuccessResults()
    {
        string mode = balancerConfiguration.FrameworkMode;
        string sentenceCaseMode =
            char.ToUpper(mode[0]) +
            mode.Substring(1).ToLower();

        string[] allJsonData = EachElementInJson(evaluationScore);
        bool hasResultData =
            allJsonData != null &&
            allJsonData.Any(item => !string.IsNullOrEmpty(item));

        if (!hasResultData)
        {
            Debug.LogWarning("[GA] Success table copy skipped because no result JSON was available.");
            return;
        }

        string tableName =
            balancerConfiguration.OverrideTableName &&
            !string.IsNullOrWhiteSpace(
                balancerConfiguration.CustomTableName)
                ? balancerConfiguration.CustomTableName
                : sentenceCaseMode;

        string sourceTable =
            tableName +
            "_" +
            runManager.run.ToString("D2") +
            "_AllResults";

        CreateDatabaseTables.CopyTableToDatabase(
            balancerConfiguration.DatabaseNameGenerated,
            balancerConfiguration.DatabaseNameGenerated +
                "_Successes",
            sourceTable);
    }

    private void HandleNewCandidate()
    {
        var automationRunner = GetComponent<SequentialBalancingExperimentRunner>();
        if (sequentialCompletionInProgress ||
            (automationRunner != null && automationRunner.IsRunning))
        {
            Debug.LogWarning("[GA] Ignoring legacy HandleNewCandidate during sequential automation.");
            currentState = SimulationState.Idle;
            return;
        }

        RunLogs();

        runManager.run++;
        runManager.InitBalanacingDatabase();
        runCounter = 0;
        ga.sequenceObjectiveIndex = 0;
        ga.NewCandidate();
        ga.EnableObjectiveItems();

        currentState = SimulationState.PreparingNextRun;
        ResetEnvironmentFlags();

        StartCoroutine(EvaluateEnvironmentsCoroutine(ga.initialDNA, shouldApplyDNA: true));

        currentState = SimulationState.WaitingForCompletion;
        startTime = DateTime.Now;
    }

    void RunLogs()
    {
        runManager.totalAttempts++;
        endTime = DateTime.Now;

        Debug.Log($"Completed candidate {runManager.run}: {(endTime - startTime)} | " +
                  $"Generation: {runCounter + 1}/{generations}");

        Debug.Log($"Candidate Stats => Total Success: {runManager.successfulCandidates}, " +
                  $"Attempts: {runManager.totalAttempts}, Failures in a row: {runManager.concurrentFailures}");
    }

    private void HandleSequentialObjectiveTransition()
    {
        DNA<float> preservedCandidate = ga.BeginNextSequenceObjective();

        hasPreparedNextRun = true;
        gatherResults = false;
        currentState = SimulationState.Evaluating;

        StartCoroutine(EvaluateEnvironmentsCoroutine(
            preservedCandidate,
            shouldApplyDNA: true,
            expectedSequentialEpoch: sequentialExperimentActive
                ? sequentialOperationEpoch
                : -1));
    }

    private void HandleNewGeneration()
    {
        runCounter++;

        if (isSingleObjective == 2)
        {
            CurrentObjectiveGenerations++;
            TotalExperimentGenerations++;

            SequentialGenerationProgress?.Invoke(
                ga.sequenceObjectiveIndex,
                CurrentObjectiveGenerations,
                TotalExperimentGenerations);
        }

        ga.NewGeneration();

        currentState = SimulationState.Evaluating;
        StartCoroutine(EvaluateEnvironmentsCoroutine(
            ga.GetCurrentDNA(),
            shouldApplyDNA: true,
            expectedSequentialEpoch: sequentialExperimentActive
                ? sequentialOperationEpoch
                : -1));
    }

    private void HandleCompletion()
    {
        RunLogs();
        Debug.Log("Stopping balancing due to candidate limits.");
        DiscordNotifier.OnTaskComplete(balancerConfiguration.DatabaseNameGenerated);

        currentState = SimulationState.Idle;
        Time.timeScale = 0f;
        this.enabled = false;
    }

    private bool ShouldStop()
    {
        return runManager.successfulCandidates >= balancerConfiguration.GenerateXCandidates ||
               runManager.totalAttempts >= balancerConfiguration.MaxCandidates ||
               runManager.concurrentFailures >= balancerConfiguration.ConcurrentFailedCandidates;
    }

    private void HandleTestingMode()
    {
        runCounter++;
        elapsedTimePerRun = 0f;

        if (runCounter >= testingRuns && autoPlay)
        {
            FinalizeTestingRun();
            return;
        }

        ResetEnvironmentFlags();
        PrepareNextRun();

        testingResultProcessing = false;
        testingDatabaseWriteComplete = false;
        hasHandledTestingRun = false;
        currentState = SimulationState.Evaluating;
    }
    private void FinalizeTestingRun()
    {
        endTime = DateTime.Now;

        float denominator = Mathf.Max(1f, totalSQLElemets);

        if (IsDualAutomatedTesting)
        {
            float arithmeticPercentage =
                totalArithmeticSuccessEvaluationScore / denominator * 100f;
            float maxMinPercentage =
                totalMaxMinSuccessEvaluationScore / denominator * 100f;

            Debug.Log($"Completed sequential dual test config {runManager.testRun}: " +
                $"{endTime - startTime} | " +
                $"Arithmetic={totalArithmeticSuccessEvaluationScore}/{totalSQLElemets} " +
                $"({arithmeticPercentage:0.##}%), " +
                $"MaxMin={totalMaxMinSuccessEvaluationScore}/{totalSQLElemets} " +
                $"({maxMinPercentage:0.##}%).");

            AutomatedTestingCandidateScoresCompleted?.Invoke(
                runManager.testRun,
                arithmeticPercentage / 100f,
                maxMinPercentage / 100f);

            AutomatedTestingCandidateCompleted?.Invoke(
                runManager.testRun,
                arithmeticPercentage / 100f);
        }
        else if (automatedTestingActive)
        {
            float selectedPercentage =
                totalSuccessEvaluationScore / denominator * 100f;

            Debug.Log($"Completed automated test config {runManager.testRun}: " +
                $"{endTime - startTime} | " +
                $"{balancerConfiguration.MultiObjectiveEvaluationMethod}=" +
                $"{totalSuccessEvaluationScore}/{totalSQLElemets} " +
                $"({selectedPercentage:0.##}%).");

            AutomatedTestingCandidateCompleted?.Invoke(
                runManager.testRun,
                selectedPercentage / 100f);
        }
        else
        {
            // Manual testing may have one or many selected aggregation methods
            List<string> methods = GetManualTestingAggregationMethods();
            var summaries = new List<string>();

            bool hasGenerationMetadata = TryResolveManualTestingGeneration(
                runManager.testRun,
                out int linkedGenerations);

            foreach (string method in methods)
            {
                float successCount = 0f;
                manualTestingSuccessByAggregation.TryGetValue(
                    method,
                    out successCount);

                float successRate = successCount / denominator;
                float percentage = successRate * 100f;

                manualTestingCsvResults.Add(
                    new ManualTestingAggregationResult
                    {
                        TestConfiguration = runManager.testRun,
                        AggregationMethod = method,
                        SuccessRate = successRate,
                        HasGenerationMetadata = hasGenerationMetadata,
                        TotalGenerations = hasGenerationMetadata
                            ? linkedGenerations
                            : 0
                    });

                summaries.Add($"{GetAggregationDatabaseSuffix(method)}=" +
                    $"{successCount}/{totalSQLElemets} " +
                    $"({percentage:0.##}%)");
            }

            Debug.Log($"Completed manual test config {runManager.testRun}: " +
                $"{endTime - startTime} | " +
                string.Join(", ", summaries) + ".");
        }

        runCounter = 0;
        totalSuccessEvaluationScore = 0f;
        totalArithmeticSuccessEvaluationScore = 0f;
        totalMaxMinSuccessEvaluationScore = 0f;
        totalSQLElemets = 0f;
        manualTestingSuccessByAggregation.Clear();
        hasHandledTestingRun = false;

        runManager.testRun++;

        int totalTestConfigs = GetTestingItemCount();

        if (runManager.testRun <= totalTestConfigs && autoPlay)
        {
            startTime = DateTime.Now;

            if (IsDualAutomatedTesting)
            {
                InitialisePairedTestingTables();
            }
            else if (automatedTestingActive)
            {
                runManager.InitTestingDatabase();
            }
            else
            {
                // Manual multi-selection gets one candidate table per selected aggregation method.
                InitialiseManualTestingTables();
            }

            currentState = SimulationState.WaitingForCompletion;
            StartCoroutine(DelayedTestingStart());
        }
        else
        {
            CompleteTesting();
            currentState = SimulationState.Idle;
        }
    }

    private void CompleteTesting()
    {
        Debug.Log("Completed all testing.");

        currentState = SimulationState.Idle;
        testingResultProcessing = false;
        testingDatabaseWriteComplete = false;
        hasHandledTestingRun = true;
        gatherResults = false;

        if (completed != null)
        {
            for (int i = 0; i < completed.Count; i++)
                completed[i] = false;
        }

        if (finishedCalculations != null)
        {
            for (int i = 0; i < finishedCalculations.Count; i++)
                finishedCalculations[i] = false;
        }

        if (success != null)
        {
            for (int i = 0; i < success.Count; i++)
                success[i] = false;
        }

        if (automatedTestingActive)
        {
            automatedTestingActive = false;
            automatedTestingSourceAttemptIndices.Clear();
            automatedTestingCandidateGenes.Clear();
            automatedArithmeticTestingDatabase = null;
            automatedMaxMinTestingDatabase = null;
            AutomatedTestingCompleted?.Invoke();
            return;
        }

        List<string> methods = GetManualTestingAggregationMethods();
        var exportedCsvPaths = new List<string>();

        foreach (string method in methods)
        {
            string csvPath = SequentialExperimentRepository.ExportManualTestingMatrix(
                !string.IsNullOrWhiteSpace(balancerConfiguration?.DatabaseName)
                    ? balancerConfiguration.DatabaseName
                    : "GameConfig",
                manualTestingCsvResults,
                method,
                GetAggregationDatabaseSuffix(method));

            if (!string.IsNullOrWhiteSpace(csvPath))
                exportedCsvPaths.Add(csvPath);
        }

        if (exportedCsvPaths.Count > 0)
        {
            Debug.Log("[Testing CSV] Manual testing complete. Exported: " +
                string.Join(" | ", exportedCsvPaths));
        }

        Time.timeScale = 0f;
        DiscordNotifier.OnTaskComplete(balancerConfiguration.DatabaseNameGenerated);
        this.enabled = false;
    }

    private bool AllEnvironmentsActiveButNotFinished()
    {
        return finishedCalculations.All(value => !value);
    }
    private bool hasPreparedNextRun = false;
    private bool balancingEvaluationInProgress = false;

    private void PrepareNextRun()
    {
        for (int i = 0; i < environments.Count; i++)
        {
            success[i] = false;
            completed[i] = false;
            finishedCalculations[i] = false;

            var env = environments[i];
            var controller = env.GetComponent<ResettableEnvironment>();

            if (controller != null)
            {
                controller.ResetEnvironment();

                if (modeManager.balancingMode == ModeManager.BalancingMode.TESTING)
                    controller.StartSimulation();
            }
            else
            {
                Debug.LogWarning($"[No Controller] {env.name} missing ResettableEnvironment.");
            }
        }
    }

    private List<(string db, string json, string table, int precision)> pendingSQLWrites = new();
    private bool isSQLFlushInProgress = false;

    // Testing results are calculated on the main thread but written to SQL asynchronously
    private bool testingResultProcessing = false;
    private bool testingDatabaseWriteComplete = false;

    private bool stopcondition;

    private async Task UpdateResults(float evaluationScore)
    {
        string mode = balancerConfiguration.FrameworkMode;
        string sentenceCaseMode = char.ToUpper(mode[0]) + mode.Substring(1).ToLower();
        string table = balancerConfiguration.OverrideTableName
            ? balancerConfiguration.CustomTableName
            : sentenceCaseMode;

        if (modeManager.balancingMode == ModeManager.BalancingMode.BALANCING)
        {
            string[] completejsonData = EachElementInJson(evaluationScore);
            //Debug.Log($"Writing {completejsonData?.Length ?? 0} rows to SQL");

            List<Task> dbTasks = new List<Task>();

            if (completejsonData != null)
            {
                foreach (var item in completejsonData)
                {
                    if (!string.IsNullOrEmpty(item))
                    {
                        dbTasks.Add(WriteToDatabaseAsync(
                            balancerConfiguration.DatabaseNameGenerated,
                            item,
                            table + "_" + runManager.run.ToString("D2") + "_AllResults",
                            balancerConfiguration.GeneratedParameterPrecison
                        ));
                    }
                }

                try
                {
                    await Task.WhenAll(dbTasks);
                }
                catch (Exception ex)
                {
                    Debug.LogException(ex);
                }
            }

            gatherResults = true;
        }
        else if (modeManager.balancingMode == ModeManager.BalancingMode.TESTING)
        {
            try
            {
                string tableName = table + "_Candidate_" +
                    runManager.testRun.ToString("D2");

                if (IsDualAutomatedTesting)
                {
                    // Sequential automation only:
                    // capture each stochastic outcome once and derive both
                    // aggregation scores from that exact same objective snapshot
                    var arithmeticScores = new float[environments.Count];
                    var maxMinScores = new float[environments.Count];

                    for (int i = 0; i < environments.Count; i++)
                    {
                        var context = new EvaluationContext(
                            balancerConfiguration,
                            environments[i]);

                        var evaluator = new ObjectiveEvaluator();
                        Dictionary<string, float> snapshot;

                        evaluator.CalculateObjectiveMainThreadSafe(
                            context,
                            out snapshot);

                        DualTestingResult dual =
                            evaluator.CalculateDualTestingScores(
                                balancerConfiguration,
                                snapshot);

                        arithmeticScores[i] = dual.ArithmeticScore;
                        maxMinScores[i] = dual.MaxMinScore;

                        totalSQLElemets++;

                        if (Math.Abs(dual.ArithmeticScore - 1f) <=
                            balancerConfiguration.EvaluationScoreTolerance)
                        {
                            totalArithmeticSuccessEvaluationScore++;
                        }

                        if (Math.Abs(dual.MaxMinScore - 1f) <=
                            balancerConfiguration.EvaluationScoreTolerance)
                        {
                            totalMaxMinSuccessEvaluationScore++;
                        }
                    }

                    // Arithmetic rows into Arithmetic database
                    for (int i = 0; i < environments.Count; i++)
                    {
                        UpdateResultsManager(
                            true,
                            i,
                            arithmeticScores[i],
                            countTestingResult: false);
                    }

                    jsonManager.FlushResultsToJson();

                    int arithmeticRows = await WriteTestingResultsAsync(
                        ResultsManager.m_JsonUpdatedFile,
                        automatedArithmeticTestingDatabase,
                        tableName,
                        balancerConfiguration.GeneratedParameterPrecison);

                    ClearTestingJsonBatch();

                    // MaxMin rows into MaxMin database
                    for (int i = 0; i < environments.Count; i++)
                    {
                        UpdateResultsManager(
                            true,
                            i,
                            maxMinScores[i],
                            countTestingResult: false);
                    }

                    jsonManager.FlushResultsToJson();

                    int maxMinRows = await WriteTestingResultsAsync(
                        ResultsManager.m_JsonUpdatedFile,
                        automatedMaxMinTestingDatabase,
                        tableName,
                        balancerConfiguration.GeneratedParameterPrecison);

                    ClearTestingJsonBatch();

                    Debug.Log($"[Testing DB] Sequential dual batch wrote " +
                        $"{arithmeticRows} Arithmetic rows to " +
                        $"{automatedArithmeticTestingDatabase}.{tableName} and " +
                        $"{maxMinRows} MaxMin rows to " +
                        $"{automatedMaxMinTestingDatabase}.{tableName}.");

                    AutomatedTestingBatchProgress?.Invoke(
                        runManager.testRun,
                        runCounter + 1,
                        testingRuns);
                }
                else if (automatedTestingActive)
                {
                    var selectedScores = new float[environments.Count];

                    for (int i = 0; i < environments.Count; i++)
                    {
                        var context = new EvaluationContext(
                            balancerConfiguration,
                            environments[i]);

                        var evaluator = new ObjectiveEvaluator();
                        Dictionary<string, float> snapshot;

                        evaluator.CalculateObjectiveMainThreadSafe(
                            context,
                            out snapshot);

                        var result = evaluator.CalculateObjectiveResult(
                            balancerConfiguration,
                            snapshot);

                        selectedScores[i] = result.ScalarFitness;

                        UpdateResultsManager(
                            true,
                            i,
                            selectedScores[i],
                            countTestingResult: true);
                    }

                    jsonManager.FlushResultsToJson();

                    int rows = await WriteTestingResultsAsync(
                        ResultsManager.m_JsonUpdatedFile,
                        balancerConfiguration.DatabaseNameGenerated,
                        tableName,
                        balancerConfiguration.GeneratedParameterPrecison);

                    ClearTestingJsonBatch();

                    Debug.Log($"[Testing DB] Automated single-aggregation batch " +
                        $"({balancerConfiguration.MultiObjectiveEvaluationMethod}) wrote " +
                        $"{rows} rows to " +
                        $"{balancerConfiguration.DatabaseNameGenerated}.{tableName}.");
                }
                else
                {
                    // Manual testing
                    List<string> methods = GetManualTestingAggregationMethods();

                    if (methods.Count == 0)
                    {
                        throw new InvalidOperationException("Manual testing requires at least one aggregation method.");
                    }

                    var scoresByMethod = methods.ToDictionary(
                        method => method,
                        method => new float[environments.Count],
                        StringComparer.Ordinal);

                    string originalAggregation =
                        balancerConfiguration.MultiObjectiveEvaluationMethod;

                    try
                    {
                        for (int i = 0; i < environments.Count; i++)
                        {
                            var context = new EvaluationContext(
                                balancerConfiguration,
                                environments[i]);

                            var evaluator = new ObjectiveEvaluator();
                            Dictionary<string, float> snapshot;

                            evaluator.CalculateObjectiveMainThreadSafe(
                                context,
                                out snapshot);

                            totalSQLElemets++;

                            foreach (string method in methods)
                            {
                                balancerConfiguration.MultiObjectiveEvaluationMethod =
                                    method;

                                var result = evaluator.CalculateObjectiveResult(
                                    balancerConfiguration,
                                    new Dictionary<string, float>(snapshot));

                                float score = result.ScalarFitness;
                                scoresByMethod[method][i] = score;

                                if (Math.Abs(score - 1f) <=
                                    balancerConfiguration.EvaluationScoreTolerance)
                                {
                                    if (!manualTestingSuccessByAggregation.ContainsKey(method))
                                        manualTestingSuccessByAggregation[method] = 0f;

                                    manualTestingSuccessByAggregation[method]++;
                                }
                            }
                        }
                    }
                    finally
                    {
                        // The balancing aggregation dropdown is an independent setting the manual test checkboxes should not overwrite it
                        balancerConfiguration.MultiObjectiveEvaluationMethod =
                            originalAggregation;
                    }

                    foreach (string method in methods)
                    {
                        for (int i = 0; i < environments.Count; i++)
                        {
                            UpdateResultsManager(
                                true,
                                i,
                                scoresByMethod[method][i],
                                countTestingResult: false);
                        }

                        jsonManager.FlushResultsToJson();

                        string database =
                            GetManualTestingDatabaseName(method);

                        int rows = await WriteTestingResultsAsync(
                            ResultsManager.m_JsonUpdatedFile,
                            database,
                            tableName,
                            balancerConfiguration.GeneratedParameterPrecison);

                        ClearTestingJsonBatch();

                        Debug.Log($"[Testing DB] Manual shared-snapshot batch " +
                            $"({method}) wrote {rows} rows to " +
                            $"{database}.{tableName}.");
                    }
                }

                gatherResults = true;
                testingDatabaseWriteComplete = true;
            }
            catch (Exception ex)
            {
                Debug.LogError(
                    $"[Testing DB] Failed to persist test configuration " +
                    $"{runManager.testRun}: {ex}");

                currentState = SimulationState.Idle;

                bool failedAutomatedTesting = automatedTestingActive;
                if (failedAutomatedTesting)
                    automatedTestingActive = false;

                if (failedAutomatedTesting &&
                    SequentialTestingRepairRunner.ExplicitRepairLaunchRequested)
                {
                    AutomatedTestingCompleted?.Invoke();
                }
            }
            finally
            {
                testingResultProcessing = false;
            }
        }
    }

    private async Task WriteToDatabaseAsync(string db, string json, string table, int precision)
    {
        try
        {
            await Task.Run(() =>
            {
                CreateDatabaseTables.InsertDataOnly(db, json, table, precision);
            });
        }
        catch (Exception ex)
        {
            Debug.LogError($"[DB Write] Failed to insert JSON into DB '{db}', table '{table}'. Error: {ex.Message}\nData: {json}");
        }
    }

    private async Task<int> WriteTestingResultsAsync(
        string path,
        string database,
        string tableName,
        int precision)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            throw new FileNotFoundException(
                "The testing JSON results file could not be found.",
                path);
        }

        JArray jsonArray = await Task.Run(() =>
        {
            string json = File.ReadAllText(path);
            return JArray.Parse(json);
        });

        List<JObject> rows = jsonArray
            .OfType<JObject>()
            .ToList();

        if (rows.Count == 0)
        {
            Debug.LogWarning(
                $"[Testing DB] No JSON rows were available for " +
                $"{database}.{tableName}.");
            return 0;
        }

        int writtenRows = 0;

        foreach (JObject row in rows)
        {
            string rowJson = row.ToString();

            try
            {
                await Task.Run(() =>
                {
                    CreateDatabaseTables.InsertDataOnlyOrThrow(
                        database,
                        rowJson,
                        tableName,
                        precision);
                });
            }
            catch (Exception ex)
            {
                Debug.LogError(
                    $"[Testing DB] Confirmed SQL insert failure for " +
                    $"{database}.{tableName}: {ex.Message}\nData: {rowJson}");
                throw;
            }

            writtenRows++;
        }

        return writtenRows;
    }


    IEnumerator ProcessResultsAsync(string path, string db, string tablePrefix, int precision)
    {
        JArray jsonArray = null;

        // Load nd parse JSON on a background thread
        var loadTask = System.Threading.Tasks.Task.Run(() =>
        {
            try
            {
                string json = File.ReadAllText(path);
                return JArray.Parse(json);
            }
            catch (Exception ex)
            {
                Debug.LogError($"JSON load failed: {ex.Message}");
                return null;
            }
        });

        while (!loadTask.IsCompleted)
            yield return null;

        jsonArray = loadTask.Result;

        if (jsonArray == null) yield break;

        foreach (JObject jsonObject in jsonArray)
        {
            pendingSQLWrites.Add((db, jsonObject.ToString(), tablePrefix, precision));
        }

        if (!isSQLFlushInProgress)
            StartCoroutine(FlushSQLWrites());
    }

    IEnumerator FlushSQLWrites()
    {
        isSQLFlushInProgress = true;

        List<Task> tasks = new List<Task>();
        foreach (var entry in pendingSQLWrites)
        {
            tasks.Add(WriteToDatabaseAsync(entry.db, entry.json, entry.table, entry.precision));
        }

        Task allTasks = Task.WhenAll(tasks);

        while (!allTasks.IsCompleted)
            yield return null;

        if (allTasks.IsFaulted)
        {
            Debug.LogError("One or more database writes failed.");
        }
        else
        {
            pendingSQLWrites.Clear();
            isSQLFlushInProgress = false;
            gatherResults = true;
            elapsedTimePerRun = 0f;
        }
    }

    private string[] EachElementInJson(float evaluationScore)
    {
        JObject[] result = jsonManager.ExtractEachDataToJsonObject(evaluationScore);

        if (result != null)
        {
            string[] jsonStrings = new string[result.Length];

            for (int i = 0; i < result.Length; i++)
            {
                jsonStrings[i] = result[i].ToString();
            }

            return jsonStrings;
        }

        return null;
    }

    public void CompletedSession(float evaluationScore)
    {
        //Debug.Log($"[GA] CompletedSession() called. EvaluationScore = {evaluationScore}");
        _ = UpdateResults(evaluationScore);
    }
    private void EnsureAutomationDependencies(bool requireGeneticAlgorithm)
    {
        if (modeManager == null)
            modeManager = GetComponent<ModeManager>();
        if (balancerManager == null)
            balancerManager = GetComponent<BalancerManager>();
        if (modeManager != null && modeManager.balancerConfiguration != null)
            balancerConfiguration = modeManager.balancerConfiguration;
        if (runManager == null)
            runManager = RunManager.GetInstance();

        if (modeManager == null || balancerManager == null || balancerConfiguration == null || runManager == null)
            throw new InvalidOperationException("GA_Balancer automation dependencies are not initialized.");

        RunManager.balancerConfiguration = balancerConfiguration;
        RunManager.modeManager = modeManager;

        if (success == null) success = new List<bool>();
        if (completed == null) completed = new List<bool>();
        if (finishedCalculations == null) finishedCalculations = new List<bool>();
        int environmentCount = environments == null ? 0 : environments.Count;
        while (success.Count < environmentCount) success.Add(false);
        while (completed.Count < environmentCount) completed.Add(false);
        while (finishedCalculations.Count < environmentCount) finishedCalculations.Add(false);

        if (requireGeneticAlgorithm && ga == null)
        {
            isSingleObjective = 2;
            ga = new GeneticAlgorithm<float>(
                ga_PopulationSize,
                balancerConfiguration.totalBalancingObjectives,
                random,
                balancerManager.GetRandomValue,
                ga_Elitism,
                this,
                ga_MutationRate);
            ga.repeatRunMax = Mathf.Max(1, balancerConfiguration.MaxRunCount);
        }
    }

    private int GetTestingItemCount()
    {
        if (automatedTestingActive && automatedTestingCandidateGenes.Count > 0)
            return automatedTestingCandidateGenes.Count;

        if (automatedTestingActive && automatedTestingSourceAttemptIndices.Count > 0)
            return automatedTestingSourceAttemptIndices.Count;

        if (balancerConfiguration?.balancerConfigTestingItem == null ||
            balancerConfiguration.balancerConfigTestingItem.Count == 0)
            return 0;

        return balancerConfiguration.balancerConfigTestingItem
            .Where(item => item != null && item.enabled && item.balancerConfigTestingValue != null)
            .Select(item => item.balancerConfigTestingValue.Count)
            .DefaultIfEmpty(0)
            .Min();
    }

    private struct WatchedValue
    {
        public string ScriptClass;
        public float Value;
        public string Variable;

        public WatchedValue(string script, float val, string variable)
        {
            ScriptClass = script;
            Value = val;
            Variable = variable;
        }
    }

    private readonly List<WatchedValue> LastValues = new();
    private readonly List<string> resultNames = new List<string>();
    private readonly List<float> resultValues = new List<float>();

    public void UpdateResultsManager(
        bool addEvaluationScore,
        int environmentID,
        float evaluationScore = 0,
        bool countTestingResult = true)
    {

        gatherResults = true;

        resultNames.Clear();
        resultValues.Clear();
        LastValues.Clear();

        if (environmentID < 0 || environmentID >= environments.Count)
        {
            Debug.LogError($"Invalid environmentID: {environmentID}. Skipping update.");
            return;
        }

        if (modeManager.balancingMode == ModeManager.BalancingMode.TESTING &&
            countTestingResult)
        {
            totalSQLElemets++;

            if (Math.Abs(evaluationScore - 1) <=
                balancerConfiguration.EvaluationScoreTolerance)
            {
                totalSuccessEvaluationScore++;
            }
        }

        jsonManager.JsonToStruct();

        var environment = environments[environmentID];

        // Process standard variables
        foreach (var group in balancerConfiguration.balancerConfigItemGroupData)
        {
            string scriptName = group.scriptClassName;
            foreach (var item in group.balancerConfigItemData)
            {
                float val = ObjectiveEvaluator.FindScriptValue(environment, scriptName, item.watchVariable);
                resultNames.Add(item.watchVariable);
                resultValues.Add(val);
                // Tuple alloc here — can replace with struct if needed
                LastValues.Add(new WatchedValue(scriptName, val, item.watchVariable));
            }
        }

        // Process objectives without allocating intermediate list
        foreach (var group in balancerConfiguration.balancerConfigObjectiveItemGroupData)
        {
            string scriptName = group.scriptClassName;
            foreach (var objectiveItem in group.balancerConfigObjectiveItemData)
            {
                if (!objectiveItem.enabled && !balancerConfiguration.BalancingMode.Contains("Sequence-Objective")) continue;

                resultNames.Add(objectiveItem.objectiveVariableName);
                float val = ObjectiveEvaluator.FindScriptValue(environment, scriptName, objectiveItem.objectiveVariableName);
                resultValues.Add(val);
            }
        }

        // Add objective index for sequence mode
        if (balancerConfiguration.BalancingMode.Contains("Sequence-Objective") &&
            modeManager.balancingMode == ModeManager.BalancingMode.BALANCING)
        {
            resultNames.Add("ObjectiveIndex");
            resultValues.Add(ga != null ? ga.sequenceObjectiveIndex : 0);
        }

        resultNames.Add("elapsedTimeForRuns");
        resultValues.Add(elapsedTimePerRun);

        if (addEvaluationScore)
        {
            resultNames.Add("EvaluationScore");
            resultValues.Add(evaluationScore);
        }

        finishedCalculations[environmentID] = true;
        jsonManager.QueueResults(resultNames, resultValues);
    }
}