using Newtonsoft.Json;
using System;
using System.IO;
using UnityEngine;
using Newtonsoft.Json.Linq;
using System.Collections.Generic;
using System.Text;

public class JsonManager : MonoBehaviour
{
    private static string m_JsonOriginalFile;
    public static string m_JsonUpdateFile;
    dynamic obje;

    void Start()
    {
        string fileName = "GameConfigInitial.json";
        string path = Path.Combine(Application.persistentDataPath, fileName);

        m_JsonOriginalFile = path;
        m_JsonUpdateFile = Path.Combine(Application.persistentDataPath, "GameConfigUpdate.json");
        ResultsManager.InitializePaths();
        InitializeJsonFile();

        if (!File.Exists(path))
        {
            Debug.Log("File not found at persistentDataPath, trying to copy from Resources...");

            TextAsset defaultJson = Resources.Load<TextAsset>("GameConfigInitial");
            if (defaultJson != null)
            {
                File.WriteAllText(path, defaultJson.text);
                Debug.Log("Copied GameConfigInitial.json to: " + path);
            }
            else
            {
                Debug.LogError("GameConfigInitial.json not found in Resources folder.");
                return;
            }
        }

        try
        {
            string json = File.ReadAllText(path);
        }
        catch (Exception ex)
        {
            Debug.LogError("Failed to read GameConfigInitial.json: " + ex.Message);
        }
    }

    private bool ValidateJsonFile()
    {
        if (File.Exists(m_JsonUpdateFile) && File.Exists(m_JsonOriginalFile))
        {
            return true;
        }
        return false;
    }

    public void JsonToStruct()
    {
        string jsonString = File.ReadAllText(m_JsonOriginalFile);
        obje = JsonConvert.DeserializeObject(jsonString);
    }

    public void WriteToJson(string o)
    {
        File.WriteAllText(JsonManager.m_JsonUpdateFile, o);
    }

    private readonly StringBuilder _jsonBuilder = new(512);
    private readonly Dictionary<string, float> _reusableEntry = new();
    private readonly List<Dictionary<string, float>> resultQueue = new();

    public void AddResultsToJson(List<string> name, List<float> value)
    {
        if (name == null || value == null || name.Count != value.Count)
        {
            Debug.LogError("AddResultsToJson: Name and value lists must be non-null and equal length.");
            return;
        }

        _reusableEntry.Clear();
        for (int i = 0; i < name.Count; i++)
            _reusableEntry[name[i]] = value[i];

        _jsonBuilder.Clear();
        using (var writer = new StringWriter(_jsonBuilder))
        using (var jsonWriter = new JsonTextWriter(writer))
        {
            var serializer = new JsonSerializer { Formatting = Formatting.Indented };
            serializer.Serialize(jsonWriter, _reusableEntry);
        }

        OverwriteJsonFile(_jsonBuilder.ToString());
    }


    public void OverwriteJsonFile(string jsonString)
    {
        string filePath = m_JsonUpdateFile;

        try
        {
            File.WriteAllText(filePath, jsonString);
        }
        catch (Exception e)
        {
            Debug.LogError("Error writing data to the JSON file: " + e.Message);
        }
    }

    public void InitializeJsonFile()
    {
        try
        {
            if (!File.Exists(m_JsonUpdateFile))
            {
                Debug.Log("[JsonManager] Creating new JSON file.");
                File.WriteAllText(m_JsonUpdateFile, "[]");
            }
        }
        catch (Exception e)
        {
            Debug.LogError("Error initializing JSON file: " + e.Message);
        }
    }


    public JObject[] ExtractEachDataToJsonObject(float evaluationScore)
    {
        List<JObject> filteredObjects = new List<JObject>();

        try
        {
            using (StreamReader sr = new StreamReader(m_JsonUpdateFile, Encoding.UTF8))
            {
                string jsonContent = sr.ReadToEnd();
                JArray jsonArray = JArray.Parse(jsonContent);

                foreach (JObject jsonObject in jsonArray.Children<JObject>())
                {
                    filteredObjects.Add(jsonObject);
                }
            }
        }
        catch (Exception e)
        {
            Console.WriteLine("Error extracting data from JSON file: " + e.Message);
        }

        return filteredObjects.ToArray();
    }

    public JObject ExtractDataToJsonObject(float evaluationScore)
    {
        JObject filteredObject = null;

        try
        {
            using (StreamReader sr = new StreamReader(m_JsonUpdateFile, Encoding.UTF8))
            {
                string jsonContent = sr.ReadToEnd();
                JArray jsonArray = JArray.Parse(jsonContent);

                foreach (JObject jsonObject in jsonArray.Children<JObject>())
                {
                    float evaluationScoreValue = jsonObject.Value<float>("EvaluationScore");

                    if (Math.Abs(evaluationScoreValue - evaluationScore) < 0.0001f)
                    {
                        filteredObject = jsonObject;
                        break;
                    }
                }
            }
        }
        catch (Exception e)
        {
            Console.WriteLine("Error extracting data from JSON file: " + e.Message);
        }

        return filteredObject;
    }

    private readonly Dictionary<string, float> reusableEntry = new();
    private readonly Stack<Dictionary<string, float>> dictPool = new();

    public void QueueResults(List<string> name, List<float> value)
    {
        if (name == null || value == null || name.Count != value.Count)
        {
            Debug.LogError("QueueResults: Mismatched name/value count.");
            return;
        }

        var dict = GetOrCreatePooledDict();
        dict.Clear();

        for (int i = 0; i < name.Count; i++)
            dict[name[i]] = value[i];

        resultQueue.Add(dict);
    }

    private Dictionary<string, float> GetOrCreatePooledDict()
    {
        return dictPool.Count > 0 ? dictPool.Pop() : new Dictionary<string, float>();
    }

    public void FlushResultsToJson()
    {
        if (resultQueue.Count == 0)
        {
            Debug.LogWarning("[JsonManager] Flush called but resultQueue is empty.");
            return;
        }

        _jsonBuilder.Clear();

        using (var writer = new StringWriter(_jsonBuilder))
        using (var jsonWriter = new JsonTextWriter(writer))
        {
            var serializer = new JsonSerializer { Formatting = Formatting.Indented };

            // Log error details if something fails to serialize
            serializer.Error += (sender, args) =>
            {
                Debug.LogError($"[JsonManager] Serialization error: {args.ErrorContext.Error.Message}");
                args.ErrorContext.Handled = true;
            };

            serializer.Serialize(jsonWriter, resultQueue);
        }

        OverwriteJsonFile(_jsonBuilder.ToString());

        foreach (var dict in resultQueue)
            dictPool.Push(dict);

        resultQueue.Clear();
    }
}
