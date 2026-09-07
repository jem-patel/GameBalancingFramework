using GameBalancer.Framework;
using System;
using TMPro;
using UnityEngine;

public class ModeManager : MonoBehaviour
{
    public enum BalancingMode
    {
        BALANCING,
        TRAINING,
        TESTING
    }

    public enum TestingMode
    {
        NONE,
        MIN,
        MID,
        MAX
    }

    [SerializeField] public BalancerManager balancerManager;
    [SerializeField] private TextAsset jsonFile;
    public BalancerConfiguration balancerConfiguration;

    public BalancingMode balancingMode;
    private TestingMode testingMode;

    public GameObject NoOptionPanel;
    public GameObject OptionPanel;
    public TMP_Text Mode;
    public TMP_Text Runs;

    public BalancerConfiguration RuntimeConfiguration => balancerConfiguration;
    public TextAsset ConfigurationJson => jsonFile;

    // Backward compatibility for configuration JSON files created before
    // the Fitness -> Objective terminology rename.
    public static string NormalizeLegacyObjectiveJson(string json)
    {
        if (string.IsNullOrEmpty(json))
            return json;

        return json
            .Replace("_balancerConfigFitnessItemGroupData",
                     "_balancerConfigObjectiveItemGroupData")
            .Replace("balancerConfigFitnessItemData",
                     "balancerConfigObjectiveItemData")
            .Replace("fitnessAllWatchVariableOptions",
                     "objectiveAllWatchVariableOptions")
            .Replace("fitnessWatchVariableOptions",
                     "objectiveWatchVariableOptions");
    }

    private void Awake()
    {
        if (jsonFile != null)
        {
            BalancerConfiguration runtimeConfiguration =
                ScriptableObject.CreateInstance<BalancerConfiguration>();

            string sourceJson = jsonFile.text;
            string normalizedJson = NormalizeLegacyObjectiveJson(sourceJson);

            if (!string.Equals(sourceJson, normalizedJson, StringComparison.Ordinal))
            {
                Debug.LogWarning(
                    $"[ModeManager] '{jsonFile.name}' uses legacy Fitness JSON keys. " +
                    "They were mapped to Objective keys at runtime. Re-save/update the JSON asset.");
            }

            JsonUtility.FromJsonOverwrite(
                normalizedJson,
                runtimeConfiguration);

            balancerConfiguration = runtimeConfiguration;
        }
        else if (balancerConfiguration == null)
        {
            Debug.LogError("ModeManager has neither a JSON file nor a BalancerConfiguration assigned.");
            enabled = false;
            return;
        }

        if (!Enum.TryParse(
                balancerConfiguration.FrameworkMode,
                true,
                out balancingMode))
        {
            Debug.LogWarning($"Unknown FrameworkMode '{balancerConfiguration.FrameworkMode}'. Defaulting to BALANCING.");
            balancingMode = BalancingMode.BALANCING;
        }
    }

    private void Update()
    {
        if (Mode != null)
            Mode.text = balancingMode.ToString();

        if (NoOptionPanel == null || OptionPanel == null)
            return;

        bool testing = balancingMode == BalancingMode.TESTING;
        NoOptionPanel.SetActive(!testing);
        OptionPanel.SetActive(testing);
    }

    public string ReturnTestingMode()
    {
        return testingMode switch
        {
            TestingMode.MIN => "_Min",
            TestingMode.MID => "_Mid",
            TestingMode.MAX => "_Max",
            _ => string.Empty
        };
    }
}
