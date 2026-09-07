#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace GameBalancer.Framework
{
    public static class LegacyObjectiveConfigMigration
    {
        [MenuItem("Game Balancer/Repair Legacy Objective Data From JSON...")]
        private static void RepairSelectedConfiguration()
        {
            BalancerConfiguration target = ResolveSelectedConfiguration();
            if (target == null)
            {
                EditorUtility.DisplayDialog(
                    "Repair Objective Data",
                    "Select a BalancerSystem or BalancerConfiguration in the Project/Inspector first.",
                    "OK");
                return;
            }

            string path = EditorUtility.OpenFilePanel(
                "Select the legacy/exported balancing JSON",
                Application.dataPath,
                "json");

            if (string.IsNullOrWhiteSpace(path))
                return;

            try
            {
                string json = File.ReadAllText(path);
                string normalised = NormaliseLegacyJson(json);

                BalancerConfiguration imported =
                    ScriptableObject.CreateInstance<BalancerConfiguration>();

                try
                {
                    JsonUtility.FromJsonOverwrite(normalised, imported);

                    if (imported.balancerConfigObjectiveItemGroupData == null ||
                        imported.balancerConfigObjectiveItemGroupData.Count == 0)
                    {
                        EditorUtility.DisplayDialog(
                            "Repair Objective Data",
                            "No Objective/Fitness groups were found in the selected JSON.",
                            "OK");
                        return;
                    }

                    Undo.RecordObject(target, "Repair Legacy Objective Data");

                    target.balancerConfigObjectiveItemGroupData.Clear();

                    foreach (BalancerConfigObjectiveItemGroupData sourceGroup
                             in imported.balancerConfigObjectiveItemGroupData)
                    {
                        var group = new BalancerConfigObjectiveItemGroupData
                        {
                            scriptClassName = sourceGroup.scriptClassName,
                            balancerConfigObjectiveItemData =
                                CloneObjectiveItems(sourceGroup.balancerConfigObjectiveItemData)
                        };

                        group.script = FindScriptByClassName(group.scriptClassName);
                        target.balancerConfigObjectiveItemGroupData.Add(group);
                    }

                    target.objectivesAllWatchVariableOptions =
                        imported.objectivesAllWatchVariableOptions != null
                            ? new List<string>(imported.objectivesAllWatchVariableOptions)
                            : new List<string>();

                    target.objectivesWatchVariableOptions =
                        imported.objectivesWatchVariableOptions != null
                            ? new List<string>(imported.objectivesWatchVariableOptions)
                            : new List<string>();

                    for (int i = 0;
                         i < target.balancerConfigObjectiveItemGroupData.Count;
                         i++)
                    {
                        target.balancerConfigObjectiveItemGroupData[i]
                            .InitGroupIndex(i);
                    }

                    EditorUtility.SetDirty(target);
                    AssetDatabase.SaveAssets();

                    // Force the custom inspector to rebuild with the restored rows
                    UnityEngine.Object previous = Selection.activeObject;
                    Selection.activeObject = null;
                    Selection.activeObject = previous;

                    EditorUtility.DisplayDialog(
                        "Repair Objective Data",
                        $"Restored {target.balancerConfigObjectiveItemGroupData.Count} " +
                        "Objective group(s). Re-open the Evaluation tab.",
                        "OK");
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(imported);
                }
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                EditorUtility.DisplayDialog(
                    "Repair Objective Data",
                    "Repair failed. See the Unity Console for details.",
                    "OK");
            }
        }

        private static BalancerConfiguration ResolveSelectedConfiguration()
        {
            if (Selection.activeObject is BalancerConfiguration configuration)
                return configuration;

            if (Selection.activeObject is BalancerSystem system &&
                system.balancerConfigurations != null &&
                system.balancerConfigurations.Count > 0)
            {
                return system.balancerConfigurations[0];
            }

            return null;
        }

        private static string NormaliseLegacyJson(string json)
        {
            if (string.IsNullOrEmpty(json))
                return json;

            return json
                .Replace("\"fitnessAllWatchVariableOptions\"",
                         "\"objectivesAllWatchVariableOptions\"")
                .Replace("\"objectiveAllWatchVariableOptions\"",
                         "\"objectivesAllWatchVariableOptions\"")
                .Replace("\"fitnessWatchVariableOptions\"",
                         "\"objectivesWatchVariableOptions\"")
                .Replace("\"objectiveWatchVariableOptions\"",
                         "\"objectivesWatchVariableOptions\"")
                .Replace("\"_balancerConfigFitnessItemGroupData\"",
                         "\"_balancerConfigObjectiveItemGroupData\"")
                .Replace("\"balancerConfigFitnessItemData\"",
                         "\"balancerConfigObjectiveItemData\"");
        }

        private static List<BalancerConfigObjectiveData> CloneObjectiveItems(
            List<BalancerConfigObjectiveData> source)
        {
            var result = new List<BalancerConfigObjectiveData>();
            if (source == null)
                return result;

            foreach (BalancerConfigObjectiveData item in source)
            {
                if (item == null)
                    continue;

                result.Add(new BalancerConfigObjectiveData
                {
                    enabled = item.enabled,
                    permutationId = item.permutationId,
                    objectiveVariableName = item.objectiveVariableName,
                    maximisedMinimised = item.maximisedMinimised,
                    lowerBound = item.lowerBound,
                    upperBound = item.upperBound,
                    minBound = item.minBound,
                    maxBound = item.maxBound,
                    weight = item.weight
                });
            }

            return result;
        }

        private static MonoScript FindScriptByClassName(string assemblyQualifiedName)
        {
            if (string.IsNullOrWhiteSpace(assemblyQualifiedName))
                return null;

            string[] guids = AssetDatabase.FindAssets("t:MonoScript");
            foreach (string guid in guids)
            {
                string assetPath = AssetDatabase.GUIDToAssetPath(guid);
                MonoScript script = AssetDatabase.LoadAssetAtPath<MonoScript>(assetPath);
                Type type = script?.GetClass();

                if (type != null &&
                    string.Equals(
                        type.AssemblyQualifiedName,
                        assemblyQualifiedName,
                        StringComparison.Ordinal))
                {
                    return script;
                }
            }

            return null;
        }
    }
}
#endif
