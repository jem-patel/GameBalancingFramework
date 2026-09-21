using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Linq;
using System.Text;

public class CreateDatabaseTables
{
    static string connectionString = @"Server=(LocalDB)\MSSQLLocalDB;Initial Catalog=master;Trusted_Connection=True;User Id=admin;Password=admin;";
    //static string connectionString = @"Server=127.0.0.1,1433;Initial Catalog=master;Trusted_Connection=True;User Id=admin;Password=admin;";
    public static void EnsureTableReady(string db, string tableName, JObject exampleJson, int precision)
    {
        System.Environment.SetEnvironmentVariable("DOTNET_SYSTEM_GLOBALIZATION_INVARIANT", "true");
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

        using (SqlConnection connection = new SqlConnection(connectionString))
        {
            connection.Open();

            // Create database if it doesn't exist
            string checkDbQuery = $"SELECT COUNT(*) FROM sys.databases WHERE name = '{db}'";
            using (SqlCommand cmd = new SqlCommand(checkDbQuery, connection))
            {
                int exists = (int)cmd.ExecuteScalar();
                if (exists == 0)
                {
                    cmd.CommandText = $"CREATE DATABASE {db}";
                    cmd.ExecuteNonQuery();

                    // Wait to ensure DB is accessible to new connections
                    System.Threading.Thread.Sleep(300);
                }
            }

            // Switch to the new database
            connection.ChangeDatabase(db);

            // Create table if missing
            if (!TableExists(connection, tableName))
            {
                CreateTable(connection, tableName, exampleJson);
            }

            // any new columns are added
            var existingColumns = GetExistingColumnNames(connection, tableName);
            AddMissingColumns(connection, tableName, existingColumns, exampleJson, precision);
        }
    }

    private static void AddMissingColumns(SqlConnection connection, string tableName, List<string> existingColumnNames, JObject jsonObject, int precision)
    {
        using (SqlCommand alterTableCommand = new SqlCommand())
        {
            alterTableCommand.Connection = connection;

            foreach (var property in jsonObject.Properties())
            {
                string columnName = property.Name;

                if (!existingColumnNames.Contains(columnName))
                {
                    string alterQuery = $"ALTER TABLE {tableName} ADD [{columnName}] DECIMAL(10, {precision})";
                    alterTableCommand.CommandText = alterQuery;

                    try
                    {
                        alterTableCommand.ExecuteNonQuery();
                        UnityEngine.Debug.Log($"[DB] Added missing column '{columnName}' to table '{tableName}'.");
                    }
                    catch (SqlException ex)
                    {
                        UnityEngine.Debug.LogWarning($"[DB WARNING] Failed to add column '{columnName}': {ex.Message}");
                    }
                }
            }
        }
    }

    private static readonly object insertLock = new object();
    private const int InsertRetryCount = 5;

    public static void InsertDataOnly(
        string db,
        string jsonString,
        string tableName,
        int precision)
    {
        try
        {
            InsertDataOnlyOrThrow(db, jsonString, tableName, precision);
        }
        catch (Exception ex)
        {
            UnityEngine.Debug.LogError(
                $"[DB INSERT ERROR] Failed to insert into {db}.{tableName}: {ex.Message}");
        }
    }

    public static void InsertDataOnlyOrThrow(
        string db,
        string jsonString,
        string tableName,
        int precision)
    {
        JObject jsonObject = JObject.Parse(jsonString);

        lock (insertLock)
        {
            for (int attempt = 1; attempt <= InsertRetryCount; attempt++)
            {
                try
                {
                    InsertDataOnlyOnce(db, jsonObject, tableName);
                    return;
                }
                catch (SqlException ex)
                {
                    if (attempt >= InsertRetryCount)
                        throw;

                    int delayMs = 150 * attempt * attempt;
                    UnityEngine.Debug.LogWarning(
                        $"[DB INSERT RETRY] {db}.{tableName} attempt " +
                        $"{attempt}/{InsertRetryCount} failed: {ex.Message}. " +
                        $"Retrying in {delayMs} ms.");

                    System.Threading.Thread.Sleep(delayMs);
                }
            }
        }

        throw new InvalidOperationException(
            $"Insert into {db}.{tableName} ended without success or an exception.");
    }

    private static void InsertDataOnlyOnce(
        string db,
        JObject jsonObject,
        string tableName)
    {
        using (SqlConnection connection = new SqlConnection(connectionString))
        {
            connection.Open();
            connection.ChangeDatabase(db);

            using (SqlCommand insertDataCommand = new SqlCommand())
            {
                insertDataCommand.Connection = connection;

                insertDataCommand.CommandText =
                    $"INSERT INTO [{tableName}] (EntryDateTime";

                foreach (var property in jsonObject.Properties())
                    insertDataCommand.CommandText += $", [{property.Name}]";

                insertDataCommand.CommandText += ") VALUES (@EntryDateTime";

                foreach (var property in jsonObject.Properties())
                    insertDataCommand.CommandText += $", @{property.Name}";

                insertDataCommand.CommandText += ")";

                insertDataCommand.Parameters.AddWithValue(
                    "@EntryDateTime",
                    DateTime.Now);

                foreach (var property in jsonObject.Properties())
                {
                    string columnName = property.Name;
                    float value = -1f;

                    if (float.TryParse(
                            property.Value.ToString(),
                            out float parsedValue) &&
                        !float.IsNaN(parsedValue))
                    {
                        value = parsedValue;
                    }

                    insertDataCommand.Parameters.AddWithValue(
                        $"@{columnName}",
                        value);
                }

                int affectedRows = insertDataCommand.ExecuteNonQuery();
                if (affectedRows != 1)
                {
                    throw new InvalidOperationException(
                        $"Expected one inserted row in {db}.{tableName}, " +
                        $"but SQL reported {affectedRows}.");
                }
            }
        }
    }

    public static void CopyTableToDatabase(string sourceDatabase, string targetDatabase, string tableName)
    {
        try
        {
            using (SqlConnection connection = new SqlConnection(connectionString))
            {
                connection.Open();

                // Create target database if it doesn't exist
                string checkDbQuery = $"SELECT COUNT(*) FROM sys.databases WHERE name = '{targetDatabase}'";
                using (SqlCommand checkCmd = new SqlCommand(checkDbQuery, connection))
                {
                    int exists = (int)checkCmd.ExecuteScalar();
                    if (exists == 0)
                    {
                        string createDbQuery = $"CREATE DATABASE {targetDatabase}";
                        using (SqlCommand createCmd = new SqlCommand(createDbQuery, connection))
                        {
                            createCmd.ExecuteNonQuery();
                            Console.WriteLine($"Created target database: {targetDatabase}");
                        }
                    }
                }

                // Drop table if it already exists in the target database
                string dropQuery = $@"
                IF EXISTS (
                    SELECT * FROM {targetDatabase}.sys.tables WHERE name = '{tableName}'
                )
                BEGIN
                    DROP TABLE {targetDatabase}.dbo.{tableName}
                END";

                using (SqlCommand dropCmd = new SqlCommand(dropQuery, connection))
                {
                    dropCmd.ExecuteNonQuery();
                }

                // Copy table from source to target using SELECT INTO
                string copyQuery = $@"
                SELECT * INTO {targetDatabase}.dbo.{tableName}
                FROM {sourceDatabase}.dbo.{tableName}";

                using (SqlCommand copyCmd = new SqlCommand(copyQuery, connection))
                {
                    int rows = copyCmd.ExecuteNonQuery();
                    Console.WriteLine($"Copied table {tableName} from {sourceDatabase} to {targetDatabase} with {rows} rows.");
                }
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[CopyTableToDatabase ERROR] {ex.Message}");
        }
    }


    private static bool TableExists(SqlConnection connection, string tableName)
    {
        string checkTableQuery = $"SELECT COUNT(*) FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = '{tableName}'";
        using (SqlCommand checkTableCommand = new SqlCommand(checkTableQuery, connection))
        {
            int count = Convert.ToInt32(checkTableCommand.ExecuteScalar());
            return count > 0;
        }
    }

    private static void CreateTable(SqlConnection connection, string tableName, JObject jsonObject)
    {
        using (SqlCommand createTableCommand = new SqlCommand())
        {
            createTableCommand.Connection = connection;
            createTableCommand.CommandText = $"CREATE TABLE {tableName} (Id INT IDENTITY(1,1) PRIMARY KEY, EntryDateTime DATETIME";

            foreach (var property in jsonObject.Properties())
            {
                createTableCommand.CommandText += $", {property.Name} FLOAT";
            }

            createTableCommand.CommandText += ")";
            createTableCommand.ExecuteNonQuery();
        }
    }

    private static List<string> GetExistingColumnNames(SqlConnection connection, string tableName)
    {
        List<string> columnNames = new List<string>();

        string getColumnsQuery = $"SELECT COLUMN_NAME FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = '{tableName}'";
        using (SqlCommand getColumnsCommand = new SqlCommand(getColumnsQuery, connection))
        using (SqlDataReader reader = getColumnsCommand.ExecuteReader())
        {
            while (reader.Read())
            {
                columnNames.Add(reader.GetString(0));
            }
        }

        return columnNames;
    }
}
