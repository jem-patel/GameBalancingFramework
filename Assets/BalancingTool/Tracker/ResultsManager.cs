using Newtonsoft.Json;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class ResultsManager
{
    public static string m_JsonOriginalFile;
    public static string m_JsonUpdatedFile;

    public class VariableData
    {
        public string Name { get; set; }
        public float Value { get; set; }
    }

    public static void InitializePaths()
    {
        string persistentPath = Application.persistentDataPath;
        m_JsonOriginalFile = Path.Combine(persistentPath, "GameConfigInitial.json");
        m_JsonUpdatedFile = Path.Combine(persistentPath, "GameConfigUpdate.json");

        Debug.Log($"[ResultsManager] Original path set to: {m_JsonOriginalFile}");
        Debug.Log($"[ResultsManager] Update path set to:   {m_JsonUpdatedFile}");
    }

    public class CategoryData
    {
        public string CategoryName { get; set; }
        public List<VariableData> Variables { get; set; }
    }

    public static void UpdateTemplate(BalancerConfiguration balancerConfiguration)
    {
            List<CategoryData> categories = new List<CategoryData>();

            List<VariableData> tempConfigVariables = new List<VariableData>();

            for (int j = 0; j < balancerConfiguration.balancerConfigItemGroupData.Count; j++)
            {
                BalancerConfigItemGroupData balancerConfigItemGroupData = balancerConfiguration.balancerConfigItemGroupData[j];
                for (int i = 0; i < balancerConfigItemGroupData.balancerConfigItemData.Count; i++)
                {
                    tempConfigVariables.Add(new VariableData { Name = balancerConfigItemGroupData.balancerConfigItemData[i].watchVariable, Value = 0 });
                }
            }

            CategoryData Configs = new CategoryData
            {
                CategoryName = "Configs",
                Variables = tempConfigVariables

            };
            categories.Add(Configs);

            List<VariableData> tempObjectiveVariables = new List<VariableData>();
            HashSet<string> tempObjectiveVariableName = new HashSet<string>();

            for (int j = 0; j < balancerConfiguration.balancerConfigObjectiveItemGroupData.Count; j++)
            {
                BalancerConfigObjectiveItemGroupData balancerConfigObjectiveItemGroupData = balancerConfiguration.balancerConfigObjectiveItemGroupData[j];
                for (int i = 0; i < balancerConfigObjectiveItemGroupData.balancerConfigObjectiveItemData.Count; i++)
                {
                    tempObjectiveVariableName.Add(balancerConfigObjectiveItemGroupData.balancerConfigObjectiveItemData[i].objectiveVariableName);
                }
            }

            foreach (var item in tempObjectiveVariableName)
            {
                tempObjectiveVariables.Add(new VariableData { Name = item, Value = 0 });
            }

            CategoryData Fitness = new CategoryData
            {
                CategoryName = "Fitness",
                Variables = tempObjectiveVariables
            };
            categories.Add(Fitness);

            string jsonString = JsonConvert.SerializeObject(categories, Formatting.Indented);

            Debug.Log(jsonString);

            File.WriteAllText(m_JsonOriginalFile, jsonString);
    }
}