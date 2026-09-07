using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;

namespace GameBalancer.Framework
{
    public static class DatabaseFetcher
    {
        //private const string connectionString = @"Server=(LocalDB)\MSSQLLocalDB;Initial Catalog=master;Trusted_Connection=True;User Id=admin;Password=admin;";
        private const string connectionString = @"Server=127.0.0.1,1433;Initial Catalog=master;Trusted_Connection=True;User Id=admin;Password=admin;";

        public static Dictionary<string, List<float>> FetchLatestResults(
            string selectedDatabase,
            BalancerConfiguration data)
        {
            return FetchLatestResults(selectedDatabase, data, null);
        }

        public static Dictionary<string, List<float>> FetchLatestResults(
            string selectedDatabase,
            BalancerConfiguration data,
            IReadOnlyList<int> sourceAttemptIndices)
        {
            var result = new Dictionary<string, List<float>>();
            if (string.IsNullOrWhiteSpace(selectedDatabase) || data == null)
            {
                Debug.LogError("A database and configuration are required.");
                return result;
            }

            try
            {
                var columns = GetVariableColumns(data.balancerConfigTestingItem);
                if (columns.Count == 0)
                    return result;

                var tables = GetAllResultTables(selectedDatabase);
                var orderedTables = OrderAndFilterTables(tables, sourceAttemptIndices);

                foreach (string table in orderedTables)
                {
                    var latestRow = GetLatestRow(
                        selectedDatabase,
                        table,
                        columns,
                        data.EvaluationScoreTolerance);

                    if (latestRow.Count == 0)
                    {
                        Debug.LogWarning($"[DatabaseFetcher] No successful row found in {selectedDatabase}.{table}.");
                        continue;
                    }

                    Debug.Log($"[DatabaseFetcher] Imported testing candidate from {selectedDatabase}.{table}.");

                    foreach (var entry in latestRow)
                    {
                        if (!result.TryGetValue(entry.Key, out var values))
                            result[entry.Key] = values = new List<float>();

                        values.Add(entry.Value);
                        Debug.Log($"[DatabaseFetcher] {table}: {entry.Key} = {entry.Value}");
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"Failed to fetch testing results from '{selectedDatabase}': {ex.Message}");
            }

            return result;
        }

        private static List<string> GetAllResultTables(string database)
        {
            var tables = new List<string>();
            using var connection = new SqlConnection(GetConnectionString(database));
            connection.Open();
            using var command = new SqlCommand(
                "SELECT TABLE_NAME FROM INFORMATION_SCHEMA.TABLES " +
                "WHERE TABLE_TYPE = 'BASE TABLE' AND TABLE_NAME LIKE @suffix " +
                "ORDER BY TABLE_NAME",
                connection);
            command.Parameters.Add("@suffix", SqlDbType.NVarChar, 128).Value = "%[_]AllResults";
            using var reader = command.ExecuteReader();
            while (reader.Read())
                tables.Add(reader.GetString(0));
            return tables;
        }

        private static List<string> OrderAndFilterTables(
            IEnumerable<string> tables,
            IReadOnlyList<int> sourceAttemptIndices)
        {
            var indexedTables = tables
                .Select(table => new
                {
                    Table = table,
                    Attempt = ExtractAttemptIndex(table)
                })
                .ToList();

            if (sourceAttemptIndices != null && sourceAttemptIndices.Count > 0)
            {
                var byAttempt = indexedTables
                    .Where(item => item.Attempt.HasValue)
                    .GroupBy(item => item.Attempt.Value)
                    .ToDictionary(group => group.Key, group => group.First().Table);

                var selected = new List<string>();
                foreach (int attempt in sourceAttemptIndices.Where(index => index > 0).Distinct())
                {
                    if (byAttempt.TryGetValue(attempt, out string table))
                    {
                        selected.Add(table);
                    }
                    else
                    {
                        Debug.LogWarning($"[DatabaseFetcher] No _AllResults table found for successful attempt {attempt}.");
                    }
                }

                return selected;
            }

            return indexedTables
                .OrderBy(item => item.Attempt ?? int.MaxValue)
                .ThenBy(item => item.Table, StringComparer.OrdinalIgnoreCase)
                .Select(item => item.Table)
                .ToList();
        }

        private static int? ExtractAttemptIndex(string tableName)
        {
            if (string.IsNullOrWhiteSpace(tableName))
                return null;

            Match match = Regex.Match(tableName, @"_(\d+)_AllResults$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

            return match.Success && int.TryParse(match.Groups[1].Value, out int index)
                ? index
                : (int?)null;
        }

        private static Dictionary<string, float> GetLatestRow(
            string database,
            string table,
            IReadOnlyList<string> columns,
            float tolerance)
        {
            var row = new Dictionary<string, float>();
            string selectedColumns = string.Join(", ", columns.Select(QuoteIdentifier));
            string sql = $"SELECT TOP 1 {selectedColumns} FROM {QuoteIdentifier(table)} " +
                         "WHERE ABS(EvaluationScore - 1) <= @tolerance ORDER BY ID DESC";

            using var connection = new SqlConnection(GetConnectionString(database));
            connection.Open();
            using var command = new SqlCommand(sql, connection);
            command.Parameters.Add("@tolerance", SqlDbType.Real).Value = tolerance;
            using var reader = command.ExecuteReader();
            if (!reader.Read())
                return row;

            foreach (string column in columns)
            {
                int ordinal = reader.GetOrdinal(column);
                if (!reader.IsDBNull(ordinal))
                    row[column] = Convert.ToSingle(reader.GetValue(ordinal));
            }
            return row;
        }

        private static List<string> GetVariableColumns(IEnumerable<BalancerConfigTestingItemData> data) =>
            data == null
                ? new List<string>()
                : data.Where(item => item != null && !string.IsNullOrWhiteSpace(item.variable))
                    .Select(item => item.variable)
                    .Distinct(StringComparer.Ordinal)
                    .ToList();

        private static string GetConnectionString(string database)
        {
            var builder = new SqlConnectionStringBuilder(connectionString) { InitialCatalog = database };
            return builder.ToString();
        }

        private static string QuoteIdentifier(string identifier) =>
            $"[{(identifier ?? string.Empty).Replace("]", "]]")}]";
    }
}