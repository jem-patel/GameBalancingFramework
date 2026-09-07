using System.IO;
using Newtonsoft.Json;
using UnityEngine;

public static class ManualBalanceSessionStore
{
    private const string FolderName = "ManualBalancing";
    private const string RequestFileName = "active_request.json";
    private const string ResultFileName = "latest_result.json";

    public static string FolderPath =>
        Path.Combine(Application.persistentDataPath, FolderName);

    public static string RequestPath =>
        Path.Combine(FolderPath, RequestFileName);

    public static string ResultPath =>
        Path.Combine(FolderPath, ResultFileName);

    public static void SaveRequest(ManualBalanceRunRequest request)
    {
        Directory.CreateDirectory(FolderPath);
        File.WriteAllText(RequestPath, JsonConvert.SerializeObject(request, Formatting.Indented));
    }

    public static ManualBalanceRunRequest LoadRequest()
    {
        if (!File.Exists(RequestPath))
            return null;

        return JsonConvert.DeserializeObject<ManualBalanceRunRequest>(File.ReadAllText(RequestPath));
    }

    public static void SaveResult(ManualBalanceRunResult result)
    {
        Directory.CreateDirectory(FolderPath);
        File.WriteAllText(ResultPath, JsonConvert.SerializeObject(result, Formatting.Indented));
    }

    public static ManualBalanceRunResult LoadResult()
    {
        if (!File.Exists(ResultPath))
            return null;

        return JsonConvert.DeserializeObject<ManualBalanceRunResult>(
            File.ReadAllText(ResultPath));
    }

    public static void ClearResult()
    {
        if (File.Exists(ResultPath))
            File.Delete(ResultPath);
    }

    public static void ClearRequest()
    {
        if (File.Exists(RequestPath))
            File.Delete(RequestPath);
    }

    public static void DeactivateRequest()
    {
        ManualBalanceRunRequest request = LoadRequest();
        if (request == null)
            return;

        request.Active = false;
        SaveRequest(request);
    }
}