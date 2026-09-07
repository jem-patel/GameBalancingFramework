using System.Collections.Generic;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.UIElements;
#endif
using UnityEngine;
using UnityEngine.Serialization;
[System.Serializable]
public class BalancerConfiguration : ScriptableObject
{
    #region fields
    [SerializeField] public string DatabaseName = "GameConfig";
    [SerializeField] public string DatabaseNameGenerated = "GameConfig";
    [SerializeField] public int MaxGenerations;
    [SerializeField] public int TestingMaxReruns;
    [SerializeField] public int MaxRunCount;
    [SerializeField] public int CompleteXSuccessfulRuns;
    [SerializeField] public string CustomTableName;
    [SerializeField] public bool OverrideTableName;
    [SerializeField] public string FrameworkMode;
    [SerializeField] public string BalancingMode;
    [SerializeField] public string MultiObjectiveMode;
    [SerializeField] public float EvaluationScoreTolerance;
    [SerializeField] public string TestingMode = "";
    [SerializeField] public bool ignoreConcurrentRuns;

    [SerializeField] public int populationSize = 200;
    [SerializeField] public float mutationRate = 0.01f;
    [SerializeField] public int elitism = 5;

    [SerializeField] public int RepeatEntireTest = 10;
    [SerializeField] public int GenerateXCandidates = 10;
    [SerializeField] public int ConcurrentFailedCandidates = 5;
    [SerializeField] public int MaxCandidates = 30;
    [SerializeField] public int GeneratedParameterPrecison = 3;
    [SerializeField] public bool AutoRun = true;

    [SerializeField] public string MultiObjectiveEvaluationMethod;

    // Manual TESTING can evaluate one simulation with one or more aggregation methods
    [SerializeField] public List<string> TestingAggregationMethods = new List<string>();

    [SerializeField] public float softmaxFactor;
    [SerializeField] public float threshold;

    [SerializeField] public List<string> allWatchVariableOptions = new List<string>();
    [SerializeField] public List<string> watchVariableOptions = new List<string>();

    [FormerlySerializedAs("fitnessAllWatchVariableOptions")]
    [FormerlySerializedAs("objectiveAllWatchVariableOptions")]
    [SerializeField] public List<string> objectivesAllWatchVariableOptions = new List<string>();

    [FormerlySerializedAs("fitnessWatchVariableOptions")]
    [FormerlySerializedAs("objectiveWatchVariableOptions")]
    [SerializeField] public List<string> objectivesWatchVariableOptions = new List<string>();
    [SerializeField] private List<BalancerConfigItemGroupData> _balancerConfigItemGroupData = new List<BalancerConfigItemGroupData>();
    public List<BalancerConfigItemGroupData> balancerConfigItemGroupData => _balancerConfigItemGroupData;
    [FormerlySerializedAs("_balancerConfigFitnessItemGroupData")]
    [SerializeField] private List<BalancerConfigObjectiveItemGroupData> _balancerConfigObjectiveItemGroupData = new List<BalancerConfigObjectiveItemGroupData>();
    public List<BalancerConfigObjectiveItemGroupData> balancerConfigObjectiveItemGroupData => _balancerConfigObjectiveItemGroupData;

    [SerializeField] public int totalConfigItems = 0;
    [SerializeField] public bool useWeights;
    [SerializeField] private List<BalancerConfigTestingItemData> _balancerConfigTestingItem = new List<BalancerConfigTestingItemData>();
    public List<BalancerConfigTestingItemData> balancerConfigTestingItem => _balancerConfigTestingItem;

    #endregion

    public int totalBalancingObjectives
    {
        get
        {
            int calc = 0;
            if (balancerConfigItemGroupData.Count > 0)
            {
                for (int i = 0; i < balancerConfigItemGroupData.Count; i++)
                {
                    if (balancerConfigItemGroupData[i].balancerConfigItemData.Count > 0)
                    {
                        for (int j = 0; j < balancerConfigItemGroupData[i].balancerConfigItemData.Count; j++)
                        {
                            if (balancerConfigItemGroupData[i].balancerConfigItemData[j].enabled == true)
                            {
                                calc++;
                            }
                        }
                    }
                }
            }
            return calc;
        }
    }

    public string SelectDatabase;

    private void OnEnable()
    {
        if (TestingAggregationMethods == null)
            TestingAggregationMethods = new List<string>();
        if (objectivesAllWatchVariableOptions == null)
            objectivesAllWatchVariableOptions = new List<string>();
        if (objectivesWatchVariableOptions == null)
            objectivesWatchVariableOptions = new List<string>();
        if (_balancerConfigItemGroupData == null)
            _balancerConfigItemGroupData = new List<BalancerConfigItemGroupData>();
        if (_balancerConfigObjectiveItemGroupData == null)
            _balancerConfigObjectiveItemGroupData = new List<BalancerConfigObjectiveItemGroupData>();
        if (_balancerConfigTestingItem == null)
            _balancerConfigTestingItem = new List<BalancerConfigTestingItemData>();

        for (int i = 0; i < balancerConfigItemGroupData.Count; i++)
        {
            balancerConfigItemGroupData[i].InitGroupIndex(i);
        }

        for (int i = 0; i < balancerConfigObjectiveItemGroupData.Count; i++)
        {
            balancerConfigObjectiveItemGroupData[i].InitGroupIndex(i);
        }
    }
}

[System.Serializable]
public class BalancerConfigItemGroupData
{
#if UNITY_EDITOR
    public ObjectField configScript { get => _configScript; set => _configScript = value; }
    [SerializeField] public MonoScript script;
    [SerializeField] private ObjectField _configScript;
#endif

    [SerializeField] public string scriptClassName; // Runtime-safe mirror
    [SerializeField] public string Title;
    [SerializeField] public float DefaultMinBound;
    [SerializeField] public float DefaultMaxBound;
    [SerializeField] public List<BalancerConfigItemData> balancerConfigItemData = new List<BalancerConfigItemData>();
    [SerializeField] private string _serializedconfigScript;
    [SerializeField] private string _serializedscript;

    [System.NonSerialized] public int groupIndex;

    public void InitGroupIndex(int index)
    {
        groupIndex = index;

        for (int i = 0; i < balancerConfigItemData.Count; i++)
        {
            balancerConfigItemData[i].InitIndices(groupIndex, i);
        }
    }

#if UNITY_EDITOR
    private void OnEnable()
    {
        if (!string.IsNullOrEmpty(_serializedscript))
        {
            _configScript = JsonUtility.FromJson<ObjectField>(_serializedconfigScript);
        }
    }

    private void OnDisable()
    {
        _serializedconfigScript = JsonUtility.ToJson(_configScript);
    }

#endif
}

[System.Serializable]
public class BalancerConfigItemData
{
    [SerializeField] public bool enabled;
    [SerializeField] public string watchVariable;
    [SerializeField] public string dataType;
    [SerializeField] public string SQLType;
    [SerializeField] public float MinBound;
    [SerializeField] public float MaxBound;
    [SerializeField] public float CurrentValue;
    [SerializeField] public float BestValue;

    [System.NonSerialized] public int groupIndex;
    [System.NonSerialized] public int itemIndex;

    public void InitIndices(int groupIndex, int itemIndex)
    {
        this.groupIndex = groupIndex;
        this.itemIndex = itemIndex;
    }
}

[System.Serializable]
public class BalancerConfigTestingValue
{
    [SerializeField] public float value;

    [System.NonSerialized] public int itemIndex;
    [System.NonSerialized] public int groupIndex;


    public void InitIndices(int groupIndex, int itemIndex)
    {
        this.groupIndex = groupIndex;
        this.itemIndex = itemIndex;
    }
}

[System.Serializable]
public class BalancerConfigTestingItemData
{
    [SerializeField] public bool enabled;
    [SerializeField] public string variable;
    [SerializeField] public float value;

    [SerializeField] public int itemIndex;

    [SerializeField] public List<BalancerConfigTestingValue> balancerConfigTestingValue = new List<BalancerConfigTestingValue>();

    public void InitIndices(int groupIndex, int itemIndex)
    {
        balancerConfigTestingValue[groupIndex].InitIndices(groupIndex, itemIndex);
    }
}

[System.Serializable]
public class BalancerConfigObjectiveItemGroupData
{
#if UNITY_EDITOR
    public ObjectField configScript { get => _configScript; set => _configScript = value; }
    [SerializeField] public MonoScript script;
    [SerializeField] private ObjectField _configScript;
#endif

    [SerializeField] public string scriptClassName; // Runtime-safe mirror
    [FormerlySerializedAs("balancerConfigFitnessItemData")]
    [SerializeField] public List<BalancerConfigObjectiveData> balancerConfigObjectiveItemData = new List<BalancerConfigObjectiveData>();
    [SerializeField] private string _serializedconfigScript;
    [SerializeField] private string _serializedscript;

    [System.NonSerialized] public int groupIndex;

    public void InitGroupIndex(int index)
    {
        groupIndex = index;

        for (int i = 0; i < balancerConfigObjectiveItemData.Count; i++)
        {
            balancerConfigObjectiveItemData[i].InitIndices(groupIndex, i);
        }
    }

#if UNITY_EDITOR
    private void OnEnable()
    {
        if (!string.IsNullOrEmpty(_serializedscript))
        {
            _configScript = JsonUtility.FromJson<ObjectField>(_serializedconfigScript);
        }
    }

    private void OnDisable()
    {
        _serializedconfigScript = JsonUtility.ToJson(_configScript);
    }
#endif
}

[System.Serializable]
public class BalancerConfigObjectiveData
{
    [SerializeField] public bool enabled;
    [SerializeField] public string permutationId;
    [SerializeField] public string objectiveVariableName;
    //[SerializeField] public string valueComparison;
    [SerializeField] public bool maximisedMinimised;
    [SerializeField] public float lowerBound;
    [SerializeField] public float upperBound;
    [SerializeField] public float minBound;
    [SerializeField] public float maxBound;
    [SerializeField] public float weight;

    [System.NonSerialized] public int groupIndex;
    [System.NonSerialized] public int itemIndex;

    public void InitIndices(int groupIndex, int itemIndex)
    {
        this.groupIndex = groupIndex;
        this.itemIndex = itemIndex;
    }
}