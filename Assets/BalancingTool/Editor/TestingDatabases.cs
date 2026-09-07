using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using UnityEngine;
using UnityEngine.UIElements;

public static class RetrieveTestingDatabases
{
    private const string ConnectionString = @"Server=127.0.0.1,1433;Initial Catalog=master;Trusted_Connection=True;User Id=admin;Password=admin;";
    //private const string ConnectionString = @"Server=(LocalDB)\MSSQLLocalDB;Initial Catalog=master;Trusted_Connection=True;User Id=admin;Password=admin;";

    public static bool FetchDatabases(List<string> databaseNames)
    {
        if (databaseNames == null)
            throw new ArgumentNullException(nameof(databaseNames));

        databaseNames.Clear();

        try
        {
            using SqlConnection connection = new SqlConnection(ConnectionString);
            connection.Open();

            const string query = "SELECT name FROM sys.databases ORDER BY name";
            using SqlCommand command = new SqlCommand(query, connection);
            using SqlDataReader reader = command.ExecuteReader();

            while (reader.Read())
            {
                string databaseName = reader.GetString(0);
                if (!string.IsNullOrWhiteSpace(databaseName))
                    databaseNames.Add(databaseName);
            }

            return true;
        }
        catch (Exception exception)
        {
            Debug.LogError($"Error fetching database names: {exception.Message}");
            return false;
        }
    }

    // Compatibility overload for older editor code.
    public static void FetchDatabases(List<string> databaseNames, DropdownField dropdown)
    {
        FetchDatabases(databaseNames);
        if (dropdown == null)
            return;

        string previousValue = dropdown.value;
        dropdown.choices = databaseNames;

        if (!string.IsNullOrEmpty(previousValue) && databaseNames.Contains(previousValue))
            dropdown.SetValueWithoutNotify(previousValue);
        else
            dropdown.SetValueWithoutNotify(databaseNames.Count > 0 ? databaseNames[0] : string.Empty);
    }
}
