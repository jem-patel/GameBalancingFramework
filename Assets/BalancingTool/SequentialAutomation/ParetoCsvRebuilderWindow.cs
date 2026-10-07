#if UNITY_EDITOR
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

/// <summary>
/// Rebuilds the flat Pareto summary CSV from SQL without rerunning optimisation.
///
/// Output format is kept identical to the existing Pareto CSV:
/// Test Configuration,Status,SR (%),Gen
///
/// Generation rule:
///     Gen = number of rows in the matching balancing *_NN_AllResults table
///           / concurrent environment count.
///
/// Validation success-rate rule:
///     SR (%) = successful validation rows / validation rows * 100.
/// A row is successful when abs(EvaluationScore - 1) <= tolerance.
///
/// The original CSV is used only to preserve row order/status and to identify
/// which optimisation attempts produced retained candidates. A numeric old SR
/// means that attempt had a retained candidate; N/A means no retained candidate.
/// Testing Candidate_01, Candidate_02, ... are then mapped in retained-candidate
/// order, which is important when a failed optimisation attempt occurs between
/// successful attempts.
/// </summary>
public sealed class ParetoCsvRebuilderWindow : EditorWindow
{
    private const string MasterConnectionString =
        @"Server=(LocalDB)\MSSQLLocalDB;Initial Catalog=master;Trusted_Connection=True;User Id=admin;Password=admin;";

    private static readonly Regex BalancingTableRegex = new Regex(
        @"^(?<base>.+)_(?<index>\d+)_AllResults$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    private static readonly Regex CandidateTableRegex = new Regex(
        @"^(?<base>.+)_Candidate_(?<index>\d+)$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    [SerializeField] private string balancingDatabase = string.Empty;
    [SerializeField] private string testingDatabase = string.Empty;
    [SerializeField] private string templateParetoCsvPath = string.Empty;

    [SerializeField] private int concurrentEnvironmentCount = 5;
    [SerializeField] private int expectedValidationRows = 100;
    [SerializeField] private float evaluationScoreTolerance = 0.01f;

    private Vector2 scroll;
    private string lastStatus = "Idle";
    private string lastCorrectedCsv = string.Empty;
    private string lastAuditCsv = string.Empty;

    [MenuItem("Game Balancer/Rebuild Pareto CSV From SQL")]
    public static void ShowWindow()
    {
        var window = GetWindow<ParetoCsvRebuilderWindow>(
            utility: false,
            title: "Pareto CSV Rebuilder",
            focus: true);

        window.minSize = new Vector2(680f, 500f);
    }

    private void OnGUI()
    {
        scroll = EditorGUILayout.BeginScrollView(scroll);

        EditorGUILayout.LabelField(
            "Pareto CSV Rebuilder",
            EditorStyles.boldLabel);

        EditorGUILayout.HelpBox(
            "Read-only SQL rebuild. This does not rerun the GA, does not rerun validation, " +
            "and does not modify SQL. It rebuilds the flat Pareto CSV using the balancing " +
            "database for corrected generations and the repaired testing database for the " +
            "100-trial validation success rate.",
            MessageType.Info);

        EditorGUILayout.Space(8f);

        balancingDatabase = EditorGUILayout.TextField(
            new GUIContent(
                "Balancing database",
                "Database containing the optimisation *_NN_AllResults tables."),
            balancingDatabase);

        testingDatabase = EditorGUILayout.TextField(
            new GUIContent(
                "Testing database",
                "Repaired Pareto validation database containing *_Candidate_01, *_Candidate_02, ... tables."),
            testingDatabase);

        EditorGUILayout.Space(8f);
        EditorGUILayout.LabelField("Existing Pareto CSV", EditorStyles.boldLabel);

        using (new EditorGUILayout.HorizontalScope())
        {
            templateParetoCsvPath = EditorGUILayout.TextField(
                "Template CSV",
                templateParetoCsvPath);

            if (GUILayout.Button("Browse...", GUILayout.Width(85f)))
            {
                string initialDirectory = Application.persistentDataPath;
                string selected = EditorUtility.OpenFilePanel(
                    "Select existing Pareto CSV",
                    initialDirectory,
                    "csv");

                if (!string.IsNullOrWhiteSpace(selected))
                    templateParetoCsvPath = selected;
            }
        }

        EditorGUILayout.Space(8f);
        EditorGUILayout.LabelField("Rebuild rules", EditorStyles.boldLabel);

        concurrentEnvironmentCount = EditorGUILayout.IntField(
            new GUIContent(
                "Concurrent environments",
                "Generation = balancing SQL row count divided by this value. Use 5 for the Action 6 experiments."),
            concurrentEnvironmentCount);

        expectedValidationRows = EditorGUILayout.IntField(
            new GUIContent(
                "Validation rows",
                "Every retained Pareto candidate must have exactly this many testing rows. Use 100."),
            expectedValidationRows);

        evaluationScoreTolerance = EditorGUILayout.FloatField(
            new GUIContent(
                "Score tolerance",
                "A validation row counts as successful when abs(EvaluationScore - 1) <= this value. Use 0.01."),
            evaluationScoreTolerance);

        EditorGUILayout.Space(8f);

        EditorGUILayout.HelpBox(
            "For the Action 6 data use: concurrent environments = 5, validation rows = 100, " +
            "score tolerance = 0.01. The output SR (%) is therefore the percentage of the " +
            "100 validation rows that satisfy the success criterion.",
            MessageType.None);

        EditorGUILayout.Space(10f);

        bool invalidInput =
            string.IsNullOrWhiteSpace(balancingDatabase) ||
            string.IsNullOrWhiteSpace(testingDatabase) ||
            string.IsNullOrWhiteSpace(templateParetoCsvPath) ||
            !File.Exists(templateParetoCsvPath) ||
            concurrentEnvironmentCount <= 0 ||
            expectedValidationRows <= 0 ||
            evaluationScoreTolerance < 0f;

        using (new EditorGUI.DisabledScope(invalidInput))
        {
            if (GUILayout.Button(
                    "Validate SQL + Rebuild Pareto CSV",
                    GUILayout.Height(40f)))
            {
                Rebuild();
            }
        }

        EditorGUILayout.Space(10f);
        EditorGUILayout.LabelField("Status", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(lastStatus, MessageType.None);

        if (!string.IsNullOrWhiteSpace(lastCorrectedCsv))
        {
            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField("Corrected CSV", EditorStyles.boldLabel);
            EditorGUILayout.SelectableLabel(
                lastCorrectedCsv,
                EditorStyles.textField,
                GUILayout.Height(18f));

            EditorGUILayout.LabelField("Audit CSV", EditorStyles.boldLabel);
            EditorGUILayout.SelectableLabel(
                lastAuditCsv,
                EditorStyles.textField,
                GUILayout.Height(18f));

            if (GUILayout.Button("Reveal Output", GUILayout.Height(26f)))
                EditorUtility.RevealInFinder(lastCorrectedCsv);
        }

        EditorGUILayout.EndScrollView();
    }

    private void Rebuild()
    {
        lastCorrectedCsv = string.Empty;
        lastAuditCsv = string.Empty;

        try
        {
            ValidateInputs();

            List<ParetoTemplateRow> templateRows =
                ReadParetoTemplate(templateParetoCsvPath);

            if (templateRows.Count == 0)
                throw new InvalidOperationException("The Pareto template contains no data rows.");

            Dictionary<int, string> balancingTables =
                GetIndexedTableMap(
                    balancingDatabase,
                    BalancingTableRegex,
                    "balancing");

            Dictionary<int, string> testingTables =
                GetIndexedTableMap(
                    testingDatabase,
                    CandidateTableRegex,
                    "testing candidate");

            int retainedCandidateCount =
                templateRows.Count(row => row.HasHistoricalSuccessRate);

            if (retainedCandidateCount != testingTables.Count)
            {
                throw new InvalidOperationException(
                    $"Template identifies {retainedCandidateCount} retained candidate(s), " +
                    $"but testing database '{testingDatabase}' contains {testingTables.Count} " +
                    "candidate table(s). The rebuild stopped rather than guessing the mapping.");
            }

            var rebuiltRows = new List<ParetoRebuiltRow>();
            int validationCandidateOrdinal = 0;

            foreach (ParetoTemplateRow row in templateRows)
            {
                if (!balancingTables.TryGetValue(
                        row.TestConfiguration,
                        out string balancingTable))
                {
                    throw new InvalidOperationException(
                        $"No balancing table ending _{row.TestConfiguration:D2}_AllResults " +
                        $"was found in '{balancingDatabase}'.");
                }

                long balancingRowCount =
                    ReadTableRowCount(balancingDatabase, balancingTable);

                if (balancingRowCount <= 0)
                {
                    throw new InvalidOperationException(
                        $"{balancingDatabase}.{balancingTable} contains no rows.");
                }

                if (balancingRowCount % concurrentEnvironmentCount != 0)
                {
                    throw new InvalidOperationException(
                        $"{balancingDatabase}.{balancingTable} contains {balancingRowCount} row(s), " +
                        $"which is not divisible by {concurrentEnvironmentCount} concurrent environments. " +
                        "Generation count cannot be reconstructed safely.");
                }

                int correctedGenerations =
                    checked((int)(balancingRowCount / concurrentEnvironmentCount));

                int? testingRowCount = null;
                int? successfulTrials = null;
                float? successRatePercent = null;
                string testingTable = string.Empty;

                if (row.HasHistoricalSuccessRate)
                {
                    validationCandidateOrdinal++;

                    if (!testingTables.TryGetValue(
                            validationCandidateOrdinal,
                            out testingTable))
                    {
                        throw new InvalidOperationException(
                            $"Testing table Candidate_{validationCandidateOrdinal:D2} was not found " +
                            $"in '{testingDatabase}'.");
                    }

                    TestingStats stats =
                        ReadTestingStats(
                            testingDatabase,
                            testingTable,
                            expectedValidationRows,
                            evaluationScoreTolerance);

                    testingRowCount = stats.RowCount;
                    successfulTrials = stats.SuccessCount;
                    successRatePercent =
                        100f * stats.SuccessCount / stats.RowCount;
                }

                rebuiltRows.Add(
                    new ParetoRebuiltRow(
                        row,
                        balancingTable,
                        balancingRowCount,
                        correctedGenerations,
                        testingTable,
                        testingRowCount,
                        successfulTrials,
                        successRatePercent));
            }

            string utcStamp = DateTime.UtcNow.ToString(
                "yyyyMMdd_HHmmss",
                CultureInfo.InvariantCulture);

            string templateDirectory =
                Path.GetDirectoryName(templateParetoCsvPath);

            if (string.IsNullOrWhiteSpace(templateDirectory))
                templateDirectory = Application.persistentDataPath;

            string templateStem =
                Path.GetFileNameWithoutExtension(templateParetoCsvPath);

            string correctedPath =
                GetUniqueOutputPath(
                    Path.Combine(
                        templateDirectory,
                        templateStem + "_REBUILT_" + utcStamp + ".csv"));

            string auditPath =
                GetUniqueOutputPath(
                    Path.Combine(
                        templateDirectory,
                        templateStem + "_REBUILT_AUDIT_" + utcStamp + ".csv"));

            WriteCorrectedCsvAtomically(correctedPath, rebuiltRows);
            WriteAuditCsvAtomically(auditPath, rebuiltRows, concurrentEnvironmentCount);

            lastCorrectedCsv = correctedPath;
            lastAuditCsv = auditPath;

            int changedGenerationCount =
                rebuiltRows.Count(row =>
                    !row.Template.OriginalGeneration.HasValue ||
                    row.Template.OriginalGeneration.Value != row.CorrectedGenerations);

            int changedSuccessRateCount =
                rebuiltRows.Count(row =>
                    row.SuccessRatePercent.HasValue &&
                    (!row.Template.OriginalSuccessRatePercent.HasValue ||
                     Math.Abs(
                         row.Template.OriginalSuccessRatePercent.Value -
                         row.SuccessRatePercent.Value) > 0.0001f));

            lastStatus =
                $"Rebuild complete. {rebuiltRows.Count} optimisation attempt(s) checked; " +
                $"{retainedCandidateCount} retained candidate(s) validated at exactly " +
                $"{expectedValidationRows} rows each. " +
                $"Generations changed for {changedGenerationCount} row(s); " +
                $"SR changed for {changedSuccessRateCount} retained candidate(s).";

            Debug.Log(
                "[Pareto CSV Rebuild] Complete. Corrected CSV: " +
                correctedPath +
                " | Audit CSV: " +
                auditPath);

            EditorUtility.DisplayDialog(
                "Pareto CSV rebuild complete",
                lastStatus +
                "\n\nCorrected CSV:\n" +
                correctedPath +
                "\n\nAudit CSV:\n" +
                auditPath,
                "OK");

            Repaint();
        }
        catch (Exception exception)
        {
            lastStatus = "Rebuild aborted: " + exception.Message;

            Debug.LogError(
                "[Pareto CSV Rebuild] " +
                exception);

            EditorUtility.DisplayDialog(
                "Pareto CSV rebuild aborted",
                exception.Message +
                "\n\nNo SQL data was changed and the original CSV was not overwritten.",
                "OK");

            Repaint();
        }
    }

    private void ValidateInputs()
    {
        if (string.IsNullOrWhiteSpace(balancingDatabase))
            throw new InvalidOperationException("Balancing database is blank.");

        if (string.IsNullOrWhiteSpace(testingDatabase))
            throw new InvalidOperationException("Testing database is blank.");

        if (string.IsNullOrWhiteSpace(templateParetoCsvPath) ||
            !File.Exists(templateParetoCsvPath))
        {
            throw new InvalidOperationException(
                "Select an existing flat Pareto CSV first.");
        }

        if (concurrentEnvironmentCount <= 0)
            throw new InvalidOperationException(
                "Concurrent environment count must be greater than zero.");

        if (expectedValidationRows <= 0)
            throw new InvalidOperationException(
                "Expected validation rows must be greater than zero.");

        if (evaluationScoreTolerance < 0f)
            throw new InvalidOperationException(
                "Evaluation score tolerance cannot be negative.");

        if (!DatabaseExists(balancingDatabase))
            throw new InvalidOperationException(
                $"Balancing database '{balancingDatabase}' does not exist.");

        if (!DatabaseExists(testingDatabase))
            throw new InvalidOperationException(
                $"Testing database '{testingDatabase}' does not exist.");
    }

    private static List<ParetoTemplateRow> ReadParetoTemplate(string path)
    {
        using (var reader = OpenSharedTextReader(path))
        {
            string headerLine = reader.ReadLine();

            if (string.IsNullOrWhiteSpace(headerLine))
                throw new InvalidOperationException(
                    "Template CSV has no header row.");

            List<string> headers = ParseCsvLine(headerLine);

            int configColumn =
                FindHeader(headers, "Test Configuration");
            int statusColumn =
                FindHeader(headers, "Status");
            int srColumn =
                FindHeader(headers, "SR (%)");
            int genColumn =
                FindHeader(headers, "Gen");

            var rows = new List<ParetoTemplateRow>();
            string line;
            int lineNumber = 1;

            while ((line = reader.ReadLine()) != null)
            {
                lineNumber++;

                if (string.IsNullOrWhiteSpace(line))
                    continue;

                List<string> fields = ParseCsvLine(line);

                if (fields.Count < headers.Count)
                {
                    while (fields.Count < headers.Count)
                        fields.Add(string.Empty);
                }

                string configText =
                    GetField(fields, configColumn).Trim();

                if (!int.TryParse(
                        configText,
                        NumberStyles.Integer,
                        CultureInfo.InvariantCulture,
                        out int testConfiguration) ||
                    testConfiguration <= 0)
                {
                    throw new InvalidOperationException(
                        $"Invalid Test Configuration '{configText}' on CSV line {lineNumber}.");
                }

                string status =
                    GetField(fields, statusColumn).Trim();

                string srText =
                    GetField(fields, srColumn).Trim();

                float? oldSr =
                    TryParseNullableFloat(srText);

                string genText =
                    GetField(fields, genColumn).Trim();

                int? oldGen =
                    TryParseNullableInt(genText);

                rows.Add(
                    new ParetoTemplateRow(
                        testConfiguration,
                        status,
                        srText,
                        oldSr,
                        genText,
                        oldGen));
            }

            if (rows
                .GroupBy(row => row.TestConfiguration)
                .Any(group => group.Count() > 1))
            {
                throw new InvalidOperationException(
                    "Template CSV contains duplicate Test Configuration values.");
            }

            return rows
                .OrderBy(row => row.TestConfiguration)
                .ToList();
        }
    }

    private static int FindHeader(
        IReadOnlyList<string> headers,
        string expected)
    {
        for (int i = 0; i < headers.Count; i++)
        {
            string value =
                (headers[i] ?? string.Empty)
                .Trim()
                .TrimStart('\uFEFF');

            if (string.Equals(
                    value,
                    expected,
                    StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }

        throw new InvalidOperationException(
            $"Template CSV does not contain the required '{expected}' column. " +
            "Expected flat Pareto header: Test Configuration,Status,SR (%),Gen.");
    }

    private static Dictionary<int, string> GetIndexedTableMap(
        string database,
        Regex regex,
        string description)
    {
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
                    Match match = regex.Match(table);

                    if (!match.Success)
                        continue;

                    if (!int.TryParse(
                            match.Groups["index"].Value,
                            NumberStyles.Integer,
                            CultureInfo.InvariantCulture,
                            out int index) ||
                        index <= 0)
                    {
                        continue;
                    }

                    if (map.TryGetValue(index, out string existing) &&
                        !string.Equals(
                            existing,
                            table,
                            StringComparison.OrdinalIgnoreCase))
                    {
                        throw new InvalidOperationException(
                            $"Database '{database}' contains multiple {description} tables " +
                            $"for index {index:D2}: '{existing}' and '{table}'.");
                    }

                    map[index] = table;
                }
            }
        }

        if (map.Count == 0)
        {
            throw new InvalidOperationException(
                $"No {description} tables matching the expected naming pattern " +
                $"were found in '{database}'.");
        }

        return map;
    }

    private static long ReadTableRowCount(
        string database,
        string table)
    {
        using (SqlConnection connection = OpenMasterConnection())
        {
            connection.ChangeDatabase(database);

            string sql =
                $"SELECT COUNT_BIG(*) FROM {QuoteIdentifier("dbo")}.{QuoteIdentifier(table)};";

            using (SqlCommand command = new SqlCommand(sql, connection))
            {
                return Convert.ToInt64(
                    command.ExecuteScalar(),
                    CultureInfo.InvariantCulture);
            }
        }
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

            if (!ColumnExists(
                    connection,
                    table,
                    "EvaluationScore"))
            {
                throw new InvalidOperationException(
                    $"{database}.{table} has no EvaluationScore column.");
            }

            string quotedTable =
                QuoteIdentifier(table);

            string rowCountSql =
                $"SELECT COUNT_BIG(*) FROM {QuoteIdentifier("dbo")}.{quotedTable};";

            long rowCount;

            using (SqlCommand command =
                   new SqlCommand(rowCountSql, connection))
            {
                rowCount = Convert.ToInt64(
                    command.ExecuteScalar(),
                    CultureInfo.InvariantCulture);
            }

            if (rowCount != expectedRows)
            {
                throw new InvalidOperationException(
                    $"{database}.{table} contains {rowCount} validation row(s); " +
                    $"exactly {expectedRows} are required.");
            }

            string successSql =
                $"SELECT COUNT_BIG(*) " +
                $"FROM {QuoteIdentifier("dbo")}.{quotedTable} " +
                $"WHERE ABS(CONVERT(float, {QuoteIdentifier("EvaluationScore")}) - 1.0) <= @tolerance;";

            long successCount;

            using (SqlCommand command =
                   new SqlCommand(successSql, connection))
            {
                command.Parameters.AddWithValue(
                    "@tolerance",
                    (double)tolerance);

                successCount = Convert.ToInt64(
                    command.ExecuteScalar(),
                    CultureInfo.InvariantCulture);
            }

            if (successCount < 0 ||
                successCount > rowCount)
            {
                throw new InvalidOperationException(
                    $"Invalid success count {successCount}/{rowCount} " +
                    $"in {database}.{table}.");
            }

            return new TestingStats(
                checked((int)rowCount),
                checked((int)successCount));
        }
    }

    private static bool ColumnExists(
        SqlConnection connection,
        string table,
        string column)
    {
        const string sql =
            "SELECT COUNT(*) FROM INFORMATION_SCHEMA.COLUMNS " +
            "WHERE TABLE_SCHEMA = 'dbo' " +
            "AND TABLE_NAME = @table " +
            "AND COLUMN_NAME = @column";

        using (SqlCommand command =
               new SqlCommand(sql, connection))
        {
            command.Parameters.AddWithValue(
                "@table",
                table);

            command.Parameters.AddWithValue(
                "@column",
                column);

            return Convert.ToInt32(
                       command.ExecuteScalar(),
                       CultureInfo.InvariantCulture) > 0;
        }
    }

    private static bool DatabaseExists(string database)
    {
        using (SqlConnection connection = OpenMasterConnection())
        using (SqlCommand command =
               new SqlCommand(
                   "SELECT COUNT(*) FROM sys.databases WHERE [name] = @name",
                   connection))
        {
            command.Parameters.AddWithValue(
                "@name",
                database);

            return Convert.ToInt32(
                       command.ExecuteScalar(),
                       CultureInfo.InvariantCulture) > 0;
        }
    }

    private static SqlConnection OpenMasterConnection()
    {
        Environment.SetEnvironmentVariable(
            "DOTNET_SYSTEM_GLOBALIZATION_INVARIANT",
            "true");

        Encoding.RegisterProvider(
            CodePagesEncodingProvider.Instance);

        var connection =
            new SqlConnection(MasterConnectionString);

        connection.Open();
        return connection;
    }

    private static void WriteCorrectedCsvAtomically(
        string path,
        IReadOnlyList<ParetoRebuiltRow> rows)
    {
        string temp = path + ".tmp";
        SafeDelete(temp);

        try
        {
            using (var writer = new StreamWriter(
                       temp,
                       append: false,
                       encoding: new UTF8Encoding(true)))
            {
                writer.WriteLine(
                    "Test Configuration,Status,SR (%),Gen");

                foreach (ParetoRebuiltRow row in rows)
                {
                    string successRateText =
                        row.SuccessRatePercent.HasValue
                            ? row.SuccessRatePercent.Value.ToString(
                                "0.##",
                                CultureInfo.InvariantCulture)
                            : "N/A";

                    writer.WriteLine(
                        string.Join(
                            ",",
                            new[]
                            {
                                Csv(
                                    row.Template.TestConfiguration.ToString(
                                        CultureInfo.InvariantCulture)),
                                Csv(row.Template.Status),
                                Csv(successRateText),
                                Csv(
                                    row.CorrectedGenerations.ToString(
                                        CultureInfo.InvariantCulture))
                            }));
                }
            }

            if (File.Exists(path))
            {
                throw new IOException(
                    "Corrected output file already exists; no file was overwritten.");
            }

            File.Move(temp, path);
        }
        finally
        {
            SafeDelete(temp);
        }
    }

    private static void WriteAuditCsvAtomically(
        string path,
        IReadOnlyList<ParetoRebuiltRow> rows,
        int concurrentEnvironments)
    {
        string temp = path + ".tmp";
        SafeDelete(temp);

        try
        {
            using (var writer = new StreamWriter(
                       temp,
                       append: false,
                       encoding: new UTF8Encoding(true)))
            {
                writer.WriteLine(
                    "Test Configuration,Original SR (%),Corrected SR (%)," +
                    "Original Gen,Corrected Gen,Balancing Table,Balancing Rows," +
                    "Concurrent Environments,Testing Table,Validation Rows,Successful Trials");

                foreach (ParetoRebuiltRow row in rows)
                {
                    writer.WriteLine(
                        string.Join(
                            ",",
                            new[]
                            {
                                Csv(row.Template.TestConfiguration.ToString(CultureInfo.InvariantCulture)),
                                Csv(row.Template.OriginalSuccessRateText),
                                Csv(row.SuccessRatePercent.HasValue
                                    ? row.SuccessRatePercent.Value.ToString("0.##", CultureInfo.InvariantCulture)
                                    : "N/A"),
                                Csv(row.Template.OriginalGenerationText),
                                Csv(row.CorrectedGenerations.ToString(CultureInfo.InvariantCulture)),
                                Csv(row.BalancingTable),
                                Csv(row.BalancingRowCount.ToString(CultureInfo.InvariantCulture)),
                                Csv(concurrentEnvironments.ToString(CultureInfo.InvariantCulture)),
                                Csv(row.TestingTable),
                                Csv(row.TestingRowCount.HasValue
                                    ? row.TestingRowCount.Value.ToString(CultureInfo.InvariantCulture)
                                    : "N/A"),
                                Csv(row.SuccessfulTrials.HasValue
                                    ? row.SuccessfulTrials.Value.ToString(CultureInfo.InvariantCulture)
                                    : "N/A")
                            }));
                }
            }

            if (File.Exists(path))
            {
                throw new IOException(
                    "Audit output file already exists; no file was overwritten.");
            }

            File.Move(temp, path);
        }
        finally
        {
            SafeDelete(temp);
        }
    }

    private static StreamReader OpenSharedTextReader(
        string path)
    {
        var stream =
            new FileStream(
                path,
                FileMode.Open,
                FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete);

        return new StreamReader(
            stream,
            Encoding.UTF8,
            detectEncodingFromByteOrderMarks: true);
    }

    private static List<string> ParseCsvLine(
        string line)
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
                if (inQuotes &&
                    i + 1 < line.Length &&
                    line[i + 1] == '"')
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
        {
            throw new InvalidOperationException(
                "CSV contains an unterminated quoted field.");
        }

        fields.Add(builder.ToString());
        return fields;
    }

    private static string GetField(
        IReadOnlyList<string> fields,
        int index)
    {
        return index >= 0 &&
               index < fields.Count
            ? fields[index] ?? string.Empty
            : string.Empty;
    }

    private static float? TryParseNullableFloat(
        string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        string trimmed = value.Trim();

        if (string.Equals(
                trimmed,
                "N/A",
                StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        if (float.TryParse(
                trimmed,
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out float result))
        {
            return result;
        }

        return null;
    }

    private static int? TryParseNullableInt(
        string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        string trimmed = value.Trim();

        if (string.Equals(
                trimmed,
                "N/A",
                StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        if (int.TryParse(
                trimmed,
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out int result))
        {
            return result;
        }

        return null;
    }

    private static string Csv(
        string value)
    {
        string safe =
            value ?? string.Empty;

        return "\"" +
               safe.Replace("\"", "\"\"") +
               "\"";
    }

    private static string QuoteIdentifier(
        string identifier)
    {
        if (identifier == null)
            throw new ArgumentNullException(nameof(identifier));

        return "[" +
               identifier.Replace("]", "]]") +
               "]";
    }

    private static string GetUniqueOutputPath(
        string desiredPath)
    {
        if (!File.Exists(desiredPath))
            return desiredPath;

        string directory =
            Path.GetDirectoryName(desiredPath) ??
            string.Empty;

        string stem =
            Path.GetFileNameWithoutExtension(desiredPath);

        string extension =
            Path.GetExtension(desiredPath);

        for (int suffix = 2;
             suffix < 1000;
             suffix++)
        {
            string candidate =
                Path.Combine(
                    directory,
                    stem +
                    "_" +
                    suffix.ToString(
                        CultureInfo.InvariantCulture) +
                    extension);

            if (!File.Exists(candidate))
                return candidate;
        }

        throw new IOException(
            "Could not allocate a unique CSV output filename.");
    }

    private static void SafeDelete(
        string path)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(path) &&
                File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
            // Best effort cleanup only.
        }
    }

    private sealed class ParetoTemplateRow
    {
        public int TestConfiguration { get; }
        public string Status { get; }
        public string OriginalSuccessRateText { get; }
        public float? OriginalSuccessRatePercent { get; }
        public string OriginalGenerationText { get; }
        public int? OriginalGeneration { get; }

        public bool HasHistoricalSuccessRate =>
            OriginalSuccessRatePercent.HasValue;

        public ParetoTemplateRow(
            int testConfiguration,
            string status,
            string originalSuccessRateText,
            float? originalSuccessRatePercent,
            string originalGenerationText,
            int? originalGeneration)
        {
            TestConfiguration =
                testConfiguration;

            Status =
                status ?? string.Empty;

            OriginalSuccessRateText =
                originalSuccessRateText ?? string.Empty;

            OriginalSuccessRatePercent =
                originalSuccessRatePercent;

            OriginalGenerationText =
                originalGenerationText ?? string.Empty;

            OriginalGeneration =
                originalGeneration;
        }
    }

    private sealed class ParetoRebuiltRow
    {
        public ParetoTemplateRow Template { get; }
        public string BalancingTable { get; }
        public long BalancingRowCount { get; }
        public int CorrectedGenerations { get; }
        public string TestingTable { get; }
        public int? TestingRowCount { get; }
        public int? SuccessfulTrials { get; }
        public float? SuccessRatePercent { get; }

        public ParetoRebuiltRow(
            ParetoTemplateRow template,
            string balancingTable,
            long balancingRowCount,
            int correctedGenerations,
            string testingTable,
            int? testingRowCount,
            int? successfulTrials,
            float? successRatePercent)
        {
            Template = template;
            BalancingTable = balancingTable;
            BalancingRowCount = balancingRowCount;
            CorrectedGenerations = correctedGenerations;
            TestingTable = testingTable ?? string.Empty;
            TestingRowCount = testingRowCount;
            SuccessfulTrials = successfulTrials;
            SuccessRatePercent = successRatePercent;
        }
    }

    private readonly struct TestingStats
    {
        public int RowCount { get; }
        public int SuccessCount { get; }

        public TestingStats(
            int rowCount,
            int successCount)
        {
            RowCount = rowCount;
            SuccessCount = successCount;
        }
    }
}
#endif
