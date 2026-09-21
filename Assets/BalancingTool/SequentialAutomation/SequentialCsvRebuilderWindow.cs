#if UNITY_EDITOR
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

public sealed class SequentialCsvRebuilderWindow : EditorWindow
{
    private const string MasterConnectionString =
        @"Server=(LocalDB)\MSSQLLocalDB;Initial Catalog=master;Trusted_Connection=True;User Id=admin;Password=admin;";

    private static readonly Regex CandidateTableRegex = new Regex(
        @"^(?<base>.+)_Candidate_(?<index>\d+)$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    [SerializeField] private string databasePrefix = "_1_CaptureTheFlag_Auto";
    [SerializeField] private string templateArithmeticCsvPath = string.Empty;
    [SerializeField] private int expectedRowsPerCandidate = 100;
    [SerializeField] private float evaluationScoreTolerance = 0.01f;

    private Vector2 scroll;
    private string lastStatus = "Idle";
    private string lastArithmeticCsv = string.Empty;
    private string lastMaxMinCsv = string.Empty;

    [MenuItem("Game Balancer/Rebuild Sequential CSVs From SQL")]
    public static void ShowWindow()
    {
        var window = GetWindow<SequentialCsvRebuilderWindow>(
            utility: false,
            title: "Sequential CSV Rebuilder",
            focus: true);
        window.minSize = new Vector2(620f, 390f);
        window.TryAutoFindTemplate();
    }

    private void OnEnable()
    {
        if (string.IsNullOrWhiteSpace(templateArithmeticCsvPath))
            TryAutoFindTemplate();
    }

    private void OnGUI()
    {
        scroll = EditorGUILayout.BeginScrollView(scroll);

        EditorGUILayout.LabelField(
            "Sequential CSV Rebuilder",
            EditorStyles.boldLabel);

        EditorGUILayout.HelpBox(
            "Read-only SQL rebuild. No simulations are run and no SQL rows are changed. " +
            "Permutation columns are discovered by unioning ALL historical sequential Arithmetic CSVs " +
            "for this database prefix, then adding any summary JSONL permutations not already present. " +
            "New timestamped Arithmetic and MaxMin CSVs are written to Application.persistentDataPath.",
            MessageType.Info);

        EditorGUILayout.Space(6f);

        databasePrefix = EditorGUILayout.TextField(
            new GUIContent(
                "Database prefix",
                "Example: _1_CaptureTheFlag_Auto or _1_CaptureTheFlag_Auto_"),
            databasePrefix);

        expectedRowsPerCandidate = EditorGUILayout.IntField(
            new GUIContent(
                "Expected rows",
                "Rebuild aborts unless every successful candidate has exactly this many rows in both testing databases."),
            expectedRowsPerCandidate);

        evaluationScoreTolerance = EditorGUILayout.FloatField(
            new GUIContent(
                "Score tolerance",
                "A SQL test row counts as successful when abs(EvaluationScore - 1) <= this value. The CaptureTheFlag config used 0.01."),
            evaluationScoreTolerance);

        EditorGUILayout.Space(8f);
        EditorGUILayout.LabelField("Optional seed CSV", EditorStyles.boldLabel);

        using (new EditorGUILayout.HorizontalScope())
        {
            templateArithmeticCsvPath = EditorGUILayout.TextField(
                "Arithmetic CSV",
                templateArithmeticCsvPath);

            if (GUILayout.Button("Browse...", GUILayout.Width(85f)))
            {
                string initialDirectory = Application.persistentDataPath;
                string selected = EditorUtility.OpenFilePanel(
                    "Select existing sequential Arithmetic CSV",
                    initialDirectory,
                    "csv");

                if (!string.IsNullOrWhiteSpace(selected))
                    templateArithmeticCsvPath = selected;
            }
        }

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Find Latest Arithmetic CSV", GUILayout.Height(26f)))
                TryAutoFindTemplate();

            if (GUILayout.Button("Open Persistent Data Folder", GUILayout.Height(26f)))
                EditorUtility.RevealInFinder(Application.persistentDataPath);
        }

        EditorGUILayout.Space(10f);

        using (new EditorGUI.DisabledScope(
                   expectedRowsPerCandidate <= 0 ||
                   evaluationScoreTolerance < 0f ||
                   string.IsNullOrWhiteSpace(databasePrefix)))
        {
            if (GUILayout.Button(
                    "Validate SQL + Rebuild Both CSVs",
                    GUILayout.Height(38f)))
            {
                Rebuild();
            }
        }

        EditorGUILayout.Space(10f);
        EditorGUILayout.LabelField("Status", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(lastStatus, MessageType.None);

        if (!string.IsNullOrWhiteSpace(lastArithmeticCsv) ||
            !string.IsNullOrWhiteSpace(lastMaxMinCsv))
        {
            EditorGUILayout.Space(5f);
            EditorGUILayout.LabelField("Latest output", EditorStyles.boldLabel);
            EditorGUILayout.SelectableLabel(
                lastArithmeticCsv,
                EditorStyles.textField,
                GUILayout.Height(18f));
            EditorGUILayout.SelectableLabel(
                lastMaxMinCsv,
                EditorStyles.textField,
                GUILayout.Height(18f));

            if (GUILayout.Button("Reveal Rebuilt CSVs", GUILayout.Height(26f)))
            {
                string path = !string.IsNullOrWhiteSpace(lastArithmeticCsv)
                    ? lastArithmeticCsv
                    : lastMaxMinCsv;
                EditorUtility.RevealInFinder(path);
            }
        }

        EditorGUILayout.EndScrollView();
    }

    private void TryAutoFindTemplate()
    {
        try
        {
            string prefix = NormaliseDatabasePrefix(databasePrefix);
            string safePrefix = SanitiseFilePart(prefix);

            if (!Directory.Exists(Application.persistentDataPath))
                return;

            FileInfo latest = new DirectoryInfo(Application.persistentDataPath)
                .GetFiles($"{safePrefix}_Sequential_Arithmetic_*.csv")
                .OrderByDescending(file => file.LastWriteTimeUtc)
                .FirstOrDefault();

            if (latest != null)
            {
                templateArithmeticCsvPath = latest.FullName;
                lastStatus = "Template found: " + latest.Name;
                Repaint();
            }
        }
        catch (Exception exception)
        {
            lastStatus = "Could not auto-find a template CSV: " + exception.Message;
        }
    }

    private void Rebuild()
    {
        lastArithmeticCsv = string.Empty;
        lastMaxMinCsv = string.Empty;

        try
        {
            string prefix = NormaliseDatabasePrefix(databasePrefix);
            if (string.IsNullOrWhiteSpace(prefix))
                throw new InvalidOperationException("Database prefix is blank.");

            if (expectedRowsPerCandidate <= 0)
                throw new InvalidOperationException("Expected rows must be greater than zero.");

            if (evaluationScoreTolerance < 0f)
                throw new InvalidOperationException("Score tolerance cannot be negative.");

            List<string> permutations = DiscoverPermutationOrder(
                prefix,
                templateArithmeticCsvPath);

            if (permutations.Count == 0)
            {
                throw new InvalidOperationException(
                    "No permutation columns could be discovered from historical Arithmetic CSVs " +
                    "or SequentialAutomationSummary.jsonl files for this database prefix.");
            }

            lastStatus =
                $"Validating {permutations.Count} permutation(s) against repaired SQL...";
            Repaint();

            var rebuiltResults = new List<SequentialExperimentResult>();
            int successfulCandidates = 0;
            int checkedSqlTables = 0;

            foreach (string permutation in permutations)
            {
                string root = prefix + "_" + permutation;
                string balancingDatabase = root + "_Balancing";
                string arithmeticDatabase = root + "_Testing_Arithmetic";
                string maxMinDatabase = root + "_Testing_MaxMin";

                List<SequentialExperimentResult> permutationResults =
                    LoadLatestHistoricalResults(balancingDatabase, permutation);

                if (permutationResults.Count == 0)
                {
                    throw new InvalidOperationException(
                        $"No historical summary rows were found for {permutation}. " +
                        $"Expected {GetSummaryPath(balancingDatabase)}");
                }

                Dictionary<int, string> arithmeticTables =
                    GetCandidateTableMap(arithmeticDatabase);
                Dictionary<int, string> maxMinTables =
                    GetCandidateTableMap(maxMinDatabase);

                foreach (SequentialExperimentResult result in permutationResults)
                {
                    if (!result.Balanced)
                    {
                        rebuiltResults.Add(CloneResult(result));
                        continue;
                    }

                    if (result.CandidateIndex <= 0)
                    {
                        throw new InvalidOperationException(
                            $"{permutation} attempt {result.AttemptIndex} is marked balanced " +
                            "but has no valid CandidateIndex.");
                    }

                    if (!arithmeticTables.TryGetValue(result.CandidateIndex, out string arithmeticTable))
                    {
                        throw new InvalidOperationException(
                            $"Arithmetic testing table for {permutation} Candidate_{result.CandidateIndex:D2} was not found.");
                    }

                    if (!maxMinTables.TryGetValue(result.CandidateIndex, out string maxMinTable))
                    {
                        throw new InvalidOperationException(
                            $"MaxMin testing table for {permutation} Candidate_{result.CandidateIndex:D2} was not found.");
                    }

                    TestingStats arithmetic = ReadTestingStats(
                        arithmeticDatabase,
                        arithmeticTable,
                        expectedRowsPerCandidate,
                        evaluationScoreTolerance);
                    checkedSqlTables++;

                    TestingStats maxMin = ReadTestingStats(
                        maxMinDatabase,
                        maxMinTable,
                        expectedRowsPerCandidate,
                        evaluationScoreTolerance);
                    checkedSqlTables++;

                    SequentialExperimentResult rebuilt = CloneResult(result);
                    rebuilt.ArithmeticSuccessRate =
                        arithmetic.SuccessCount / (float)arithmetic.RowCount;
                    rebuilt.MaxMinSuccessRate =
                        maxMin.SuccessCount / (float)maxMin.RowCount;

                    rebuiltResults.Add(rebuilt);
                    successfulCandidates++;
                }
            }

            // Validation is complete before either output file is committed
            string utcStamp = DateTime.UtcNow.ToString(
                "yyyyMMdd_HHmmss",
                CultureInfo.InvariantCulture);
            string safePrefix = SanitiseFilePart(prefix);

            string arithmeticPath = GetUniqueOutputPath(
                Path.Combine(
                    Application.persistentDataPath,
                    $"{safePrefix}_Sequential_Arithmetic_{utcStamp}.csv"));

            string maxMinPath = GetUniqueOutputPath(
                Path.Combine(
                    Application.persistentDataPath,
                    $"{safePrefix}_Sequential_MaxMin_{utcStamp}.csv"));

            WriteMatrixPairAtomically(
                arithmeticPath,
                maxMinPath,
                rebuiltResults,
                permutations);

            lastArithmeticCsv = arithmeticPath;
            lastMaxMinCsv = maxMinPath;
            lastStatus =
                $"Rebuild complete. {successfulCandidates} successful candidate(s) " +
                $"recalculated from {checkedSqlTables} verified SQL table(s). " +
                $"Both CSVs were written with {expectedRowsPerCandidate} rows required per candidate.";

            Debug.Log(
                "[Sequential CSV Rebuild] Complete. Arithmetic CSV: " +
                arithmeticPath + " | MaxMin CSV: " + maxMinPath);

            EditorUtility.DisplayDialog(
                "Sequential CSV rebuild complete",
                "Both CSVs were rebuilt from the repaired SQL data.\n\n" +
                "Arithmetic:\n" + arithmeticPath + "\n\n" +
                "MaxMin:\n" + maxMinPath,
                "OK");

            Repaint();
        }
        catch (Exception exception)
        {
            lastStatus = "Rebuild aborted: " + exception.Message;
            Debug.LogError("[Sequential CSV Rebuild] " + exception);

            EditorUtility.DisplayDialog(
                "Sequential CSV rebuild aborted",
                exception.Message +
                "\n\nNo SQL data was changed. Existing CSVs were not overwritten.",
                "OK");

            Repaint();
        }
    }

    private static List<string> DiscoverPermutationOrder(
        string prefix,
        string optionalSeedCsvPath)
    {
        string safePrefix = SanitiseFilePart(prefix);
        var permutations = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);


        var csvPaths = new List<string>();

        if (Directory.Exists(Application.persistentDataPath))
        {
            csvPaths.AddRange(
                Directory.GetFiles(
                        Application.persistentDataPath,
                        $"{safePrefix}_Sequential_Arithmetic_*.csv")
                    .OrderBy(path => File.GetLastWriteTimeUtc(path))
                    .ThenBy(path => path, StringComparer.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(optionalSeedCsvPath) &&
            File.Exists(optionalSeedCsvPath) &&
            !csvPaths.Any(path => string.Equals(
                Path.GetFullPath(path),
                Path.GetFullPath(optionalSeedCsvPath),
                StringComparison.OrdinalIgnoreCase)))
        {
            csvPaths.Add(optionalSeedCsvPath);
        }

        foreach (string csvPath in csvPaths)
        {
            foreach (string permutation in ReadPermutationOrderFromTemplate(csvPath))
            {
                if (seen.Add(permutation))
                    permutations.Add(permutation);
            }
        }

        if (Directory.Exists(Application.persistentDataPath))
        {
            string summaryPrefix = safePrefix + "_";
            const string summarySuffix =
                "_Balancing_SequentialAutomationSummary.jsonl";

            IEnumerable<string> summaryPaths = Directory.GetFiles(
                    Application.persistentDataPath,
                    safePrefix + "_*_Balancing_SequentialAutomationSummary.jsonl")
                .OrderBy(path => File.GetLastWriteTimeUtc(path))
                .ThenBy(path => path, StringComparer.OrdinalIgnoreCase);

            foreach (string summaryPath in summaryPaths)
            {
                string fileName = Path.GetFileName(summaryPath);
                if (!fileName.StartsWith(summaryPrefix, StringComparison.OrdinalIgnoreCase) ||
                    !fileName.EndsWith(summarySuffix, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                int length = fileName.Length - summaryPrefix.Length - summarySuffix.Length;
                if (length <= 0)
                    continue;

                string permutation = fileName.Substring(summaryPrefix.Length, length);
                if (!string.IsNullOrWhiteSpace(permutation) && seen.Add(permutation))
                    permutations.Add(permutation);
            }
        }

        return permutations;
    }


    private static List<string> ReadPermutationOrderFromTemplate(string path)
    {
        using (var reader = OpenSharedTextReader(path))
        {
            string headerLine = reader.ReadLine();
            if (string.IsNullOrWhiteSpace(headerLine))
                throw new InvalidOperationException("Template CSV has no header row.");

            List<string> fields = ParseCsvLine(headerLine);
            if (fields.Count < 4 ||
                !string.Equals(fields[0], "Attempt", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    "Template CSV does not have the expected sequential matrix header.");
            }

            if ((fields.Count - 1) % 3 != 0)
            {
                throw new InvalidOperationException(
                    "Template CSV columns are not grouped as Status / SR (%) / Gen per permutation.");
            }

            var permutations = new List<string>();

            for (int index = 1; index < fields.Count; index += 3)
            {
                string statusHeader = fields[index];
                string srHeader = fields[index + 1];
                string genHeader = fields[index + 2];

                const string statusSuffix = " Status";
                if (!statusHeader.EndsWith(statusSuffix, StringComparison.Ordinal))
                {
                    throw new InvalidOperationException(
                        $"Unexpected status column '{statusHeader}'.");
                }

                string permutation = statusHeader.Substring(
                    0,
                    statusHeader.Length - statusSuffix.Length);

                if (!string.Equals(
                        srHeader,
                        permutation + " SR (%)",
                        StringComparison.Ordinal) ||
                    !string.Equals(
                        genHeader,
                        permutation + " Gen",
                        StringComparison.Ordinal))
                {
                    throw new InvalidOperationException(
                        $"Template columns for permutation '{permutation}' do not match the expected layout.");
                }

                if (string.IsNullOrWhiteSpace(permutation))
                    throw new InvalidOperationException("Template contains a blank permutation code.");

                if (permutations.Contains(permutation))
                    throw new InvalidOperationException(
                        $"Template contains duplicate permutation '{permutation}'.");

                permutations.Add(permutation);
            }

            return permutations;
        }
    }


    private static StreamReader OpenSharedTextReader(string path)
    {
        var stream = new FileStream(
            path,
            FileMode.Open,
            FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete);

        return new StreamReader(
            stream,
            Encoding.UTF8,
            detectEncodingFromByteOrderMarks: true);
    }

    private static List<string> ParseCsvLine(string line)
    {
        var fields = new List<string>();
        if (line == null)
            return fields;

        var builder = new StringBuilder();
        bool inQuotes = false;

        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];

            if (c == '"')
            {
                if (inQuotes && i + 1 < line.Length && line[i + 1] == '"')
                {
                    builder.Append('"');
                    i++;
                }
                else
                {
                    inQuotes = !inQuotes;
                }
            }
            else if (c == ',' && !inQuotes)
            {
                fields.Add(builder.ToString());
                builder.Length = 0;
            }
            else
            {
                builder.Append(c);
            }
        }

        if (inQuotes)
            throw new InvalidOperationException("Template CSV header contains an unterminated quote.");

        fields.Add(builder.ToString());
        return fields;
    }

    private static List<SequentialExperimentResult> LoadLatestHistoricalResults(
        string balancingDatabase,
        string permutation)
    {
        string path = GetSummaryPath(balancingDatabase);
        if (!File.Exists(path))
            return new List<SequentialExperimentResult>();

        var all = new List<SequentialExperimentResult>();
        int lineNumber = 0;

        using (var reader = OpenSharedTextReader(path))
        {
            string rawLine;
            while ((rawLine = reader.ReadLine()) != null)
            {
                lineNumber++;
                string line = rawLine.Trim();
                if (line.Length == 0)
                    continue;

                try
                {
                    SequentialExperimentResult result =
                        JsonConvert.DeserializeObject<SequentialExperimentResult>(line);

                    if (result == null)
                        continue;

                    if (!string.IsNullOrWhiteSpace(result.PermutationId) &&
                        !string.Equals(
                            result.PermutationId,
                            permutation,
                            StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    if (result.AttemptIndex <= 0)
                        continue;

                    all.Add(result);
                }
                catch (Exception exception)
                {
                    throw new InvalidOperationException(
                        $"Could not parse line {lineNumber} of {path}: {exception.Message}",
                        exception);
                }
            }
        }

        // JSONL is append-only.
        // If a run was resumed/repeated, use the newest
        // completed record for each attempt, keep the attempt numbering
        return all
            .GroupBy(result => result.AttemptIndex)
            .Select(group => group
                .OrderByDescending(result => result.CompletedUtc)
                .ThenByDescending(result => result.CandidateIndex)
                .First())
            .OrderBy(result => result.AttemptIndex)
            .Select(CloneResult)
            .ToList();
    }

    private static string GetSummaryPath(string balancingDatabase)
    {
        return Path.Combine(
            Application.persistentDataPath,
            SanitiseFilePart(balancingDatabase) +
            "_SequentialAutomationSummary.jsonl");
    }

    private static Dictionary<int, string> GetCandidateTableMap(string database)
    {
        if (!DatabaseExists(database))
            throw new InvalidOperationException($"Database '{database}' does not exist.");

        var map = new Dictionary<int, string>();

        using (SqlConnection connection = OpenMasterConnection())
        {
            connection.ChangeDatabase(database);

            using (SqlCommand command = new SqlCommand(
                       "SELECT [name] FROM sys.tables " +
                       "WHERE schema_id = SCHEMA_ID('dbo') ORDER BY [name]",
                       connection))
            using (SqlDataReader reader = command.ExecuteReader())
            {
                while (reader.Read())
                {
                    string table = reader.GetString(0);
                    Match match = CandidateTableRegex.Match(table);
                    if (!match.Success)
                        continue;

                    if (!int.TryParse(
                            match.Groups["index"].Value,
                            NumberStyles.Integer,
                            CultureInfo.InvariantCulture,
                            out int candidateIndex) ||
                        candidateIndex <= 0)
                    {
                        continue;
                    }

                    if (map.TryGetValue(candidateIndex, out string existing) &&
                        !string.Equals(existing, table, StringComparison.OrdinalIgnoreCase))
                    {
                        throw new InvalidOperationException(
                            $"Database '{database}' contains multiple candidate tables " +
                            $"for Candidate_{candidateIndex:D2}: '{existing}' and '{table}'.");
                    }

                    map[candidateIndex] = table;
                }
            }
        }

        return map;
    }

    private static TestingStats ReadTestingStats(
        string database,
        string table,
        int expectedRows,
        float tolerance)
    {
        using (SqlConnection connection = OpenMasterConnection())
        {
            connection.ChangeDatabase(database);

            if (!ColumnExists(connection, table, "EvaluationScore"))
            {
                throw new InvalidOperationException(
                    $"{database}.{table} has no EvaluationScore column.");
            }

            string quotedTable = QuoteIdentifier(table);
            string rowCountSql =
                $"SELECT COUNT_BIG(*) FROM {QuoteIdentifier("dbo")}.{quotedTable};";

            long rowCount;
            using (SqlCommand command = new SqlCommand(rowCountSql, connection))
                rowCount = Convert.ToInt64(command.ExecuteScalar(), CultureInfo.InvariantCulture);

            if (rowCount != expectedRows)
            {
                throw new InvalidOperationException(
                    $"{database}.{table} contains {rowCount} row(s); " +
                    $"exactly {expectedRows} are required before rebuilding the CSVs.");
            }

            string successSql =
                $"SELECT COUNT_BIG(*) FROM {QuoteIdentifier("dbo")}.{quotedTable} " +
                $"WHERE ABS(CONVERT(float, {QuoteIdentifier("EvaluationScore")}) - 1.0) <= @tolerance;";

            long successCount;
            using (SqlCommand command = new SqlCommand(successSql, connection))
            {
                command.Parameters.AddWithValue("@tolerance", (double)tolerance);
                successCount = Convert.ToInt64(
                    command.ExecuteScalar(),
                    CultureInfo.InvariantCulture);
            }

            if (successCount < 0 || successCount > rowCount)
            {
                throw new InvalidOperationException(
                    $"Invalid success count {successCount}/{rowCount} in {database}.{table}.");
            }

            return new TestingStats((int)rowCount, (int)successCount);
        }
    }

    private static bool ColumnExists(
        SqlConnection connection,
        string table,
        string column)
    {
        const string sql =
            "SELECT COUNT(*) FROM INFORMATION_SCHEMA.COLUMNS " +
            "WHERE TABLE_SCHEMA = 'dbo' AND TABLE_NAME = @table " +
            "AND COLUMN_NAME = @column";

        using (SqlCommand command = new SqlCommand(sql, connection))
        {
            command.Parameters.AddWithValue("@table", table);
            command.Parameters.AddWithValue("@column", column);
            return Convert.ToInt32(command.ExecuteScalar(), CultureInfo.InvariantCulture) > 0;
        }
    }

    private static bool DatabaseExists(string database)
    {
        using (SqlConnection connection = OpenMasterConnection())
        using (SqlCommand command = new SqlCommand(
                   "SELECT COUNT(*) FROM sys.databases WHERE [name] = @name",
                   connection))
        {
            command.Parameters.AddWithValue("@name", database);
            return Convert.ToInt32(command.ExecuteScalar(), CultureInfo.InvariantCulture) > 0;
        }
    }

    private static SqlConnection OpenMasterConnection()
    {
        Environment.SetEnvironmentVariable(
            "DOTNET_SYSTEM_GLOBALIZATION_INVARIANT",
            "true");
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

        var connection = new SqlConnection(MasterConnectionString);
        connection.Open();
        return connection;
    }

    private static void WriteMatrixPairAtomically(
        string arithmeticPath,
        string maxMinPath,
        IReadOnlyCollection<SequentialExperimentResult> results,
        IReadOnlyList<string> permutationOrder)
    {
        string arithmeticTemp = arithmeticPath + ".tmp";
        string maxMinTemp = maxMinPath + ".tmp";

        SafeDelete(arithmeticTemp);
        SafeDelete(maxMinTemp);

        try
        {
            WriteMatrix(
                arithmeticTemp,
                results,
                permutationOrder,
                result => result.ArithmeticSuccessRate);

            WriteMatrix(
                maxMinTemp,
                results,
                permutationOrder,
                result => result.MaxMinSuccessRate);

            if (File.Exists(arithmeticPath) || File.Exists(maxMinPath))
            {
                throw new IOException(
                    "A rebuild output file already exists unexpectedly; no file was overwritten.");
            }

            File.Move(arithmeticTemp, arithmeticPath);

            try
            {
                File.Move(maxMinTemp, maxMinPath);
            }
            catch
            {
                SafeDelete(arithmeticPath);
                throw;
            }
        }
        finally
        {
            SafeDelete(arithmeticTemp);
            SafeDelete(maxMinTemp);
        }
    }

    private static void WriteMatrix(
        string path,
        IReadOnlyCollection<SequentialExperimentResult> results,
        IReadOnlyList<string> permutationOrder,
        Func<SequentialExperimentResult, float> successSelector)
    {
        IReadOnlyCollection<SequentialExperimentResult> safeResults =
            results ?? Array.Empty<SequentialExperimentResult>();

        int maximumAttempt = safeResults.Count == 0
            ? 0
            : safeResults.Max(result => result.AttemptIndex);

        using (var writer = new StreamWriter(
                   path,
                   append: false,
                   encoding: new UTF8Encoding(true)))
        {
            var header = new List<string> { "Attempt" };

            foreach (string permutation in permutationOrder)
            {
                header.Add(permutation + " Status");
                header.Add(permutation + " SR (%)");
                header.Add(permutation + " Gen");
            }

            writer.WriteLine(string.Join(",", header.Select(Csv)));

            for (int attempt = 1; attempt <= maximumAttempt; attempt++)
            {
                var row = new List<string>
                {
                    attempt.ToString(CultureInfo.InvariantCulture)
                };

                foreach (string permutation in permutationOrder)
                {
                    SequentialExperimentResult result = safeResults.FirstOrDefault(item =>
                        string.Equals(
                            item.PermutationId,
                            permutation,
                            StringComparison.OrdinalIgnoreCase) &&
                        item.AttemptIndex == attempt);

                    if (result == null)
                    {
                        row.Add("N/A");
                        row.Add("N/A");
                        row.Add("N/A");
                    }
                    else if (!result.Balanced)
                    {
                        row.Add("Failed");
                        row.Add("N/A");
                        row.Add(result.TotalGenerations.ToString(CultureInfo.InvariantCulture));
                    }
                    else
                    {
                        row.Add("Success");
                        row.Add(
                            (successSelector(result) * 100f).ToString(
                                "0.##",
                                CultureInfo.InvariantCulture));
                        row.Add(result.TotalGenerations.ToString(CultureInfo.InvariantCulture));
                    }
                }

                writer.WriteLine(string.Join(",", row.Select(Csv)));
            }
        }
    }

    private static SequentialExperimentResult CloneResult(
        SequentialExperimentResult source)
    {
        if (source == null)
            return null;

        return new SequentialExperimentResult
        {
            ExperimentId = source.ExperimentId,
            PermutationIndex = source.PermutationIndex,
            PermutationId = source.PermutationId,
            ObjectiveOrder = source.ObjectiveOrder,
            CandidateIndex = source.CandidateIndex,
            AttemptIndex = source.AttemptIndex,
            Balanced = source.Balanced,
            TotalGenerations = source.TotalGenerations,
            BalancingEvaluationScore = source.BalancingEvaluationScore,
            BalancingSeconds = source.BalancingSeconds,
            CandidateGenesJson = source.CandidateGenesJson,
            ObjectiveGenerationCountsJson = source.ObjectiveGenerationCountsJson,
            FailureReason = source.FailureReason,
            ArithmeticSuccessRate = source.ArithmeticSuccessRate,
            MaxMinSuccessRate = source.MaxMinSuccessRate,
            StartedUtc = source.StartedUtc,
            CompletedUtc = source.CompletedUtc
        };
    }

    private static string Csv(string value)
    {
        string safe = value ?? string.Empty;
        return "\"" + safe.Replace("\"", "\"\"") + "\"";
    }

    private static string QuoteIdentifier(string identifier)
    {
        if (identifier == null)
            throw new ArgumentNullException(nameof(identifier));

        return "[" + identifier.Replace("]", "]]") + "]";
    }

    private static string NormaliseDatabasePrefix(string value)
    {
        return string.IsNullOrWhiteSpace(value)
            ? string.Empty
            : value.Trim().TrimEnd('_');
    }

    private static string SanitiseFilePart(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return "Results";

        return new string(value.Select(character =>
            char.IsLetterOrDigit(character) ||
            character == '_' ||
            character == '-'
                ? character
                : '_').ToArray());
    }

    private static string GetUniqueOutputPath(string desiredPath)
    {
        if (!File.Exists(desiredPath))
            return desiredPath;

        string directory = Path.GetDirectoryName(desiredPath) ?? string.Empty;
        string stem = Path.GetFileNameWithoutExtension(desiredPath);
        string extension = Path.GetExtension(desiredPath);

        for (int suffix = 2; suffix < 1000; suffix++)
        {
            string candidate = Path.Combine(
                directory,
                stem + "_" + suffix.ToString(CultureInfo.InvariantCulture) + extension);

            if (!File.Exists(candidate))
                return candidate;
        }

        throw new IOException("Could not allocate a unique CSV output filename.");
    }

    private static void SafeDelete(string path)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(path) && File.Exists(path))
                File.Delete(path);
        }
        catch
        {
            // Best effort cleanup only.
        }
    }

    private struct TestingStats
    {
        public readonly int RowCount;
        public readonly int SuccessCount;

        public TestingStats(int rowCount, int successCount)
        {
            RowCount = rowCount;
            SuccessCount = successCount;
        }
    }
}
#endif
