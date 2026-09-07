using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using UnityEngine;
using UnityEngine.UIElements;

public static class TestingDatabases
{
    //private const string connectionString = @"Server=(LocalDB)\MSSQLLocalDB;Initial Catalog=master;Trusted_Connection=True;User Id=admin;Password=admin;";
    private const string connectionString = @"Server=127.0.0.1,1433;Initial Catalog=master;Trusted_Connection=True;User Id=admin;Password=admin;";
   
    public static void FetchDatabases(List<string> databaseNames, DropdownField selectDatabase)
    {
        if (databaseNames == null || selectDatabase == null)
            return;

        string previousSelection = selectDatabase.value;
        databaseNames.Clear();

        try
        {
            using var connection = new SqlConnection(connectionString);
            connection.Open();
            using var command = new SqlCommand("SELECT name FROM sys.databases ORDER BY name", connection);
            using var reader = command.ExecuteReader();
            while (reader.Read())
                databaseNames.Add(reader.GetString(0));

            selectDatabase.choices = databaseNames;
            if (!string.IsNullOrEmpty(previousSelection) && databaseNames.Contains(previousSelection))
                selectDatabase.SetValueWithoutNotify(previousSelection);
            else if (databaseNames.Count > 0)
                selectDatabase.SetValueWithoutNotify(databaseNames[0]);
        }
        catch (Exception ex)
        {
            selectDatabase.choices = databaseNames;
            Debug.LogError($"Error fetching database names: {ex.Message}");
        }
    }
}
