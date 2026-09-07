using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace GameBalancer.Framework
{
    public sealed class DatabaseSelectionWindow : EditorWindow
    {
        private const string UxmlResourceName = "DatabaseSelectionWindow";
        private const string ScrollKey = "GameBalancer.DatabaseSelectionWindow.ScrollY";
        private const string SearchKey = "GameBalancer.DatabaseSelectionWindow.Search";

        private readonly List<string> databases = new();
        private Action<string> onSelected;
        private string currentSelection;
        private TextField searchField;
        private ScrollView databaseScrollView;
        private Label statusLabel;

        public static void Show(string currentSelection, Action<string> onSelected)
        {
            DatabaseSelectionWindow window = CreateInstance<DatabaseSelectionWindow>();
            window.titleContent = new GUIContent("Select Database");
            window.minSize = new Vector2(360f, 320f);
            window.currentSelection = currentSelection;
            window.onSelected = onSelected;
            window.ShowUtility();
        }

        public void CreateGUI()
        {
            VisualTreeAsset template = Resources.Load<VisualTreeAsset>(UxmlResourceName);
            if (template == null)
            {
                Debug.LogError(
                    $"Could not load {UxmlResourceName}.uxml. Place it in an Editor/Resources folder.");
                Close();
                return;
            }

            template.CloneTree(rootVisualElement);

            searchField = rootVisualElement.Q<TextField>("DatabaseSearch");
            databaseScrollView = rootVisualElement.Q<ScrollView>("DatabaseList");
            statusLabel = rootVisualElement.Q<Label>("DatabaseStatus");
            Button refreshButton = rootVisualElement.Q<Button>("RefreshDatabases");
            Button cancelButton = rootVisualElement.Q<Button>("CancelDatabaseSelection");

            if (searchField == null || databaseScrollView == null || statusLabel == null)
            {
                Debug.LogError("DatabaseSelectionWindow.uxml is missing required named controls.");
                Close();
                return;
            }

            searchField.SetValueWithoutNotify(SessionState.GetString(SearchKey, string.Empty));
            searchField.RegisterValueChangedCallback(evt =>
            {
                SessionState.SetString(SearchKey, evt.newValue ?? string.Empty);
                RebuildDatabaseList();
            });

            refreshButton?.RegisterCallback<ClickEvent>(_ => RefreshDatabases());
            cancelButton?.RegisterCallback<ClickEvent>(_ => Close());

            databaseScrollView.verticalScroller.valueChanged += value =>
                SessionState.SetFloat(ScrollKey, value);

            RefreshDatabases();

            rootVisualElement.schedule.Execute(() =>
            {
                databaseScrollView.verticalScroller.value = SessionState.GetFloat(ScrollKey, 0f);
                searchField.Focus();
            });
        }

        private void RefreshDatabases()
        {
            statusLabel.text = "Loading databases…";
            databases.Clear();
            RetrieveTestingDatabases.FetchDatabases(databases);
            databases.Sort(StringComparer.OrdinalIgnoreCase);
            RebuildDatabaseList();
        }

        private void RebuildDatabaseList()
        {
            databaseScrollView.Clear();
            string filter = searchField?.value?.Trim() ?? string.Empty;

            IEnumerable<string> filtered = databases.Where(database =>
                string.IsNullOrEmpty(filter) ||
                database.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0);

            int count = 0;
            foreach (string database in filtered)
            {
                string capturedDatabase = database;
                Button databaseButton = new Button(() => SelectDatabase(capturedDatabase))
                {
                    text = database,
                    tooltip = $"Use database '{database}'"
                };
                databaseButton.AddToClassList("database-entry");

                if (string.Equals(database, currentSelection, StringComparison.OrdinalIgnoreCase))
                    databaseButton.AddToClassList("database-entry--selected");

                databaseScrollView.Add(databaseButton);
                count++;
            }

            statusLabel.text = databases.Count == 0
                ? "No databases found. Check the SQL connection and Console."
                : $"{count} of {databases.Count} databases";
        }

        private void SelectDatabase(string database)
        {
            onSelected?.Invoke(database);
            Close();
        }
    }
}
