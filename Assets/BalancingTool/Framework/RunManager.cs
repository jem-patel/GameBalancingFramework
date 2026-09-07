using GameBalancer.Framework;
using Newtonsoft.Json.Linq;
using System.Collections.Generic;
using UnityEngine;

public class RunManager : MonoBehaviour
{
    private static RunManager instance;
    public static BalancerConfiguration balancerConfiguration;
    public static ModeManager modeManager;
    public int run = 1;
    public int testRun = 1;
    public int totalAttempts = 0;
    public int successfulCandidates = 0;
    public int concurrentFailures = 0;

    private void Awake()
    {
        if (instance == null)
        {
            instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private static bool IsManualBalancingActive()
    {
        ManualBalanceRunRequest request = ManualBalanceSessionStore.LoadRequest();
        return request != null && request.Active;
    }

    private void Start()
    {
        if (IsManualBalancingActive())
        {
            Debug.Log(
                "[RunManager] Manual balancing active; normal database initialisation skipped.");
            return;
        }

        // ModeManager creates its runtime BalancerConfiguration in Awake().
        // Resolve it here, after every scene object's Awake has completed, rather
        // than relying on another component to populate these static references.
        ResolveModeManagerConfiguration();

        // Only the Sequential Runner's explicit Run/Resume button may suppress
        // normal database creation. We deliberately do NOT search for a runner
        // component: its existence/enabled/configured state is irrelevant.
        if (SequentialBalancingExperimentRunner.ExplicitSequentialLaunchRequested)
        {
            Debug.Log("[RunManager] Explicit sequential launch owns database initialisation.");
            return;
        }

        if (modeManager == null)
        {
            Debug.LogError("[RunManager] No ModeManager was found in the loaded scene; database initialisation was skipped.");
            return;
        }

        if (balancerConfiguration == null)
        {
            Debug.LogError("[RunManager] ModeManager has no runtime BalancerConfiguration; database initialisation was skipped.");
            return;
        }

        if (modeManager.balancingMode ==
            ModeManager.BalancingMode.BALANCING)
        {
            Debug.Log("[RunManager] BALANCING database creation is owned by GA_Balancer.");
        }
        else if (modeManager.balancingMode ==
                 ModeManager.BalancingMode.TESTING)
        {
            Debug.Log("[RunManager] TESTING database creation is owned by GA_Balancer.");
        }
    }

    private static void ResolveModeManagerConfiguration()
    {
        // Refresh the reference when entering/reloading a scene. This is important
        // because RunManager survives scene loads via DontDestroyOnLoad.
        ModeManager sceneModeManager = Object.FindObjectOfType<ModeManager>(true);

        if (sceneModeManager != null)
            modeManager = sceneModeManager;

        balancerConfiguration = modeManager != null
            ? modeManager.RuntimeConfiguration
            : null;
    }

    public static RunManager GetInstance()
    {
        return instance;
    }

    public void InitBalanacingDatabase()
    {
        if (IsManualBalancingActive())
        {
            Debug.Log(
                "[RunManager] Manual balancing active; BALANCING database creation skipped.");
            return;
        }

        string mode = balancerConfiguration.FrameworkMode;
        string sentenceCaseMode = char.ToUpper(mode[0]) + mode.Substring(1).ToLower();
        // Determine base table name
        string baseTableName = balancerConfiguration.OverrideTableName && !string.IsNullOrEmpty(balancerConfiguration.CustomTableName)
            ? balancerConfiguration.CustomTableName
            : sentenceCaseMode;

        string runId = run.ToString("D2");
        string db = balancerConfiguration.DatabaseNameGenerated;
        string db1 = balancerConfiguration.DatabaseNameGenerated + "_Successes";

        // Final dynamic table names
        string table_AllResults = baseTableName + "_" + runId + "_AllResults";
        //string table_BestResults = baseTableName + "_" + runId + "_BestResults";
        //string table_Results = baseTableName + "_" + runId + "_Results";

        // Schema object for structure (from config)
        JObject schemaRow = GenerateSchemaFromBalancerConfig();

        // Ensure all tables are created
        CreateDatabaseTables.EnsureTableReady(db, table_AllResults, schemaRow, balancerConfiguration.GeneratedParameterPrecison);
        //CreateDatabaseTables.EnsureTableReady(db, table_BestResults, schemaRow, balancerConfiguration.GeneratedParameterPrecison);
        //CreateDatabaseTables.EnsureTableReady(db, table_Results, schemaRow, balancerConfiguration.GeneratedParameterPrecison);

        CreateDatabaseTables.EnsureTableReady(db1, table_AllResults, schemaRow, balancerConfiguration.GeneratedParameterPrecison);
    }


    public void InitTestingDatabase()
    {
        if (IsManualBalancingActive())
        {
            Debug.Log(
                "[RunManager] Manual balancing active; TESTING database creation skipped.");
            return;
        }

        string mode = balancerConfiguration.FrameworkMode;
        string sentenceCaseMode = char.ToUpper(mode[0]) + mode.Substring(1).ToLower();
        // Determine base table name
        string baseTableName = balancerConfiguration.OverrideTableName && !string.IsNullOrEmpty(balancerConfiguration.CustomTableName)
            ? balancerConfiguration.CustomTableName
            : sentenceCaseMode;

        string db = balancerConfiguration.DatabaseNameGenerated;


        // Match the table name construction from ProcessResultsAsync
        string table = baseTableName + "_Candidate_" + testRun.ToString("D2");

        JObject schemaRow = GenerateSchemaFromBalancerConfig();


        CreateDatabaseTables.EnsureTableReady(db, table, schemaRow, balancerConfiguration.GeneratedParameterPrecison);
    }

    private JObject GenerateSchemaFromBalancerConfig()
    {
        List<string> resultNames = new List<string>();
        List<float> resultValues = new List<float>();

        //Variables
        foreach (var group in balancerConfiguration.balancerConfigItemGroupData)
        {
            foreach (var item in group.balancerConfigItemData)
            {
                resultNames.Add(item.watchVariable);
                resultValues.Add(0f); // dummy
            }
        }

        // Objctives
        foreach (var group in balancerConfiguration.balancerConfigObjectiveItemGroupData)
        {
            foreach (var objectiveItem in group.balancerConfigObjectiveItemData)
            {
                // In Sequence-Objective mode, always include objective columns
                if (!objectiveItem.enabled &&
                    !balancerConfiguration.BalancingMode.Contains("Sequence-Objective"))
                    continue;

                resultNames.Add(objectiveItem.objectiveVariableName);
                resultValues.Add(0f);
            }
        }

        //Add ObjectiveIndex when in Sequence-Objective mode
        if (balancerConfiguration.BalancingMode.Contains("Sequence-Objective"))
        {
            resultNames.Add("ObjectiveIndex");
            resultValues.Add(0f);
        }

        // Metrics
        resultNames.Add("elapsedTimeForRuns");
        resultValues.Add(0f);

        resultNames.Add("EvaluationScore");
        resultValues.Add(0f);

        // Build JObject
        JObject row = new JObject();
        for (int i = 0; i < resultNames.Count; i++)
            row[resultNames[i]] = resultValues[i];

        return row;
    }
}