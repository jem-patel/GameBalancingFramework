using System;
using System.Linq;
using GameBalancer.Framework;
using UnityEngine;

public static class TestingConfigurationApplicator
{
    public static int GetConfigurationCount(BalancerConfiguration configuration)
    {
        if (configuration?.balancerConfigTestingItem == null ||
            configuration.balancerConfigTestingItem.Count == 0)
            return 0;

        return configuration.balancerConfigTestingItem.Min(item => item.balancerConfigTestingValue?.Count ?? 0);
    }

    public static void Apply(
        BalancerConfiguration configuration,
        BalancerManager balancerManager,
        int configurationIndex)
    {
        if (configuration?.balancerConfigTestingItem == null || balancerManager == null)
            return;

        foreach (var testItem in configuration.balancerConfigTestingItem)
        {
            if (testItem?.balancerConfigTestingValue == null ||
                configurationIndex < 0 ||
                configurationIndex >= testItem.balancerConfigTestingValue.Count)
            {
                Debug.LogWarning($"Invalid test configuration index {configurationIndex} for {testItem?.variable}.");
                continue;
            }

            string scriptName = configuration.balancerConfigItemGroupData
                .FirstOrDefault(group => group.balancerConfigItemData
                    .Any(item => item.watchVariable == testItem.variable))
                ?.scriptClassName;

            if (string.IsNullOrWhiteSpace(scriptName))
            {
                Debug.LogWarning($"No script mapping found for testing variable: {testItem.variable}");
                continue;
            }

            float value = testItem.balancerConfigTestingValue[configurationIndex].value;

            Debug.Log($"[Testing] Applying configuration {configurationIndex + 1}: {testItem.variable} = {value} ({scriptName}).");

            balancerManager.UpdateAllScriptsInScene(scriptName, value, testItem.variable);
        }
    }
}