using GameBalancer.Framework;
using Newtonsoft.Json;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Standalone repair/top-up runner for historical sequential testing tables.
///
/// This file deliberately does NOT require extra methods on GA_Balancer or
/// CreateDatabaseTables. It uses GA_Balancer's existing BeginAutomatedDualTesting
/// method to generate a temporary paired test sample, then copies only the missing
/// number of rows into the original Arithmetic/MaxMin candidate tables.
///
/// Example: historical candidate has 45/100 rows in each table. With five active
/// environments this runner asks GA_Balancer for 55 temporary rows, then appends
/// exactly 55 rows to each historical table and verifies 100/100 afterwards.
/// </summary>
[DefaultExecutionOrder(10000)]
public sealed class SequentialTestingRepairRunner : MonoBehaviour
{
#if UNITY_EDITOR
    private const string RepairStartRequestKey =
        "GameBalancer.SequentialTestingRepair.ExplicitStartRequested";
    private const string RepairSceneRequestKey =
        "GameBalancer.SequentialTestingRepair.RequestedScene";
    private const string RepairDatabasePrefixRequestKey =
        "GameBalancer.SequentialTestingRepair.RequestedDatabasePrefix";
#endif

    public static bool ExplicitRepairLaunchRequested { get; private set; }
    public static string RequestedRepairSceneName { get; private set; } = string.Empty;
    public static string RequestedRepairDatabasePrefix { get; private set; } = string.Empty;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void CaptureExplicitRepairLaunchRequest()
    {
        ExplicitRepairLaunchRequested = false;
        RequestedRepairSceneName = string.Empty;
        RequestedRepairDatabasePrefix = string.Empty;

#if UNITY_EDITOR
        bool requested =
            UnityEditor.SessionState.GetBool(RepairStartRequestKey, false);

        RequestedRepairSceneName =
            UnityEditor.SessionState.GetString(RepairSceneRequestKey, string.Empty);
        RequestedRepairDatabasePrefix =
            UnityEditor.SessionState.GetString(RepairDatabasePrefixRequestKey, string.Empty);

        UnityEditor.SessionState.EraseBool(RepairStartRequestKey);
        UnityEditor.SessionState.EraseString(RepairSceneRequestKey);
        UnityEditor.SessionState.EraseString(RepairDatabasePrefixRequestKey);
        ExplicitRepairLaunchRequested = requested;
#endif
    }

    [Header("References")]
    [SerializeField] private GA_Balancer balancer;
    [SerializeField] private ModeManager modeManager;

    [Header("Repair")]
    [Min(1)]
    [SerializeField] private int targetRowsPerTable = 100;

    [Tooltip(
        "Optional SQL database prefix filter. Leave blank to use the current " +
        "BalancerConfiguration.DatabaseName. Example: _1_CaptureTheFlag_Auto_")]
    [SerializeField] private string databaseNamePrefixFilter = string.Empty;

    [Tooltip(
        "Only repair a candidate when its exact historical balanced DNA can be " +
        "recovered from the sequential automation summary JSONL file.")]
    [SerializeField] private bool requireHistoricalCandidateGenes = true;

    [Tooltip(
        "Delete temporary GBRepair_* databases after a candidate is successfully " +
        "copied and verified. Failed temporary databases are kept for inspection.")]
    [SerializeField] private bool deleteSuccessfulTemporaryDatabases = true;

    public bool IsRunning { get; private set; }
    public string LastStatus { get; private set; } = "Idle";
    public int LastScanJobCount { get; private set; }

    private const string ArithmeticSuffix = "_Testing_Arithmetic";
    private const string MaxMinSuffix = "_Testing_MaxMin";
    private const string BalancingSuffix = "_Balancing";
    private const string SuccessSuffix = "_Successes";

    // Same LocalDB instance used by CreateDatabaseTables in this project.
    private const string MasterConnectionString =
        @"Server=(LocalDB)\MSSQLLocalDB;Initial Catalog=master;Trusted_Connection=True;User Id=admin;Password=admin;";

    private static readonly Regex CandidateTableRegex =
        new Regex(
            @"^(?<base>.+)_Candidate_(?<index>\d+)$",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

    [Serializable]
    private sealed class RepairJob
    {
        public string Root;
        public string ArithmeticDatabase;
        public string MaxMinDatabase;
        public string BalancingDatabase;
        public string SuccessDatabase;
        public string TableName;
        public int CandidateIndex;
        public int SourceAttemptIndex;
        public float[] CandidateGenes;
        public int ArithmeticRowsBefore;
        public int MaxMinRowsBefore;
        public int ArithmeticMissing;
        public int MaxMinMissing;
        public int ArithmeticExcess;
        public int MaxMinExcess;
    }

    private readonly List<RepairJob> repairJobs = new List<RepairJob>();
    private int repairJobIndex = -1;
    private RepairJob activeJob;

    private string activeTempArithmeticDatabase;
    private string activeTempMaxMinDatabase;
    private int activeSimulationRows;

    private bool originalStateCaptured;
    private int originalTestingMaxReruns;
    private string originalDatabaseNameGenerated;
    private string originalSelectDatabase;
    private string originalAggregationMethod;
    private string originalBalancingMode;
    private ModeManager.BalancingMode originalRuntimeMode;
    private bool originalAutoPlay;

    private void Awake()
    {
        ResolveReferences();
    }

    private void Start()
    {
        // This component intentionally executes after the normal GA_Balancer Start().
        // BeginAutomatedDualTesting() calls StopAllCoroutines(), which cancels any
        // delayed normal startup coroutine before the repair simulation begins.
        if (ExplicitRepairLaunchRequested)
            BeginRepair();
    }

    private void OnDestroy()
    {
        Unsubscribe();
        RestoreOriginalConfiguration();
    }

    public void QueueRepairWhenPlayModeBegins()
    {
#if UNITY_EDITOR
        ResolveReferences();

        string sceneName = SceneManager.GetActiveScene().name;
        string databasePrefix = NormalizeDatabasePrefix(ResolveDatabasePrefixFilter());

        if (string.IsNullOrWhiteSpace(sceneName))
        {
            Debug.LogError(
                "[Testing Repair] Cannot queue repair because the active scene has no name.");
            SetStatus("Repair was not queued: active scene could not be identified.");
            return;
        }

        if (string.IsNullOrWhiteSpace(databasePrefix))
        {
            Debug.LogError(
                "[Testing Repair] Cannot queue repair because the database family " +
                "could not be resolved. Set Database Name Prefix Filter or make sure " +
                "the scene has the correct BalancerConfiguration.");
            SetStatus("Repair was not queued: database family could not be identified.");
            return;
        }

        UnityEditor.SessionState.SetString(RepairSceneRequestKey, sceneName);
        UnityEditor.SessionState.SetString(
            RepairDatabasePrefixRequestKey,
            databasePrefix);
        UnityEditor.SessionState.SetBool(RepairStartRequestKey, true);

        SetStatus(
            $"Repair queued and locked to scene '{sceneName}' and database family " +
            $"'{databasePrefix}'.");
#else
        Debug.LogWarning(
            "[Testing Repair] QueueRepairWhenPlayModeBegins is Editor-only.");
#endif
    }

    [ContextMenu("Scan Incomplete Testing")]
    public void ScanIncompleteTesting()
    {
        try
        {
            List<RepairJob> jobs = BuildRepairJobs(true);
            LastScanJobCount = jobs.Count;

            if (jobs.Count == 0)
            {
                SetStatus(
                    $"Scan complete: no safely repairable candidate tables are below " +
                    $"{targetRowsPerTable} rows.");
                return;
            }

            int arithmeticMissing = jobs.Sum(job => job.ArithmeticMissing);
            int maxMinMissing = jobs.Sum(job => job.MaxMinMissing);
            int arithmeticExcess = jobs.Sum(job => job.ArithmeticExcess);
            int maxMinExcess = jobs.Sum(job => job.MaxMinExcess);

            SetStatus(
                $"Scan complete: {jobs.Count} candidate table(s) need repair. " +
                $"Arithmetic missing={arithmeticMissing}, excess={arithmeticExcess}; " +
                $"MaxMin missing={maxMinMissing}, excess={maxMinExcess}.");
        }
        catch (Exception exception)
        {
            Debug.LogError($"[Testing Repair] Scan failed: {exception}");
            SetStatus("Scan failed. See Console.");
        }
    }

    [ContextMenu("Scan And Repair Incomplete Testing")]
    public void BeginRepair()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning(
                "[Testing Repair] Repair simulations require Play Mode. " +
                "Use the custom Inspector button 'Run Missing-Row Repair'.");
            return;
        }

        if (IsRunning)
        {
            Debug.LogWarning("[Testing Repair] A repair is already running.");
            return;
        }

        ResolveReferences();

        if (balancer == null)
        {
            Debug.LogError("[Testing Repair] GA_Balancer could not be resolved.");
            return;
        }

        if (modeManager == null || modeManager.balancerConfiguration == null)
        {
            Debug.LogError(
                "[Testing Repair] ModeManager/runtime BalancerConfiguration could not be resolved.");
            return;
        }

        if (!ValidateRepairContext(out string contextError))
        {
            Debug.LogError("[Testing Repair] Safety check failed: " + contextError);
            SetStatus("Repair blocked by scene/configuration safety check. See Console.");
            return;
        }

        SequentialBalancingExperimentRunner sequentialRunner =
            FindObjectsOfType<SequentialBalancingExperimentRunner>(true)
                .FirstOrDefault();

        if (sequentialRunner != null && sequentialRunner.IsRunning)
        {
            Debug.LogError(
                "[Testing Repair] Stop the sequential experiment before repairing " +
                "historical testing tables.");
            return;
        }

        if (balancer.IsAutomatedTestingActive)
        {
            Debug.LogError(
                "[Testing Repair] GA_Balancer is already running automated testing.");
            return;
        }

        List<RepairJob> jobs;
        try
        {
            jobs = BuildRepairJobs(true);
        }
        catch (Exception exception)
        {
            Debug.LogError(
                $"[Testing Repair] Could not build repair plan: {exception}");
            return;
        }

        if (!ValidateRepairJobs(jobs, out string jobError))
        {
            Debug.LogError("[Testing Repair] Repair plan failed safety validation: " + jobError);
            SetStatus("Repair blocked because the historical DNA does not match this scene.");
            return;
        }

        repairJobs.Clear();
        repairJobs.AddRange(jobs);
        LastScanJobCount = repairJobs.Count;

        if (repairJobs.Count == 0)
        {
            SetStatus(
                $"Nothing to repair: every safely repairable candidate is already " +
                $"at {targetRowsPerTable} rows.");
            return;
        }

        CaptureOriginalConfiguration();

        IsRunning = true;
        repairJobIndex = -1;
        activeJob = null;

        balancer.AutomatedTestingCompleted += HandleTemporaryTestingCompleted;

        SetStatus(
            $"Starting missing-row repair for {repairJobs.Count} candidate table(s).");

        StartNextRepairJob();
    }

    private void StartNextRepairJob()
    {
        if (!IsRunning)
            return;

        repairJobIndex++;

        if (repairJobIndex >= repairJobs.Count)
        {
            FinishRepair();
            return;
        }

        activeJob = repairJobs[repairJobIndex];

        int arithmeticCurrent = GetRowCount(
            activeJob.ArithmeticDatabase,
            activeJob.TableName);

        int maxMinCurrent = GetRowCount(
            activeJob.MaxMinDatabase,
            activeJob.TableName);

        // If a historical table has too many rows, preserve the earliest target rows
        // and delete only the newest rows (highest identity Id values). This handles
        // duplicate tail rows created by a restarted/overrun testing pass.
        if (arithmeticCurrent > targetRowsPerTable)
        {
            int rowsToTrim = arithmeticCurrent - targetRowsPerTable;
            TrimNewestRowsToTarget(
                activeJob.ArithmeticDatabase,
                activeJob.TableName,
                targetRowsPerTable);

            Debug.Log(
                $"[Testing Repair] Trimmed {rowsToTrim} newest Arithmetic row(s) from " +
                $"{activeJob.Root}.{activeJob.TableName}.");

            arithmeticCurrent = GetRowCount(
                activeJob.ArithmeticDatabase,
                activeJob.TableName);
        }

        if (maxMinCurrent > targetRowsPerTable)
        {
            int rowsToTrim = maxMinCurrent - targetRowsPerTable;
            TrimNewestRowsToTarget(
                activeJob.MaxMinDatabase,
                activeJob.TableName,
                targetRowsPerTable);

            Debug.Log(
                $"[Testing Repair] Trimmed {rowsToTrim} newest MaxMin row(s) from " +
                $"{activeJob.Root}.{activeJob.TableName}.");

            maxMinCurrent = GetRowCount(
                activeJob.MaxMinDatabase,
                activeJob.TableName);
        }

        if (arithmeticCurrent > targetRowsPerTable ||
            maxMinCurrent > targetRowsPerTable)
        {
            StopWithError(
                $"Could not trim {activeJob.Root}.{activeJob.TableName} to target. " +
                $"Arithmetic={arithmeticCurrent}, MaxMin={maxMinCurrent}, " +
                $"target={targetRowsPerTable}.");
            return;
        }

        int arithmeticMissing =
            Mathf.Max(0, targetRowsPerTable - arithmeticCurrent);
        int maxMinMissing =
            Mathf.Max(0, targetRowsPerTable - maxMinCurrent);

        if (arithmeticMissing == 0 && maxMinMissing == 0)
        {
            Debug.Log(
                $"[Testing Repair] {activeJob.Root}.{activeJob.TableName} " +
                "became complete before repair; skipping.");

            StartNextRepairJob();
            return;
        }

        int rowsPerBatch =
            balancer.environments != null && balancer.environments.Count > 0
                ? balancer.environments.Count
                : Mathf.Max(1, modeManager.balancerConfiguration.MaxRunCount);

        int maximumMissing = Mathf.Max(arithmeticMissing, maxMinMissing);

        // GA_Balancer writes one row per active environment. Round up so an odd
        // historical deficit (for example 52 missing with five environments) is
        // still repairable; only the required subset is copied afterwards.
        activeSimulationRows =
            Mathf.CeilToInt(maximumMissing / (float)rowsPerBatch) * rowsPerBatch;

        activeTempArithmeticDatabase =
            $"GBRepair_{Guid.NewGuid():N}_A";
        activeTempMaxMinDatabase =
            $"GBRepair_{Guid.NewGuid():N}_M";

        BalancerConfiguration config = modeManager.balancerConfiguration;
        config.TestingMaxReruns = activeSimulationRows;

        SetStatus(
            $"Repairing {repairJobIndex + 1}/{repairJobs.Count}: " +
            $"{activeJob.Root}.{activeJob.TableName} | " +
            $"Arithmetic {arithmeticCurrent}+{arithmeticMissing}, " +
            $"MaxMin {maxMinCurrent}+{maxMinMissing}. " +
            $"Generating {activeSimulationRows} paired temporary rows.");

        try
        {
            // One exact historical candidate is supplied, so the temporary run is
            // Candidate_01 regardless of the original historical candidate number.
            int sourceAttempt = Mathf.Max(
                1,
                activeJob.SourceAttemptIndex > 0
                    ? activeJob.SourceAttemptIndex
                    : activeJob.CandidateIndex);

            balancer.BeginAutomatedDualTesting(
                activeTempArithmeticDatabase,
                activeTempMaxMinDatabase,
                activeJob.SuccessDatabase,
                new[] { sourceAttempt },
                new[] { activeJob.CandidateGenes });
        }
        catch (Exception exception)
        {
            StopWithError(
                $"Could not start temporary repair simulation for " +
                $"{activeJob.TableName}: {exception}");
        }
    }

    private void HandleTemporaryTestingCompleted()
    {
        if (!IsRunning || activeJob == null)
            return;

        try
        {
            Dictionary<int, string> tempArithmeticTables =
                GetCandidateTableMap(activeTempArithmeticDatabase);
            Dictionary<int, string> tempMaxMinTables =
                GetCandidateTableMap(activeTempMaxMinDatabase);

            string tempArithmeticTable;
            string tempMaxMinTable;

            if (!tempArithmeticTables.TryGetValue(1, out tempArithmeticTable) ||
                !tempMaxMinTables.TryGetValue(1, out tempMaxMinTable))
            {
                throw new InvalidOperationException(
                    "Temporary paired testing did not create Candidate_01 in both " +
                    "repair databases.");
            }

            int tempArithmeticRows = GetRowCount(
                activeTempArithmeticDatabase,
                tempArithmeticTable);
            int tempMaxMinRows = GetRowCount(
                activeTempMaxMinDatabase,
                tempMaxMinTable);

            int arithmeticCurrent = GetRowCount(
                activeJob.ArithmeticDatabase,
                activeJob.TableName);
            int maxMinCurrent = GetRowCount(
                activeJob.MaxMinDatabase,
                activeJob.TableName);

            if (arithmeticCurrent > targetRowsPerTable ||
                maxMinCurrent > targetRowsPerTable)
            {
                throw new InvalidOperationException(
                    $"Historical counts changed beyond target while repair was " +
                    $"running. Arithmetic={arithmeticCurrent}, MaxMin={maxMinCurrent}.");
            }

            int arithmeticMissing =
                Mathf.Max(0, targetRowsPerTable - arithmeticCurrent);
            int maxMinMissing =
                Mathf.Max(0, targetRowsPerTable - maxMinCurrent);

            if (tempArithmeticRows < arithmeticMissing ||
                tempMaxMinRows < maxMinMissing)
            {
                throw new InvalidOperationException(
                    $"Temporary repair output is incomplete. " +
                    $"Arithmetic temp={tempArithmeticRows}, needed={arithmeticMissing}; " +
                    $"MaxMin temp={tempMaxMinRows}, needed={maxMinMissing}. " +
                    "No historical rows have been copied.");
            }

            // Copy each side independently. This safely handles unequal deficits,
            // e.g. Arithmetic 45/100 and MaxMin 50/100.
            if (arithmeticMissing > 0)
            {
                CopyRows(
                    activeTempArithmeticDatabase,
                    tempArithmeticTable,
                    activeJob.ArithmeticDatabase,
                    activeJob.TableName,
                    arithmeticMissing);
            }

            if (maxMinMissing > 0)
            {
                CopyRows(
                    activeTempMaxMinDatabase,
                    tempMaxMinTable,
                    activeJob.MaxMinDatabase,
                    activeJob.TableName,
                    maxMinMissing);
            }

            int arithmeticAfter = GetRowCount(
                activeJob.ArithmeticDatabase,
                activeJob.TableName);
            int maxMinAfter = GetRowCount(
                activeJob.MaxMinDatabase,
                activeJob.TableName);

            if (arithmeticAfter != targetRowsPerTable ||
                maxMinAfter != targetRowsPerTable)
            {
                throw new InvalidOperationException(
                    $"Post-copy verification failed for " +
                    $"{activeJob.Root}.{activeJob.TableName}: " +
                    $"Arithmetic={arithmeticAfter}, MaxMin={maxMinAfter}, " +
                    $"expected exactly {targetRowsPerTable}.");
            }

            Debug.Log(
                $"[Testing Repair] Verified {activeJob.Root}.{activeJob.TableName}: " +
                $"Arithmetic={arithmeticAfter}, MaxMin={maxMinAfter}.");

            if (deleteSuccessfulTemporaryDatabases)
            {
                DropDatabaseIfExists(activeTempArithmeticDatabase);
                DropDatabaseIfExists(activeTempMaxMinDatabase);
            }

            activeTempArithmeticDatabase = null;
            activeTempMaxMinDatabase = null;

            // Allow GA_Balancer's completion stack to fully unwind before the next
            // temporary test starts. This prevents the old completion call from
            // overwriting the next job's testing state.
            StartCoroutine(StartNextJobDeferred());
        }
        catch (Exception exception)
        {
            StopWithError(
                $"Repair verification/copy failed for {activeJob.TableName}: " +
                exception);
        }
    }

    private IEnumerator StartNextJobDeferred()
    {
        yield return null;
        yield return null;
        StartNextRepairJob();
    }

    private List<RepairJob> BuildRepairJobs(bool logDetails)
    {
        string prefixFilter = NormalizeDatabasePrefix(ResolveDatabasePrefixFilter());

        if (string.IsNullOrWhiteSpace(prefixFilter))
        {
            throw new InvalidOperationException(
                "Testing repair requires a non-empty database family. Set Database " +
                "Name Prefix Filter or load the scene/configuration that owns the " +
                "historical databases. Refusing to scan every LocalDB database.");
        }

        List<string> databaseNames = GetDatabaseNames();

        var roots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (string database in databaseNames)
        {
            if (!database.EndsWith(
                    ArithmeticSuffix,
                    StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            string root = database.Substring(
                0,
                database.Length - ArithmeticSuffix.Length);

            if (!string.IsNullOrWhiteSpace(prefixFilter) &&
                !root.StartsWith(prefixFilter, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            roots.Add(root);
        }

        var jobs = new List<RepairJob>();

        foreach (string root in roots.OrderBy(value => value, StringComparer.OrdinalIgnoreCase))
        {
            string arithmeticDatabase = root + ArithmeticSuffix;
            string maxMinDatabase = root + MaxMinSuffix;
            string balancingDatabase = root + BalancingSuffix;
            string successDatabase = balancingDatabase + SuccessSuffix;

            if (!DatabaseExists(arithmeticDatabase) ||
                !DatabaseExists(maxMinDatabase))
            {
                if (logDetails)
                {
                    Debug.LogWarning(
                        $"[Testing Repair] Skipping {root}: both paired testing " +
                        "databases are required.");
                }
                continue;
            }

            Dictionary<int, string> arithmeticTables =
                GetCandidateTableMap(arithmeticDatabase);
            Dictionary<int, string> maxMinTables =
                GetCandidateTableMap(maxMinDatabase);

            List<SequentialExperimentResult> historicalResults =
                LoadHistoricalResults(balancingDatabase, logDetails);

            IEnumerable<int> candidateIndices =
                arithmeticTables.Keys
                    .Union(maxMinTables.Keys)
                    .Distinct()
                    .OrderBy(index => index);

            foreach (int candidateIndex in candidateIndices)
            {
                string arithmeticTable;
                string maxMinTable;

                if (!arithmeticTables.TryGetValue(candidateIndex, out arithmeticTable) ||
                    !maxMinTables.TryGetValue(candidateIndex, out maxMinTable))
                {
                    if (logDetails)
                    {
                        Debug.LogWarning(
                            $"[Testing Repair] {root} Candidate_{candidateIndex:D2} " +
                            "exists in only one paired testing database. It is skipped " +
                            "because the missing table schema will not be guessed.");
                    }
                    continue;
                }

                if (!string.Equals(
                        arithmeticTable,
                        maxMinTable,
                        StringComparison.OrdinalIgnoreCase))
                {
                    if (logDetails)
                    {
                        Debug.LogWarning(
                            $"[Testing Repair] {root} Candidate_{candidateIndex:D2} " +
                            $"has mismatched table names '{arithmeticTable}' and " +
                            $"'{maxMinTable}'. Skipping.");
                    }
                    continue;
                }

                int arithmeticRows = GetRowCount(
                    arithmeticDatabase,
                    arithmeticTable);
                int maxMinRows = GetRowCount(
                    maxMinDatabase,
                    maxMinTable);

                int arithmeticMissing = Mathf.Max(0, targetRowsPerTable - arithmeticRows);
                int maxMinMissing = Mathf.Max(0, targetRowsPerTable - maxMinRows);
                int arithmeticExcess = Mathf.Max(0, arithmeticRows - targetRowsPerTable);
                int maxMinExcess = Mathf.Max(0, maxMinRows - targetRowsPerTable);

                if (arithmeticMissing == 0 && maxMinMissing == 0 &&
                    arithmeticExcess == 0 && maxMinExcess == 0)
                {
                    continue;
                }

                bool needsSimulation = arithmeticMissing > 0 || maxMinMissing > 0;

                SequentialExperimentResult candidateResult = null;
                float[] genes = null;

                // Exact historical DNA is needed only when we must generate new rows.
                // A trim-only job never launches a simulation, so it can safely proceed
                // without candidate DNA.
                if (needsSimulation)
                {
                    candidateResult = ResolveHistoricalCandidateResult(
                        historicalResults,
                        candidateIndex,
                        root,
                        logDetails);

                    if (candidateResult != null &&
                        !string.IsNullOrWhiteSpace(candidateResult.CandidateGenesJson))
                    {
                        try
                        {
                            genes = JsonConvert.DeserializeObject<float[]>(
                                candidateResult.CandidateGenesJson);
                        }
                        catch (Exception exception)
                        {
                            if (logDetails)
                            {
                                Debug.LogWarning(
                                    $"[Testing Repair] Could not deserialize genes for " +
                                    $"{root} Candidate_{candidateIndex:D2}: " +
                                    exception.Message);
                            }
                        }
                    }

                    if (genes == null || genes.Length == 0)
                    {
                        if (logDetails)
                        {
                            string reason = requireHistoricalCandidateGenes
                                ? "required historical candidate genes were not found"
                                : "the exact historical candidate genes are unavailable";

                            Debug.LogWarning(
                                $"[Testing Repair] Skipping {root}.{arithmeticTable}: " +
                                reason + ". Repair will not guess DNA.");
                        }
                        continue;
                    }
                }

                jobs.Add(
                    new RepairJob
                    {
                        Root = root,
                        ArithmeticDatabase = arithmeticDatabase,
                        MaxMinDatabase = maxMinDatabase,
                        BalancingDatabase = balancingDatabase,
                        SuccessDatabase = successDatabase,
                        TableName = arithmeticTable,
                        CandidateIndex = candidateIndex,
                        SourceAttemptIndex = candidateResult != null
                            ? candidateResult.AttemptIndex
                            : candidateIndex,
                        CandidateGenes = genes,
                        ArithmeticRowsBefore = arithmeticRows,
                        MaxMinRowsBefore = maxMinRows,
                        ArithmeticMissing = arithmeticMissing,
                        MaxMinMissing = maxMinMissing,
                        ArithmeticExcess = arithmeticExcess,
                        MaxMinExcess = maxMinExcess
                    });

                if (logDetails)
                {
                    string arithmeticPlan = arithmeticExcess > 0
                        ? $"{arithmeticRows}-{arithmeticExcess}"
                        : $"{arithmeticRows}+{arithmeticMissing}";
                    string maxMinPlan = maxMinExcess > 0
                        ? $"{maxMinRows}-{maxMinExcess}"
                        : $"{maxMinRows}+{maxMinMissing}";

                    Debug.Log(
                        $"[Testing Repair] Planned {root}.{arithmeticTable}: " +
                        $"Arithmetic {arithmeticPlan}, MaxMin {maxMinPlan}.");
                }
            }
        }

        return jobs;
    }

    private static SequentialExperimentResult ResolveHistoricalCandidateResult(
        List<SequentialExperimentResult> historicalResults,
        int candidateIndex,
        string root,
        bool logDetails)
    {
        List<SequentialExperimentResult> candidates =
            (historicalResults ?? new List<SequentialExperimentResult>())
                .Where(result =>
                    result != null &&
                    result.Balanced &&
                    result.CandidateIndex == candidateIndex &&
                    !string.IsNullOrWhiteSpace(result.CandidateGenesJson))
                .OrderByDescending(result => result.CompletedUtc)
                .ToList();

        if (candidates.Count == 0)
            return null;

        List<string> distinctGeneVectors = candidates
            .Select(result => result.CandidateGenesJson.Trim())
            .Distinct(StringComparer.Ordinal)
            .ToList();

        if (distinctGeneVectors.Count > 1)
        {
            if (logDetails)
            {
                Debug.LogWarning(
                    $"[Testing Repair] {root} Candidate_{candidateIndex:D2} has " +
                    "multiple different historical gene vectors. It is skipped " +
                    "rather than guessing which DNA produced the existing rows.");
            }
            return null;
        }

        return candidates[0];
    }

    private static Dictionary<int, string> GetCandidateTableMap(string database)
    {
        var result = new Dictionary<int, string>();

        foreach (string table in GetTableNames(database))
        {
            Match match = CandidateTableRegex.Match(table);
            if (!match.Success)
                continue;

            int candidateIndex;
            if (!int.TryParse(match.Groups["index"].Value, out candidateIndex) ||
                candidateIndex < 1)
            {
                continue;
            }

            if (!result.ContainsKey(candidateIndex))
                result[candidateIndex] = table;
        }

        return result;
    }

    private static List<SequentialExperimentResult> LoadHistoricalResults(
        string balancingDatabase,
        bool logDetails)
    {
        string safeDatabaseName = SanitiseFilePart(balancingDatabase);
        string path = Path.Combine(
            Application.persistentDataPath,
            $"{safeDatabaseName}_SequentialAutomationSummary.jsonl");

        var results = new List<SequentialExperimentResult>();

        if (!File.Exists(path))
        {
            if (logDetails)
            {
                Debug.LogWarning(
                    $"[Testing Repair] Historical summary not found: {path}");
            }
            return results;
        }

        int lineNumber = 0;
        foreach (string rawLine in File.ReadLines(path))
        {
            lineNumber++;
            string line = rawLine == null ? null : rawLine.Trim();

            if (string.IsNullOrWhiteSpace(line))
                continue;

            try
            {
                SequentialExperimentResult result =
                    JsonConvert.DeserializeObject<SequentialExperimentResult>(line);

                if (result != null)
                    results.Add(result);
            }
            catch (Exception exception)
            {
                if (logDetails)
                {
                    Debug.LogWarning(
                        $"[Testing Repair] Ignoring malformed summary line " +
                        $"{lineNumber} in {path}: {exception.Message}");
                }
            }
        }

        return results;
    }

    private string ResolveDatabasePrefixFilter()
    {
        if (!string.IsNullOrWhiteSpace(databaseNamePrefixFilter))
            return NormalizeDatabasePrefix(databaseNamePrefixFilter);

        ResolveReferences();

        BalancerConfiguration config =
            modeManager != null
                ? modeManager.balancerConfiguration
                : null;

        if (config != null && !string.IsNullOrWhiteSpace(config.DatabaseName))
            return NormalizeDatabasePrefix(config.DatabaseName);

        return string.Empty;
    }

    private static string NormalizeDatabasePrefix(string value)
    {
        return string.IsNullOrWhiteSpace(value)
            ? string.Empty
            : value.Trim().TrimEnd('_');
    }

    private bool ValidateRepairContext(out string error)
    {
        error = null;

        Scene activeScene = SceneManager.GetActiveScene();
        string activeSceneName = activeScene.name ?? string.Empty;

        string expectedScene = ExplicitRepairLaunchRequested
            ? (RequestedRepairSceneName ?? string.Empty)
            : activeSceneName;

        string expectedPrefix = ExplicitRepairLaunchRequested
            ? NormalizeDatabasePrefix(RequestedRepairDatabasePrefix)
            : NormalizeDatabasePrefix(ResolveDatabasePrefixFilter());

        if (string.IsNullOrWhiteSpace(expectedScene))
        {
            error = "The repair launch did not identify an expected Unity scene.";
            return false;
        }

        if (!string.Equals(
                activeSceneName,
                expectedScene,
                StringComparison.Ordinal))
        {
            error =
                $"Repair was queued for scene '{expectedScene}', but the active " +
                $"scene is '{activeSceneName}'. No SQL changes were made.";
            return false;
        }

        if (balancer == null || balancer.gameObject.scene != activeScene)
        {
            error =
                $"The resolved GA_Balancer does not belong to active scene " +
                $"'{activeSceneName}'.";
            return false;
        }

        if (modeManager == null || modeManager.gameObject.scene != activeScene)
        {
            error =
                $"The resolved ModeManager does not belong to active scene " +
                $"'{activeSceneName}'.";
            return false;
        }

        BalancerConfiguration config = modeManager.balancerConfiguration;
        if (config == null)
        {
            error = "The active scene has no runtime BalancerConfiguration.";
            return false;
        }

        string activeConfigPrefix = NormalizeDatabasePrefix(config.DatabaseName);
        if (string.IsNullOrWhiteSpace(expectedPrefix))
        {
            error = "The repair launch did not identify an expected database family.";
            return false;
        }

        if (!string.Equals(
                activeConfigPrefix,
                expectedPrefix,
                StringComparison.OrdinalIgnoreCase))
        {
            error =
                $"Repair is locked to database family '{expectedPrefix}', but the " +
                $"active scene configuration uses '{activeConfigPrefix}'. No SQL " +
                "changes were made.";
            return false;
        }

        if (balancer.environments == null || balancer.environments.Count == 0)
        {
            error = "The active GA_Balancer has no testing environments.";
            return false;
        }

        bool hasWrongSceneEnvironment = balancer.environments
            .Any(environment =>
                environment == null || environment.scene != activeScene);

        if (hasWrongSceneEnvironment)
        {
            error =
                "At least one GA_Balancer environment is null or belongs to a " +
                "different scene. Repair was blocked.";
            return false;
        }

        Debug.Log(
            $"[Testing Repair] Safety lock passed: scene='{activeSceneName}', " +
            $"database family='{expectedPrefix}', environments={balancer.environments.Count}.");

        return true;
    }

    private bool ValidateRepairJobs(
        IReadOnlyList<RepairJob> jobs,
        out string error)
    {
        error = null;

        if (jobs == null || jobs.Count == 0)
            return true;

        if (balancer == null || balancer.balancerManager == null ||
            balancer.balancerManager.combinedIndexs == null)
        {
            error =
                "BalancerManager gene mappings are unavailable in the active scene.";
            return false;
        }

        int expectedGeneCount = balancer.balancerManager.combinedIndexs.Count;
        if (expectedGeneCount <= 0)
        {
            error = "The active scene has zero configured gene mappings.";
            return false;
        }

        foreach (RepairJob job in jobs)
        {
            if (job == null)
            {
                error = "A repair job is null.";
                return false;
            }

            bool needsSimulation = job.ArithmeticMissing > 0 || job.MaxMinMissing > 0;
            if (!needsSimulation)
                continue;

            if (job.CandidateGenes == null)
            {
                error = "A repair job that needs new simulations is missing its historical candidate DNA.";
                return false;
            }

            if (job.CandidateGenes.Length != expectedGeneCount)
            {
                error =
                    $"{job.Root}.{job.TableName} has {job.CandidateGenes.Length} " +
                    $"historical genes, but active scene '{SceneManager.GetActiveScene().name}' " +
                    $"expects {expectedGeneCount}. This usually means the wrong scene " +
                    "or configuration is loaded.";
                return false;
            }
        }

        return true;
    }

    private void ResolveReferences()
    {
        if (balancer == null)
            balancer = FindObjectsOfType<GA_Balancer>(true).FirstOrDefault();

        if (modeManager == null)
            modeManager = FindObjectsOfType<ModeManager>(true).FirstOrDefault();

        if (modeManager == null && balancer != null)
            modeManager = balancer.modeManager;
    }

    private void CaptureOriginalConfiguration()
    {
        if (originalStateCaptured || modeManager == null ||
            modeManager.balancerConfiguration == null)
        {
            return;
        }

        BalancerConfiguration config = modeManager.balancerConfiguration;

        originalTestingMaxReruns = config.TestingMaxReruns;
        originalDatabaseNameGenerated = config.DatabaseNameGenerated;
        originalSelectDatabase = config.SelectDatabase;
        originalAggregationMethod = config.MultiObjectiveEvaluationMethod;
        originalBalancingMode = config.BalancingMode;
        originalRuntimeMode = modeManager.balancingMode;
        originalAutoPlay = balancer != null && balancer.autoPlay;
        originalStateCaptured = true;
    }

    private void RestoreOriginalConfiguration()
    {
        if (!originalStateCaptured || modeManager == null ||
            modeManager.balancerConfiguration == null)
        {
            return;
        }

        BalancerConfiguration config = modeManager.balancerConfiguration;

        config.TestingMaxReruns = originalTestingMaxReruns;
        config.DatabaseNameGenerated = originalDatabaseNameGenerated;
        config.SelectDatabase = originalSelectDatabase;
        config.MultiObjectiveEvaluationMethod = originalAggregationMethod;
        config.BalancingMode = originalBalancingMode;
        modeManager.balancingMode = originalRuntimeMode;

        if (balancer != null)
            balancer.autoPlay = originalAutoPlay;

        originalStateCaptured = false;
    }

    private void FinishRepair()
    {
        Unsubscribe();
        RestoreOriginalConfiguration();

        IsRunning = false;
        activeJob = null;
        activeTempArithmeticDatabase = null;
        activeTempMaxMinDatabase = null;

        SetStatus(
            $"Repair complete. Verified {repairJobs.Count} candidate table(s) " +
            $"at exactly {targetRowsPerTable} Arithmetic and MaxMin rows.");
    }

    private void StopWithError(string message)
    {
        Debug.LogError("[Testing Repair] " + message);

        if (balancer != null && balancer.IsAutomatedTestingActive)
            balancer.CancelAutomatedOperation();

        Unsubscribe();
        RestoreOriginalConfiguration();

        IsRunning = false;
        activeJob = null;

        // Failed GBRepair_* databases are intentionally left in SQL so their row
        // counts can be inspected. They are not matched by the normal experiment
        // prefix filter and therefore will not be treated as historical results.
        SetStatus(
            "Repair stopped. Historical target tables were not intentionally " +
            "overfilled; see Console and any GBRepair_* databases for diagnostics.");
    }

    private void Unsubscribe()
    {
        if (balancer != null)
            balancer.AutomatedTestingCompleted -= HandleTemporaryTestingCompleted;
    }

    private void SetStatus(string message)
    {
        LastStatus = message ?? string.Empty;
        Debug.Log("[Testing Repair] " + LastStatus);
    }

    // ---------------------------------------------------------------------
    // Standalone SQL helpers. These replace the GetRowCount/GetDatabaseNames/
    // GetTableNames/DatabaseExists methods that the previous repair file
    // incorrectly expected CreateDatabaseTables to provide.
    // ---------------------------------------------------------------------

    private static SqlConnection OpenMasterConnection()
    {
        Environment.SetEnvironmentVariable(
            "DOTNET_SYSTEM_GLOBALIZATION_INVARIANT",
            "true");
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

        var connection = new SqlConnection(MasterConnectionString);
        connection.Open();
        return connection;
    }

    private static List<string> GetDatabaseNames()
    {
        var result = new List<string>();

        using (SqlConnection connection = OpenMasterConnection())
        using (SqlCommand command = new SqlCommand(
            "SELECT [name] FROM sys.databases WHERE database_id > 4 ORDER BY [name]",
            connection))
        using (SqlDataReader reader = command.ExecuteReader())
        {
            while (reader.Read())
                result.Add(reader.GetString(0));
        }

        return result;
    }

    private static bool DatabaseExists(string database)
    {
        using (SqlConnection connection = OpenMasterConnection())
        using (SqlCommand command = new SqlCommand(
            "SELECT COUNT(*) FROM sys.databases WHERE [name] = @name",
            connection))
        {
            command.Parameters.AddWithValue("@name", database);
            return Convert.ToInt32(command.ExecuteScalar()) > 0;
        }
    }

    private static List<string> GetTableNames(string database)
    {
        if (!DatabaseExists(database))
            return new List<string>();

        var result = new List<string>();

        using (SqlConnection connection = OpenMasterConnection())
        {
            connection.ChangeDatabase(database);

            using (SqlCommand command = new SqlCommand(
                "SELECT [name] FROM sys.tables " +
                "WHERE schema_id = SCHEMA_ID('dbo') ORDER BY [name]",
                connection))
            using (SqlDataReader reader = command.ExecuteReader())
            {
                while (reader.Read())
                    result.Add(reader.GetString(0));
            }
        }

        return result;
    }

    private static int GetRowCount(string database, string table)
    {
        if (!DatabaseExists(database))
            throw new InvalidOperationException(
                $"Database '{database}' does not exist.");

        using (SqlConnection connection = OpenMasterConnection())
        {
            connection.ChangeDatabase(database);

            string sql =
                $"SELECT COUNT_BIG(*) FROM {QuoteIdentifier("dbo")}." +
                $"{QuoteIdentifier(table)}";

            using (SqlCommand command = new SqlCommand(sql, connection))
            {
                long count = Convert.ToInt64(command.ExecuteScalar());

                if (count > int.MaxValue)
                    throw new OverflowException(
                        $"Row count for {database}.{table} exceeds Int32 range.");

                return (int)count;
            }
        }
    }

    private static List<string> GetColumnNames(string database, string table)
    {
        var result = new List<string>();

        using (SqlConnection connection = OpenMasterConnection())
        {
            connection.ChangeDatabase(database);

            const string sql =
                "SELECT COLUMN_NAME FROM INFORMATION_SCHEMA.COLUMNS " +
                "WHERE TABLE_SCHEMA = 'dbo' AND TABLE_NAME = @table " +
                "ORDER BY ORDINAL_POSITION";

            using (SqlCommand command = new SqlCommand(sql, connection))
            {
                command.Parameters.AddWithValue("@table", table);

                using (SqlDataReader reader = command.ExecuteReader())
                {
                    while (reader.Read())
                        result.Add(reader.GetString(0));
                }
            }
        }

        return result;
    }

    private static void TrimNewestRowsToTarget(
        string database,
        string table,
        int targetRows)
    {
        if (targetRows < 0)
            throw new ArgumentOutOfRangeException(nameof(targetRows));

        int currentRows = GetRowCount(database, table);
        int rowsToDelete = currentRows - targetRows;

        if (rowsToDelete <= 0)
            return;

        List<string> columns = GetColumnNames(database, table);
        if (!columns.Any(column =>
                string.Equals(column, "Id", StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidOperationException(
                $"Cannot safely trim {database}.{table}: the table has no Id column " +
                "for identifying the newest rows.");
        }

        string sql =
            $"DELETE FROM {QuoteIdentifier(database)}.{QuoteIdentifier("dbo")}." +
            $"{QuoteIdentifier(table)} WHERE {QuoteIdentifier("Id")} IN (" +
            $"SELECT TOP (@rows) {QuoteIdentifier("Id")} FROM " +
            $"{QuoteIdentifier(database)}.{QuoteIdentifier("dbo")}.{QuoteIdentifier(table)} " +
            $"ORDER BY {QuoteIdentifier("Id")} DESC);";

        using (SqlConnection connection = OpenMasterConnection())
        using (SqlTransaction transaction = connection.BeginTransaction())
        using (SqlCommand command = new SqlCommand(sql, connection, transaction))
        {
            command.Parameters.AddWithValue("@rows", rowsToDelete);

            try
            {
                int deleted = command.ExecuteNonQuery();
                if (deleted != rowsToDelete)
                {
                    throw new InvalidOperationException(
                        $"Expected to trim {rowsToDelete} row(s) from {database}.{table}, " +
                        $"but SQL reported {deleted} deleted row(s).");
                }

                transaction.Commit();
            }
            catch
            {
                try
                {
                    transaction.Rollback();
                }
                catch
                {
                    // Preserve the original trim exception.
                }

                throw;
            }
        }

        int after = GetRowCount(database, table);
        if (after != targetRows)
        {
            throw new InvalidOperationException(
                $"Trim verification failed for {database}.{table}: " +
                $"row count is {after}, expected {targetRows}.");
        }
    }

    private static void CopyRows(
        string sourceDatabase,
        string sourceTable,
        string targetDatabase,
        string targetTable,
        int rowsToCopy)
    {
        if (rowsToCopy <= 0)
            return;

        List<string> sourceColumns = GetColumnNames(sourceDatabase, sourceTable);
        List<string> targetColumns = GetColumnNames(targetDatabase, targetTable);

        var sourceSet = new HashSet<string>(
            sourceColumns,
            StringComparer.OrdinalIgnoreCase);

        List<string> copyColumns = targetColumns
            .Where(column =>
                !string.Equals(column, "Id", StringComparison.OrdinalIgnoreCase) &&
                sourceSet.Contains(column))
            .ToList();

        if (copyColumns.Count == 0)
        {
            throw new InvalidOperationException(
                $"No compatible non-identity columns exist between " +
                $"{sourceDatabase}.{sourceTable} and " +
                $"{targetDatabase}.{targetTable}.");
        }

        string columnList = string.Join(
            ", ",
            copyColumns.Select(QuoteIdentifier));

        bool sourceHasId = sourceColumns.Any(column =>
            string.Equals(column, "Id", StringComparison.OrdinalIgnoreCase));

        string orderBy = sourceHasId
            ? " ORDER BY " + QuoteIdentifier("Id") + " ASC"
            : string.Empty;

        string sql =
            $"INSERT INTO {QuoteIdentifier(targetDatabase)}." +
            $"{QuoteIdentifier("dbo")}.{QuoteIdentifier(targetTable)} " +
            $"({columnList}) " +
            $"SELECT TOP (@rows) {columnList} FROM " +
            $"{QuoteIdentifier(sourceDatabase)}.{QuoteIdentifier("dbo")}." +
            $"{QuoteIdentifier(sourceTable)}{orderBy};";

        using (SqlConnection connection = OpenMasterConnection())
        using (SqlTransaction transaction = connection.BeginTransaction())
        using (SqlCommand command = new SqlCommand(sql, connection, transaction))
        {
            command.Parameters.AddWithValue("@rows", rowsToCopy);

            try
            {
                int inserted = command.ExecuteNonQuery();

                if (inserted != rowsToCopy)
                {
                    throw new InvalidOperationException(
                        $"Expected to copy {rowsToCopy} row(s), but SQL reported " +
                        $"{inserted} inserted row(s).");
                }

                transaction.Commit();
            }
            catch
            {
                try
                {
                    transaction.Rollback();
                }
                catch
                {
                    // Preserve the original copy exception.
                }

                throw;
            }
        }
    }

    private static void DropDatabaseIfExists(string database)
    {
        if (string.IsNullOrWhiteSpace(database))
            return;

        using (SqlConnection connection = OpenMasterConnection())
        {
            string quotedDatabase = QuoteIdentifier(database);

            string sql =
                "IF DB_ID(@databaseName) IS NOT NULL BEGIN " +
                $"ALTER DATABASE {quotedDatabase} SET SINGLE_USER WITH ROLLBACK IMMEDIATE; " +
                $"DROP DATABASE {quotedDatabase}; END";

            using (SqlCommand command = new SqlCommand(sql, connection))
            {
                command.Parameters.AddWithValue("@databaseName", database);
                command.ExecuteNonQuery();
            }
        }
    }

    private static string QuoteIdentifier(string identifier)
    {
        if (identifier == null)
            throw new ArgumentNullException(nameof(identifier));

        return "[" + identifier.Replace("]", "]]") + "]";
    }

    private static string SanitiseFilePart(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return "Results";

        return new string(
            value.Select(character =>
                    char.IsLetterOrDigit(character) ||
                    character == '_' ||
                    character == '-'
                        ? character
                        : '_')
                .ToArray());
    }
}

#if UNITY_EDITOR
[UnityEditor.CustomEditor(typeof(SequentialTestingRepairRunner))]
public sealed class SequentialTestingRepairRunnerEditor : UnityEditor.Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        var runner = (SequentialTestingRepairRunner)target;

        UnityEditor.EditorGUILayout.Space(10f);
        UnityEditor.EditorGUILayout.LabelField(
            "Historical Testing Repair",
            UnityEditor.EditorStyles.boldLabel);

        UnityEditor.EditorGUILayout.HelpBox(
            "Scan first. The scan only reads SQL. Repair uses the exact historical " +
            "candidate DNA, trims any rows above the target by deleting the newest " +
            "(highest-Id) rows, generates paired Arithmetic/MaxMin rows in temporary " +
            "GBRepair_* databases for deficits, copies only the missing rows, then " +
            "verifies the historical tables reach the target exactly. The repair launch is locked " +
            "to the current Unity scene and database family before Play Mode begins.",
            UnityEditor.MessageType.Info);

        UnityEditor.EditorGUILayout.LabelField(
            "Current scene",
            UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);

        if (GUILayout.Button("Scan Incomplete Testing (No Changes)", GUILayout.Height(28f)))
        {
            runner.ScanIncompleteTesting();
            UnityEditor.EditorUtility.SetDirty(runner);
        }

        if (!Application.isPlaying)
        {
            if (GUILayout.Button("Run Missing-Row Repair", GUILayout.Height(32f)))
            {
                runner.QueueRepairWhenPlayModeBegins();

                UnityEditor.EditorApplication.delayCall += () =>
                {
                    if (!UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode)
                        UnityEditor.EditorApplication.isPlaying = true;
                };
            }
        }
        else
        {
            using (new UnityEditor.EditorGUI.DisabledScope(runner.IsRunning))
            {
                if (GUILayout.Button("Run Missing-Row Repair", GUILayout.Height(32f)))
                    runner.BeginRepair();
            }
        }

        UnityEditor.EditorGUILayout.Space(6f);
        UnityEditor.EditorGUILayout.LabelField(
            "Last scan jobs",
            runner.LastScanJobCount.ToString());
        UnityEditor.EditorGUILayout.LabelField(
            "Status",
            string.IsNullOrWhiteSpace(runner.LastStatus)
                ? "-"
                : runner.LastStatus,
            UnityEditor.EditorStyles.wordWrappedLabel);
    }
}
#endif