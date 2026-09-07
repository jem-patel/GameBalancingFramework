using System.IO;
using UnityEditor;
using UnityEngine;

public static class ConfigExporter
{
    public static string ExportConfigToStreamingAssets(BalancerConfiguration config)
    {
        if (config == null)
        {
            Debug.LogError("BalancerConfiguration reference is null.");
            return string.Empty;
        }

        string exportDirectory = Path.Combine(Application.dataPath, "Configs");
        Directory.CreateDirectory(exportDirectory);

        string assetPath = AssetDatabase.GetAssetPath(config);
        string baseName = string.IsNullOrWhiteSpace(assetPath)
            ? config.name
            : Path.GetFileNameWithoutExtension(assetPath);

        if (string.IsNullOrWhiteSpace(baseName))
            baseName = "BalancerConfiguration";

        string fullPath = Path.Combine(exportDirectory, baseName + ".json");
        File.WriteAllText(fullPath, JsonUtility.ToJson(config, true));
        AssetDatabase.Refresh();
        Debug.Log($"Exported balancer configuration to: {fullPath}");
        return fullPath;
    }
}
