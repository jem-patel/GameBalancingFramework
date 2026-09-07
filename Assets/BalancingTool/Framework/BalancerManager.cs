using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace GameBalancer.Framework
{
    public class BalancerManager : MonoBehaviour
    {
        public GA_Balancer ga_Balancer;
        private System.Random random = new System.Random();
        public List<Tuple<int, int, int>> combinedIndexs = new List<Tuple<int, int, int>>();
        public int GenerateValuesDecimalPlaces = 0;
        private BalancerConfiguration balancerConfiguration;
        private readonly Dictionary<string, List<(MonoBehaviour script, FieldInfo field)>> _fieldCache = new();


        private void Awake()
        {
            var mode = ga_Balancer.modeManager.balancingMode;
            balancerConfiguration = ga_Balancer.modeManager.balancerConfiguration;
            WarmFieldCache();

            if (mode == ModeManager.BalancingMode.TESTING)
            {
                CalculateScript();
                return;
            }

            if (mode == ModeManager.BalancingMode.BALANCING)
            {

                ga_Balancer.ga_PopulationSize = balancerConfiguration.populationSize;
                ga_Balancer.ga_MutationRate = balancerConfiguration.mutationRate;
                ga_Balancer.ga_Elitism = balancerConfiguration.elitism;
                GenerateValuesDecimalPlaces = balancerConfiguration.GeneratedParameterPrecison;

                CalculatePosition();
                //GenerateNewRandomValues();
            }
        }

        public void SetCrossoverValues(List<float> values)
        {
            if (combinedIndexs.Count != 0 && values.Count == combinedIndexs.Count)
            {
                var balancerConfigGroupData = balancerConfiguration.balancerConfigItemGroupData;

                for (int i = 0; i < values.Count; i++)
                {
                    var balancerConfigItemData = balancerConfigGroupData[combinedIndexs[i]._2].balancerConfigItemData[combinedIndexs[i]._3];
                    UpdateAllScriptsInScene(balancerConfigGroupData[combinedIndexs[i]._2].scriptClassName, values[i], balancerConfigItemData.watchVariable);
                }
            }
            else
            {
                Debug.Log("Failed to set values after Crossover");
                return;
            }
        }
        public void LoadSceneValuesIntoDNA<T>(DNA<T> dna)
        {
            var balancerConfigGroupData = balancerConfiguration.balancerConfigItemGroupData;

            if (combinedIndexs.Count == 0)
                CalculatePosition();

             for (int i = 0; i < combinedIndexs.Count; i++)
            {
                int groupIdx = combinedIndexs[i]._2;
                int itemIdx = combinedIndexs[i]._3;

                var itemData = balancerConfigGroupData[groupIdx].balancerConfigItemData[itemIdx];
                float value = ReadValueFromScene(balancerConfigGroupData[groupIdx].scriptClassName, itemData.watchVariable);

                if (typeof(T) == typeof(float))
                    dna.Genes[i] = (T)(object)value;
                else if (typeof(T) == typeof(int))
                    dna.Genes[i] = (T)(object)(int)value;
                else
                    throw new InvalidOperationException("Unsupported gene type");

                // Only warn if value is 0 and min/max bounds aren't both 0
                if (value == 0 && (itemData.MinBound != 0 || itemData.MaxBound != 0))
                {
                    Debug.LogWarning($"[LoadSceneValuesIntoDNA] Loaded {value} into gene[{i}] ({itemData.watchVariable})");
                }
            }
        }

        public float ReadValueFromScene(string scriptName, string varName)
        {
            Type targetType = Type.GetType(scriptName);
            if (targetType == null)
            {
                Debug.LogError($"[ReadValueFromScene] Could not resolve type for: {scriptName}");
                return 0f;
            }

            foreach (GameObject environment in ga_Balancer.environments)
            {
                if (environment == null) continue;

                var scripts = environment.GetComponentsInChildren<MonoBehaviour>(true);

                foreach (var script in scripts)
                {
                    if (script == null || script.GetType() != targetType) continue;

                    var fieldInfo = targetType.GetField(varName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    if (fieldInfo == null)
                    {
                        Debug.LogWarning($"[ReadValueFromScene] Field '{varName}' not found in '{scriptName}'");
                        continue;
                    }

                    object raw = fieldInfo.GetValue(script);
                    if (raw is float f) return f;
                    if (raw is int i) return i;
                }
            }

            return 0f;
        }

        public (int, int) SetMutationValues(int value)
        {
            if (combinedIndexs.Count != 0 && value < combinedIndexs.Count)
            {
                var balancerConfigGroupData = balancerConfiguration.balancerConfigItemGroupData;

                return (combinedIndexs[value]._2,combinedIndexs[value]._3);
            }
            else
            {
                Debug.Log("Failed to set values after Mutation");
                return (-1, -1);
            }
        }

        public List<Tuple<int, int, int>> CalculatePosition()
        {
            int iterator = 0;
            var balancerConfigGroupData = balancerConfiguration.balancerConfigItemGroupData;
            combinedIndexs.Clear();

            for (int i = 0; i < balancerConfigGroupData.Count; i++)
            {
                for (int j = 0; j < balancerConfigGroupData[i].balancerConfigItemData.Count; j++)
                {
                    if (balancerConfigGroupData[i].balancerConfigItemData[j].enabled)
                    {
                        combinedIndexs.Add(Tuple<int, int, int>.Of(iterator, i, j));
                        iterator++;
                    }
                }
            }

            return combinedIndexs;
        }
        public List<Tuple<string, string>> variableToScript = new List<Tuple<string, string>>();

        public List<Tuple<string, string>> CalculateScript()
        {
            var balancerConfigGroupData = balancerConfiguration.balancerConfigItemGroupData;

            variableToScript.Clear();

            for (int i = 0; i < balancerConfigGroupData.Count; i++)
            {
                for (int j = 0; j < balancerConfigGroupData[i].balancerConfigItemData.Count; j++)
                {
                    if (balancerConfigGroupData[i].balancerConfigItemData[j].enabled)
                    {
                        variableToScript.Add(Tuple<string, string>.Of(balancerConfigGroupData[i].balancerConfigItemData[j].watchVariable, balancerConfigGroupData[i].scriptClassName));
                    }
                }
            }

            return variableToScript;
        }

        private readonly Dictionary<(string Script, string Variable), float> originalSceneValues = new();

        public void CacheInitialSceneValues()
        {
            foreach (var group in balancerConfiguration.balancerConfigItemGroupData)
            {
                foreach (var item in group.balancerConfigItemData)
                {
                    if (!item.enabled) continue;
                    var key = (group.scriptClassName, item.watchVariable);
                    originalSceneValues[key] = ReadValueFromScene(group.scriptClassName, item.watchVariable);
                }
            }
        }

        public void ResetSceneValuesToOriginal()
        {
            foreach (var kv in originalSceneValues)
            {
                UpdateAllScriptsInScene(kv.Key.Script, kv.Value, kv.Key.Variable);
            }
        }

        public float GetRandomValue(int index, bool mutate, bool writeToScene = false)
        {
            var balancerConfigGroupData = balancerConfiguration.balancerConfigItemGroupData;

            if (combinedIndexs.Count == 0)
            {
                return -1;
            }

            if (index < 0 || index >= combinedIndexs.Count)
            {
                Debug.LogWarning($"Invalid gene index: {index}");
                return -1f;
            }

            int randGD, randID;

            if (mutate)
            {
                (randGD, randID) = SetMutationValues(index);
            }
            else
            {
                randGD = combinedIndexs[index]._2;
                randID = combinedIndexs[index]._3;
            }

            if (randGD < 0 || randID < 0 || randGD >= balancerConfigGroupData.Count ||
                randID >= balancerConfigGroupData[randGD].balancerConfigItemData.Count)
            {
                Debug.LogWarning($"Invalid random-value index: {index}");
                return -1f;
            }

            BalancerConfigItemGroupData selectedGroup = balancerConfigGroupData[randGD];
            BalancerConfigItemData selectedItem = selectedGroup.balancerConfigItemData[randID];
            GetEffectiveBounds(selectedItem, selectedGroup, out float minBound, out float maxBound);

            float rawValue = GetRandomValueInRange(selectedItem, selectedGroup, minBound, maxBound);
            float roundedValue = RoundToDecimalPlaces(rawValue, GenerateValuesDecimalPlaces, minBound, maxBound);

            //if (roundedValue == 0 && (selectedItem.MinBound != 0 || selectedItem.MaxBound != 0))
            //{
            //    Debug.LogError($"[BalancerManager] Variable '{selectedItem.watchVariable}' value is 0.");
            //}

            if (writeToScene)
            {

                UpdateAllScriptsInScene(
                balancerConfigGroupData[randGD].scriptClassName,
                roundedValue,
                selectedItem.watchVariable
                );
            }
            return roundedValue;
        }

        private static void GetEffectiveBounds(BalancerConfigItemData item, BalancerConfigItemGroupData group, out float min, out float max)
        {
            bool useDefaults = item.MinBound == 0f && item.MaxBound == 0f;
            min = useDefaults ? group.DefaultMinBound : item.MinBound;
            max = useDefaults ? group.DefaultMaxBound : item.MaxBound;

            if (max < min)
                (min, max) = (max, min);
        }

        private float GetRandomValueInRange(BalancerConfigItemData item, BalancerConfigItemGroupData group, float min, float max)
        {
            if (Mathf.Approximately(min, max))
                return min;

            if (string.Equals(item.SQLType, "int", StringComparison.OrdinalIgnoreCase))
            {
                int intMin = Mathf.CeilToInt(min);
                int intMax = Mathf.FloorToInt(max);
                return intMax < intMin ? intMin : UnityEngine.Random.Range(intMin, intMax + 1);
            }

            return UnityEngine.Random.Range(min, max);
        }

        private float RoundToDecimalPlaces(float value, int decimalPlaces, float minBound, float maxBound)
        {
            float factor = Mathf.Pow(10, decimalPlaces);
            float roundedValue = Mathf.Round(value * factor) / factor;

            //  rounded value is within the valid range
            return Mathf.Clamp(roundedValue, minBound, maxBound);
        }
        void WarmFieldCache()
        {
            foreach (var group in balancerConfiguration.balancerConfigItemGroupData)
            {
                foreach (var item in group.balancerConfigItemData)
                {
                    if (!item.enabled) continue;
                    CacheFieldIfValid(group.scriptClassName, item.watchVariable); // writes nothing but builds cache
                }
            }
        }

        private void CacheFieldIfValid(string scriptName, string varName)
        {
            string key = $"{scriptName}.{varName}";

            if (_fieldCache.ContainsKey(key))
                return;

            var cachedEntries = new List<(MonoBehaviour, FieldInfo)>();

            Type targetType = Type.GetType(scriptName);
            if (targetType == null)
            {
                Debug.LogError($"[Balancer] Script type not found: {scriptName}");
                return;
            }

            foreach (GameObject environment in ga_Balancer.environments)
            {
                if (environment == null) continue;

                var scripts = environment.GetComponentsInChildren<MonoBehaviour>(true);
                foreach (var script in scripts)
                {
                    if (!targetType.IsAssignableFrom(script.GetType())) continue;

                    FieldInfo field = targetType.GetField(varName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    if (field == null) continue;

                    cachedEntries.Add((script, field));
                }
            }

            _fieldCache[key] = cachedEntries;
        }


        public void UpdateAllScriptsInScene(string scriptName, float value, string varName)
        {
            string key = $"{scriptName}.{varName}";

            if (!_fieldCache.TryGetValue(key, out var cachedEntries))
            {
                Debug.LogWarning($"[Balancer] No cache found for {key}. Ensure WarmFieldCache() is called first.");
                return;
            }

            foreach (var (script, field) in cachedEntries)
            {
                try
                {
                    if (field.FieldType == typeof(float))
                    {
                        field.SetValue(script, value);
                    }
                    else if (field.FieldType == typeof(int))
                    {
                        field.SetValue(script, Mathf.RoundToInt(value));
                    }
                    else
                    {
                        Debug.LogWarning($"[Balancer] Skipped unsupported type {field.FieldType} in {scriptName}.{varName}");
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogError($"[Balancer] Failed to set {scriptName}.{varName}: {ex.Message}");
                }
            }
        }


        //public void UpdateAllScriptsInScene(string scriptName, float value, string varName)
        //{
        //    List<MonoBehaviour> scriptsFound = new();

        //    Type targetType = Type.GetType(scriptName);
        //    if (targetType == null)
        //    {
        //        Debug.LogError($"Could not resolve type from scriptName: {scriptName}");
        //        return;
        //    }

        //    foreach (GameObject environment in ga_Balancer.environments)
        //    {
        //        if (environment == null) continue;

        //        var scripts = environment.GetComponentsInChildren<MonoBehaviour>(true);

        //        foreach (var script in scripts)
        //        {
        //            if (script == null) continue;

        //            var scriptType = script.GetType();
        //            if (scriptType != targetType) continue;

        //            var fieldInfo = scriptType.GetField(varName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

        //            if (fieldInfo == null)
        //            {
        //                Debug.LogWarning($"Field '{varName}' not found in '{scriptType.FullName}'.");
        //                continue;
        //            }

        //            try
        //            {
        //                object convertedValue = fieldInfo.FieldType == typeof(int)
        //                    ? Convert.ToInt32(value)
        //                    : Convert.ChangeType(value, fieldInfo.FieldType);

        //                fieldInfo.SetValue(script, convertedValue);
        //                scriptsFound.Add(script);
        //                Debug.LogWarning($"[WRITE] Updating scene value: {value} for {scriptName}.{varName}");

        //            }
        //            catch (Exception ex)
        //            {
        //                Debug.LogError($"Failed to set value for '{varName}' in '{scriptType.FullName}': {ex.Message}");
        //            }
        //        }
        //    }
        //}


        public List<float> GenerateNewRandomValues()
        {
            if (balancerConfiguration == null)
            {
                Debug.LogError("No balancer configurations found.");
                return new List<float>(); // Return an empty list instead of null
            }

            var randomValues = new List<float>();
           
            foreach (var group in balancerConfiguration.balancerConfigItemGroupData)
            {
                foreach (var item in group.balancerConfigItemData)
                {
                    float newValue;

                    if (item.MinBound == -1 || item.MaxBound == -1)
                    {
                        Debug.LogWarning($"Skipping {item.watchVariable} because bounds are invalid (MinBound: {item.MinBound}, MaxBound: {item.MaxBound})");
                        continue;
                    }

                    if (item.MinBound == item.MaxBound)
                    {
                        newValue = item.MinBound; // If equal, use MinBound
                    }
                    else
                    {
                        newValue = string.Equals(item.SQLType, "int", StringComparison.OrdinalIgnoreCase)
                            ? UnityEngine.Random.Range((int)Mathf.Ceil(item.MinBound), (int)Mathf.Floor(item.MaxBound) + 1)  // Ensure int range is inclusive
                            : UnityEngine.Random.Range(item.MinBound, item.MaxBound);
                    }

                    newValue = RoundToDecimalPlaces(newValue, GenerateValuesDecimalPlaces, item.MinBound, item.MaxBound);
                    item.CurrentValue = newValue;

                    var objects = FindObjectsWithNamespacePrefix(group.scriptClassName);
                    if (objects != null && objects.Count > 0)
                    {
                        UpdateValues(objects.Cast<object>().ToList(), newValue, item.watchVariable);
                    }

                    randomValues.Add(newValue);
                }
            }      

            return randomValues;
        }
        public static void UpdateValues(List<object> objects, float value, string varName)
        {
            if (objects == null)
            {
                Debug.LogWarning("The list of objects is null.");
                return;
            }

            if (string.IsNullOrEmpty(varName))
            {
                Debug.LogWarning("The variable name is null or empty.");
                return;
            }

            try
            {
                var fieldCache = new Dictionary<Type, List<FieldInfo>>();

                foreach (var obj in objects)
                {
                    if (obj == null)
                    {
                        Debug.LogWarning("An object in the list is null.");
                        continue;
                    }

                    var objType = obj.GetType();

                    if (!fieldCache.TryGetValue(objType, out var fieldList))
                    {
                        fieldList = objType.GetFields().Where(f => f.GetCustomAttributes<BalancerAttribute>().Count() > 0).ToList();
                        fieldCache.Add(objType, fieldList);
                    }

                    var field = fieldList.FirstOrDefault(f => f.Name == varName);

                    if (field != null)
                    {
                        var currentValue = field.GetValue(obj);

                        Debug.Log($"Setting {objType.Name}.{field.Name} from {currentValue} to {value}.");

                        field.SetValue(obj, value);
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"Error updating field values: {ex}");
            }
        }
        public List<MonoBehaviour> FindObjectsWithNamespacePrefix(string namespacePrefix)
        {
            var typeCache = new Dictionary<Type, bool>();

            return Resources.FindObjectsOfTypeAll<MonoBehaviour>()
                .Where(script =>
                {
                    var type = script.GetType();

                    if (!typeCache.TryGetValue(type, out bool matches))
                    {
                        matches = type.Namespace != null && type.Namespace.StartsWith(namespacePrefix);
                        typeCache[type] = matches;
                    }

                    return matches
                        && script.hideFlags == HideFlags.None; // Only include active/visible ones if needed
                })
                .ToList();
        }
    }
}
