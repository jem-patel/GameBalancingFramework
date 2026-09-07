using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using Button = UnityEngine.UIElements.Button;
using Toggle = UnityEngine.UIElements.Toggle;

namespace GameBalancer.Framework
{
    [CustomEditor(typeof(BalancerSystem))]
    public class BalancerSystemEditor : Editor
    {
        #region elements
        private VisualElement rootElement;
        private VisualElement configList;
        private VisualElement variableList;
        [SerializeField] private BalancerSystem balancerSystem;
        [SerializeField] private BalancerConfiguration balancerConfiguration;
        public VisualElement objectiveGroup;
        public VisualElement testingGroup;
        private VisualElement testingParametersGroup;
        private VisualElement testingAggregationContainer;
        private VisualElement testingAggregationSelection;
        private TextField databaseName;
        private IntegerField maxGenerations;
        private IntegerField testingMaxReruns;
        private IntegerField generateXCandidates;
        private IntegerField ConcurrentFailedCandidates;
        private IntegerField MaxCandidates;
        private IntegerField maxRunCount;
        private IntegerField GeneratedParameterPrecison;
        private Toggle overrideTableName;
        private TextField customTableName;
        private DropdownField frameworkMode;
        private DropdownField testingMode;
        private IntegerField completeXSuccessfulRuns;
        private Toggle ignoreConcurrentRuns;
        private FloatField evaluationScoreTolerance;
        public IntegerField populationSize;
        public FloatField mutationRate;
        public IntegerField elitism;
        private Toggle useWeights;
        public Button AddTestinItem;
        public Button ExportConfig;

        private TabbedMenuController controller;
        private DropdownField balancingMode;

        public IntegerField RepeatEntireTest { get; private set; }
        public Toggle AutoRun { get; private set; }
        public DropdownField MultiObjectiveEvaluationMethod { get; private set; }

        public DropdownField SelectDatabase;
        private readonly List<string> SelectDatabaseList = new List<string>();
        private Button selectDatabaseButton;
        private Label selectedDatabaseLabel;
        private FloatField softmaxFactor;
        private FloatField threshold;
        private FloatField testingSoftmaxFactor;
        private FloatField testingThreshold;
        private DropdownField multiObjectiveMode;
        #endregion

        public void OnEnable()
        {
            balancerSystem = (BalancerSystem)target;
            balancerConfiguration = balancerSystem.balancerConfigurations[0];
            rootElement = new VisualElement();

            VisualTreeAsset visualTree = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/BalancingTool/Resources/BalancerSystemEditor.uxml");
            visualTree.CloneTree(rootElement);

            StyleSheet stylesheet = AssetDatabase.LoadAssetAtPath<StyleSheet>("Assets/BalancingTool/Resources/BalancerSystemEditor.uss");
            rootElement.styleSheets.Add(stylesheet);
        }

        public override VisualElement CreateInspectorGUI()
        {
            #region Display Data 
            controller = new(rootElement.Query<VisualElement>("TabbedMenu").First());
            controller.changed += UpdateConfig;
            controller.RegisterTabCallbacks();


            configList = rootElement.Query<VisualElement>("configList").First();
            variableList = rootElement.Query<VisualElement>("rootElement").First();

            objectiveGroup =
                rootElement.Q<VisualElement>("objectiveGroup") ??
                rootElement.Q<VisualElement>("evaluationGroup") ??
                rootElement.Q<VisualElement>("fitnessGroup");

            if (objectiveGroup == null)
                throw new InvalidOperationException(
                    "Could not find the Objective/Evaluation group. Expected 'objectiveGroup', 'evaluationGroup', or legacy 'fitnessGroup'.");
            testingGroup = rootElement.Query<VisualElement>("testingItems").First();
            AddTestinItem = rootElement.Query<Button>("AddTestingItem").First();
            AddTestinItem.clicked += AddTestingItemConfig;
            ExportConfig = rootElement.Query<Button>("btnExportConfig").First();
            ExportConfig.clicked += ExportConfigToFile;

            testingParametersGroup = rootElement.Query<VisualElement>("testingParameters").First();
            testingAggregationContainer =
                rootElement.Q<VisualElement>("TestingAggregationMethodsContainer");

            if (balancerSystem.balancerConfigurations.Count > 0)
            {
                evaluationScoreTolerance = rootElement.Query<FloatField>("EvaluationScoreTolerance").First();
                evaluationScoreTolerance.value = balancerConfiguration.EvaluationScoreTolerance;
                evaluationScoreTolerance.RegisterCallback<ChangeEvent<float>>(
                    e =>
                    {
                        balancerConfiguration.EvaluationScoreTolerance = e.newValue;
                        EditorUtility.SetDirty(balancerConfiguration);
                    }
                );

                maxGenerations = rootElement.Query<IntegerField>("maxGenerations").First();
                maxGenerations.value = balancerConfiguration.MaxGenerations;
                maxGenerations.RegisterCallback<ChangeEvent<int>>(
                    e =>
                    {
                        balancerConfiguration.MaxGenerations = e.newValue;
                        EditorUtility.SetDirty(balancerConfiguration);
                    }
                );

                maxRunCount = rootElement.Query<IntegerField>("maxRunCount").First();
                maxRunCount.value = balancerConfiguration.MaxRunCount;
                maxRunCount.RegisterCallback<ChangeEvent<int>>(
                        e =>
                        {
                            balancerConfiguration.MaxRunCount = e.newValue;
                            EditorUtility.SetDirty(balancerConfiguration);
                        }
                );

                completeXSuccessfulRuns = rootElement.Query<IntegerField>("completeXSuccessfulRuns").First();
                completeXSuccessfulRuns.value = balancerConfiguration.CompleteXSuccessfulRuns;
                completeXSuccessfulRuns.RegisterCallback<ChangeEvent<int>>(
                        e =>
                        {
                            balancerConfiguration.CompleteXSuccessfulRuns = e.newValue;
                            EditorUtility.SetDirty(balancerConfiguration);
                        }
                );

                ignoreConcurrentRuns = rootElement.Query<Toggle>("ignoreConcurrentRuns").First();
                ignoreConcurrentRuns.value = balancerConfiguration.ignoreConcurrentRuns;
                ignoreConcurrentRuns.RegisterCallback<ChangeEvent<bool>>(
                        e =>
                        {
                            balancerConfiguration.ignoreConcurrentRuns = e.newValue;
                            EditorUtility.SetDirty(balancerConfiguration);
                        }
                );

                overrideTableName = rootElement.Query<Toggle>("overrideTableName").First();
                overrideTableName.value = balancerConfiguration.OverrideTableName;
                overrideTableName.RegisterCallback<ChangeEvent<bool>>(
                        e =>
                        {
                            balancerConfiguration.OverrideTableName = e.newValue;
                            EditorUtility.SetDirty(balancerConfiguration);
                        }
                );

                useWeights = rootElement.Query<Toggle>("useWeights").First();
                useWeights.value = balancerConfiguration.useWeights;
                useWeights.RegisterCallback<ChangeEvent<bool>>(
                        e =>
                        {
                            balancerConfiguration.useWeights = e.newValue;
                            EditorUtility.SetDirty(balancerConfiguration);
                        }
                );

                customTableName = rootElement.Query<TextField>("customTableName").First();
                customTableName.value = balancerConfiguration.CustomTableName;
                customTableName.RegisterCallback<ChangeEvent<string>>(
                    e =>
                    {
                        balancerConfiguration.CustomTableName = e.newValue;
                        EditorUtility.SetDirty(balancerConfiguration);
                    }
                );

                frameworkMode = rootElement.Query<DropdownField>("frameworkMode").First();
                frameworkMode.value = balancerConfiguration.FrameworkMode;
                frameworkMode.RegisterCallback<ChangeEvent<string>>(
                    e =>
                    {
                        balancerConfiguration.FrameworkMode = e.newValue;
                        EditorUtility.SetDirty(balancerConfiguration);
                        UpdateDatabaseName();
                    }
                );

                balancingMode = rootElement.Query<DropdownField>("balancingMode").First();
                balancingMode.value = balancerConfiguration.BalancingMode;
                balancingMode.RegisterCallback<ChangeEvent<string>>(
                    e =>
                    {
                        balancerConfiguration.BalancingMode = e.newValue;
                        EditorUtility.SetDirty(balancerConfiguration);
                        UpdateDatabaseName();
                    }
                );

                multiObjectiveMode = rootElement.Query<DropdownField>("multiobjectivemode").First();
                multiObjectiveMode.value = balancerConfiguration.MultiObjectiveMode;
                multiObjectiveMode.RegisterCallback<ChangeEvent<string>>(
                    e =>
                    {
                        balancerConfiguration.MultiObjectiveMode = e.newValue;
                        EditorUtility.SetDirty(balancerConfiguration);
                    }
                );

                //testingMode = rootElement.Query<DropdownField>("testingMode").First();
                //testingMode.value = balancerConfiguration.TestingMode;
                //testingMode.RegisterCallback<ChangeEvent<string>>(
                //    e =>
                //    {
                //        balancerConfiguration.TestingMode = e.newValue;
                //        EditorUtility.SetDirty(balancerConfiguration);
                //    }
                //);

                populationSize = rootElement.Query<IntegerField>("populationSize").First();
                populationSize.value = balancerConfiguration.populationSize;
                populationSize.RegisterCallback<ChangeEvent<int>>(
                    e =>
                    {
                        balancerConfiguration.populationSize = e.newValue;
                        EditorUtility.SetDirty(balancerConfiguration);
                    }
                );


                mutationRate = rootElement.Query<FloatField>("mutationRate").First();
                mutationRate.value = balancerConfiguration.mutationRate;
                mutationRate.RegisterCallback<ChangeEvent<float>>(
                    e =>
                    {
                        balancerConfiguration.mutationRate = e.newValue;
                        EditorUtility.SetDirty(balancerConfiguration);
                    }
                );

                elitism = rootElement.Query<IntegerField>("elitism").First();
                elitism.value = balancerConfiguration.elitism;
                elitism.RegisterCallback<ChangeEvent<int>>(
                    e =>
                    {
                        balancerConfiguration.elitism = e.newValue;
                        EditorUtility.SetDirty(balancerConfiguration);
                    }
                );



                RepeatEntireTest = rootElement.Query<IntegerField>("RepeatEntireTest").First();
                RepeatEntireTest.value = balancerConfiguration.RepeatEntireTest;
                RepeatEntireTest.RegisterCallback<ChangeEvent<int>>(
                    e =>
                    {
                        balancerConfiguration.RepeatEntireTest = e.newValue;
                        EditorUtility.SetDirty(balancerConfiguration);
                    }
                );

                AutoRun = rootElement.Query<Toggle>("autoPlay").First();
                AutoRun.value = balancerConfiguration.AutoRun;
                AutoRun.RegisterCallback<ChangeEvent<bool>>(
                        e =>
                        {
                            balancerConfiguration.AutoRun = e.newValue;
                            EditorUtility.SetDirty(balancerConfiguration);
                        }
                );

                testingMaxReruns = rootElement.Query<IntegerField>("testingMaxReruns").First();
                testingMaxReruns.value = balancerConfiguration.TestingMaxReruns;
                testingMaxReruns.RegisterCallback<ChangeEvent<int>>(
                    e =>
                    {
                        balancerConfiguration.TestingMaxReruns = e.newValue;
                        EditorUtility.SetDirty(balancerConfiguration);
                    }
                );

                generateXCandidates = rootElement.Query<IntegerField>("GenerateXCandidates").First();
                generateXCandidates.value = balancerConfiguration.GenerateXCandidates;
                generateXCandidates.RegisterCallback<ChangeEvent<int>>(
                    e =>
                    {
                        balancerConfiguration.GenerateXCandidates = e.newValue;
                        EditorUtility.SetDirty(balancerConfiguration);
                    }
                );

                ConcurrentFailedCandidates = rootElement.Query<IntegerField>("ConcurrentFailedCandidates").First();
                ConcurrentFailedCandidates.value = balancerConfiguration.ConcurrentFailedCandidates;
                ConcurrentFailedCandidates.RegisterCallback<ChangeEvent<int>>(
                    e =>
                    {
                        balancerConfiguration.ConcurrentFailedCandidates = e.newValue;
                        EditorUtility.SetDirty(balancerConfiguration);
                    }
                );

                MaxCandidates = rootElement.Query<IntegerField>("MaxCandidates").First();
                MaxCandidates.value = balancerConfiguration.MaxCandidates;
                MaxCandidates.RegisterCallback<ChangeEvent<int>>(
                    e =>
                    {
                        balancerConfiguration.MaxCandidates = e.newValue;
                        EditorUtility.SetDirty(balancerConfiguration);
                    }
                );

                GeneratedParameterPrecison = rootElement.Query<IntegerField>("parameterPrecison").First();
                GeneratedParameterPrecison.value = balancerConfiguration.GeneratedParameterPrecison;
                GeneratedParameterPrecison.RegisterCallback<ChangeEvent<int>>(
                    e =>
                    {
                        balancerConfiguration.GeneratedParameterPrecison = e.newValue;
                        EditorUtility.SetDirty(balancerConfiguration);
                    }
                );

                SetupDatabasePicker();

                MultiObjectiveEvaluationMethod = rootElement.Query<DropdownField>("MultiObjectiveEvaluationMethod").First();
                MultiObjectiveEvaluationMethod.value = balancerConfiguration.MultiObjectiveEvaluationMethod;
                softmaxFactor = rootElement.Query<FloatField>("softmaxFactor").First();
                threshold = rootElement.Query<FloatField>("threshold").First();
                testingSoftmaxFactor = rootElement.Q<FloatField>("testingSoftmaxFactor");
                testingThreshold = rootElement.Q<FloatField>("testingThreshold");

                if (testingSoftmaxFactor != null)
                    testingSoftmaxFactor.SetValueWithoutNotify(balancerConfiguration.softmaxFactor);
                if (testingThreshold != null)
                    testingThreshold.SetValueWithoutNotify(balancerConfiguration.threshold);

                MultiObjectiveEvaluationMethod.RegisterValueChangedCallback(e =>
                {
                    // balacing aggregation source of truth
                    // TestingAggregationMethods must never overwrite this value
                    balancerConfiguration.MultiObjectiveEvaluationMethod = e.newValue;
                    EditorUtility.SetDirty(balancerConfiguration);
                    AssetDatabase.SaveAssets();

                    UpdateDatabaseName();
                    UpdateTestingOptionsStates();

                    // MaxMin changes the objective row presentation, so only rebuild
                    // the evaluation tab when that tab is actually active
                    if (IsEvaluationTabActive())
                    {
                        UpdateConfig();
                    }
                });

                SetupTestingAggregationSelection();

                // Register value change callbacks for FloatFields
                softmaxFactor.RegisterValueChangedCallback(e =>
                {
                    balancerConfiguration.softmaxFactor = e.newValue;
                    if (testingSoftmaxFactor != null)
                        testingSoftmaxFactor.SetValueWithoutNotify(e.newValue);
                    EditorUtility.SetDirty(balancerConfiguration);
                });

                threshold.RegisterValueChangedCallback(e =>
                {
                    balancerConfiguration.threshold = e.newValue;
                    if (testingThreshold != null)
                        testingThreshold.SetValueWithoutNotify(e.newValue);
                    EditorUtility.SetDirty(balancerConfiguration);
                });

                if (testingSoftmaxFactor != null)
                {
                    testingSoftmaxFactor.RegisterValueChangedCallback(e =>
                    {
                        balancerConfiguration.softmaxFactor = e.newValue;
                        softmaxFactor?.SetValueWithoutNotify(e.newValue);
                        EditorUtility.SetDirty(balancerConfiguration);
                    });
                }

                if (testingThreshold != null)
                {
                    testingThreshold.RegisterValueChangedCallback(e =>
                    {
                        balancerConfiguration.threshold = e.newValue;
                        threshold?.SetValueWithoutNotify(e.newValue);
                        EditorUtility.SetDirty(balancerConfiguration);
                    });
                }

                databaseName = rootElement.Query<TextField>("databaseName").First();
                databaseName.value = balancerConfiguration.DatabaseName;
                databaseName.RegisterCallback<ChangeEvent<string>>(
                    e =>
                    {
                        balancerConfiguration.DatabaseName = e.newValue;
                        EditorUtility.SetDirty(balancerConfiguration);
                        UpdateDatabaseName();
                    }
                );

                UpdateTestingOptionsStates();
                UpdateDatabaseName();

                UpdateConfig();
            }
            #endregion

            #region Buttons
            // Assign methods to the click events of the two buttons.
            Button btnCreateDatabase = rootElement.Query<Button>("btnCreateDatabase").First();
            btnCreateDatabase.clickable.clicked += CreateDatabase;

            Button btnUpdateTemplate = rootElement.Query<Button>("btnUpdateTemplate").First();
            btnUpdateTemplate.clickable.clicked += UpdateTemplate;

            Button btnAddConfig = rootElement.Query<Button>("btnAddNew").First();
            btnAddConfig.clickable.clicked += AddGroup;

            Button btnRemoveAllConfigs = rootElement.Query<Button>("btnRemoveAll").First();
            btnRemoveAllConfigs.clickable.clicked += RemoveAll;

            Button btnAddObjective =
                rootElement.Q<Button>("btnAddNewObjective") ??
                rootElement.Q<Button>("btnAddNewEvaluation") ??
                rootElement.Q<Button>("btnAddNewFitness");

            if (btnAddObjective != null)
                btnAddObjective.clickable.clicked += AddObjectiveGroup;

            Button btnRemoveAllObjective =
                rootElement.Q<Button>("btnObjectiveRemoveAll") ??
                rootElement.Q<Button>("btnEvaluationRemoveAll") ??
                rootElement.Q<Button>("btnFitnessRemoveAll");

            if (btnRemoveAllObjective != null)
                btnRemoveAllObjective.clickable.clicked += RemoveAllObjective;

            Button btnUpdateTestingValues = rootElement.Query<Button>("UpdateTestingValues").First();
            btnUpdateTestingValues.clickable.clicked += UpdateTestingValues;

            #endregion

            return rootElement;
        }

        void UpdateDatabaseName()
        {
            string mode = balancerConfiguration.FrameworkMode;
            string sentenceCaseMode = string.IsNullOrWhiteSpace(mode)
                ? "Testing"
                : char.ToUpper(mode[0]) + mode.Substring(1).ToLower();

            string baseName = string.IsNullOrWhiteSpace(balancerConfiguration.DatabaseName)
                ? "GameConfig"
                : balancerConfiguration.DatabaseName.Trim().TrimEnd('_');

            balancerConfiguration.DatabaseNameGenerated =
                baseName + "_" + sentenceCaseMode;

            if (string.Equals(balancerConfiguration.FrameworkMode,"TESTING", StringComparison.OrdinalIgnoreCase))
            {
                string primaryTestingMethod =
                    GetSelectedTestingAggregationMethods().FirstOrDefault();

                if (!string.IsNullOrWhiteSpace(primaryTestingMethod))
                {
                    balancerConfiguration.DatabaseNameGenerated +=
                        "_" + GetAggregationDatabaseSuffix(primaryTestingMethod);
                }

                return;
            }

            // Keep the original single aggregation naming for balancing
            if (balancerConfiguration.BalancingMode == "Multi-Objective" &&
                !string.IsNullOrWhiteSpace(
                    balancerConfiguration.MultiObjectiveEvaluationMethod))
            {
                balancerConfiguration.DatabaseNameGenerated +=
                    "_" + GetAggregationDatabaseSuffix(
                        balancerConfiguration.MultiObjectiveEvaluationMethod);
            }
        }

        private void SetupTestingAggregationSelection()
        {
            if (MultiObjectiveEvaluationMethod == null)
                return;

            VisualElement host =
                testingAggregationContainer ??
                testingParametersGroup ??
                rootElement;

            if (host == null)
                return;

            host.Clear();

            testingAggregationSelection = new VisualElement
            {
                name = "TestingAggregationSelection"
            };
            testingAggregationSelection.style.marginTop = 4f;
            testingAggregationSelection.style.marginBottom = 4f;

            var title = new Label("Testing Aggregation Methods");
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.marginBottom = 2f;
            testingAggregationSelection.Add(title);

            var description = new Label("Select one or more. Each stochastic test run is executed once; " +
                "the same objective snapshot is then scored with every selected method.");
            description.style.whiteSpace = WhiteSpace.Normal;
            description.style.marginBottom = 4f;
            testingAggregationSelection.Add(description);

            List<string> choices = MultiObjectiveEvaluationMethod.choices?
                .Where(value => !string.IsNullOrWhiteSpace(value))
                .Distinct()
                .ToList() ?? new List<string>();

            EnsureTestingAggregationSelection(choices);

            foreach (string method in choices)
            {
                var toggle = new Toggle(method);
                toggle.SetValueWithoutNotify(
                    balancerConfiguration.TestingAggregationMethods.Contains(method));

                toggle.RegisterValueChangedCallback(evt =>
                {
                    if (balancerConfiguration.TestingAggregationMethods == null)
                    {
                        balancerConfiguration.TestingAggregationMethods =
                            new List<string>();
                    }

                    if (evt.newValue)
                    {
                        if (!balancerConfiguration.TestingAggregationMethods.Contains(method))
                            balancerConfiguration.TestingAggregationMethods.Add(method);
                    }
                    else
                    {
                        balancerConfiguration.TestingAggregationMethods.Remove(method);

                        // Manual testing must always have at least one aggregation.
                        if (balancerConfiguration.TestingAggregationMethods.Count == 0)
                        {
                            balancerConfiguration.TestingAggregationMethods.Add(method);
                            toggle.SetValueWithoutNotify(true);
                        }
                    }

                    EditorUtility.SetDirty(balancerConfiguration);
                    UpdateDatabaseName();
                    UpdateTestingOptionsStates();
                });

                testingAggregationSelection.Add(toggle);
            }

            host.Add(testingAggregationSelection);
            UpdateTestingOptionsStates();
        }

        private void UpdateAggregationSelectorVisibility()
        {

        }

        private void EnsureTestingAggregationSelection(
            IReadOnlyCollection<string> availableChoices)
        {
            if (balancerConfiguration.TestingAggregationMethods == null)
            {
                balancerConfiguration.TestingAggregationMethods =
                    new List<string>();
            }

            balancerConfiguration.TestingAggregationMethods.RemoveAll(method =>
                string.IsNullOrWhiteSpace(method) ||
                (availableChoices.Count > 0 && !availableChoices.Contains(method)));

            var unique = balancerConfiguration.TestingAggregationMethods
                .Distinct()
                .ToList();

            balancerConfiguration.TestingAggregationMethods.Clear();
            balancerConfiguration.TestingAggregationMethods.AddRange(unique);

            // Backward compatibility for old configuration assets: migrate the
            // existing single dropdown choice into the testing selection.
            if (balancerConfiguration.TestingAggregationMethods.Count == 0)
            {
                string fallback = balancerConfiguration.MultiObjectiveEvaluationMethod;

                if (string.IsNullOrWhiteSpace(fallback) ||
                    (availableChoices.Count > 0 && !availableChoices.Contains(fallback)))
                {
                    fallback = availableChoices.FirstOrDefault();
                }

                if (!string.IsNullOrWhiteSpace(fallback))
                    balancerConfiguration.TestingAggregationMethods.Add(fallback);
            }

            EditorUtility.SetDirty(balancerConfiguration);
        }

        private List<string> GetSelectedTestingAggregationMethods()
        {
            if (balancerConfiguration?.TestingAggregationMethods == null)
                return new List<string>();

            List<string> available = MultiObjectiveEvaluationMethod?.choices?
                .Where(value => !string.IsNullOrWhiteSpace(value))
                .ToList() ?? new List<string>();

            // Return methods in the same deterministic order as the existing
            // aggregation dropdown, not in checkbox click order
            if (available.Count > 0)
            {
                return available
                    .Where(method =>
                        balancerConfiguration.TestingAggregationMethods.Contains(method))
                    .Distinct()
                    .ToList();
            }

            return balancerConfiguration.TestingAggregationMethods
                .Where(method => !string.IsNullOrWhiteSpace(method))
                .Distinct()
                .ToList();
        }

        private static string GetAggregationDatabaseSuffix(string method)
        {
            if (string.IsNullOrWhiteSpace(method))
                return "Aggregation";

            string firstWord = method.Trim().Split(' ')[0];
            string cleaned = new string(firstWord
                .Where(char.IsLetterOrDigit)
                .ToArray());

            return string.IsNullOrWhiteSpace(cleaned)
                ? "Aggregation"
                : cleaned;
        }

        void UpdateObjectiveOptions(BalancerConfigObjectiveItem balancerConfigObjectiveItem)
        {
            // Evaluation/Balancing UI is controlled only by the balancing dropdown
            // Manual Testing checkbox selections must never alter objective-row UI
            bool maxMinRequired = string.Equals(
                    balancerConfiguration.MultiObjectiveEvaluationMethod,
                    "MaxMin (Maximise Minimise)",
                    StringComparison.Ordinal);

            if (maxMinRequired)
            {
                balancerConfigObjectiveItem.balancerConfigObjectiveItemGroup.withMaxMin.style.display = DisplayStyle.Flex;
                balancerConfigObjectiveItem.balancerConfigObjectiveItemGroup.withoutMaxMin.style.display = DisplayStyle.None;
                balancerConfigObjectiveItem.m_VariableName.style.width = 188;
                balancerConfigObjectiveItem.m_MaximisedMinimised.style.display = DisplayStyle.Flex;
            }
            else
            {
                balancerConfigObjectiveItem.balancerConfigObjectiveItemGroup.withMaxMin.style.display = DisplayStyle.None;
                balancerConfigObjectiveItem.balancerConfigObjectiveItemGroup.style.display = DisplayStyle.Flex;
                balancerConfigObjectiveItem.m_VariableName.style.width = 277;
                balancerConfigObjectiveItem.m_MaximisedMinimised.style.display = DisplayStyle.None;
            }
        }

        void UpdateTestingOptionsStates()
        {
            bool balancingUsesSoftmax =
                balancerConfiguration.MultiObjectiveEvaluationMethod ==
                    "Softmax Scaling (Exponential Weighting)";
            bool balancingUsesThreshold =
                balancerConfiguration.MultiObjectiveEvaluationMethod ==
                    "ThresholdBased EvaluationScore (Minimum Criteria)";

            bool testingUsesSoftmax =
                balancerConfiguration.TestingAggregationMethods != null &&
                balancerConfiguration.TestingAggregationMethods.Contains(
                    "Softmax Scaling (Exponential Weighting)");
            bool testingUsesThreshold =
                balancerConfiguration.TestingAggregationMethods != null &&
                balancerConfiguration.TestingAggregationMethods.Contains(
                    "ThresholdBased EvaluationScore (Minimum Criteria)");

            softmaxFactor?.SetEnabled(balancingUsesSoftmax);
            threshold?.SetEnabled(balancingUsesThreshold);
            testingSoftmaxFactor?.SetEnabled(testingUsesSoftmax);
            testingThreshold?.SetEnabled(testingUsesThreshold);
        }

        private void SetupDatabasePicker()
        {
            SelectDatabase = rootElement.Q<DropdownField>("SelectDatabase");
            selectDatabaseButton = rootElement.Q<Button>("SelectDatabaseButton");
            selectedDatabaseLabel = rootElement.Q<Label>("SelectedDatabaseLabel");

            // Older UXML may still contain the dropdown. Hide it rather than failing.
            if (SelectDatabase != null)
            {
                SelectDatabase.style.display = DisplayStyle.None;
            }

            if (selectDatabaseButton == null || selectedDatabaseLabel == null)
            {
                VisualElement parent = SelectDatabase?.parent ?? testingParametersGroup ?? rootElement;
                VisualElement row = new VisualElement { name = "DatabasePickerFallback" };
                row.style.flexDirection = FlexDirection.Row;
                row.style.alignItems = Align.Center;

                selectedDatabaseLabel ??= new Label { name = "SelectedDatabaseLabel" };
                selectedDatabaseLabel.style.flexGrow = 1f;

                selectDatabaseButton ??= new Button { name = "SelectDatabaseButton", text = "Select Database" };
                row.Add(selectedDatabaseLabel);
                row.Add(selectDatabaseButton);
                parent.Add(row);

                Debug.LogWarning(
                    "BalancerSystemEditor.uxml should contain 'SelectedDatabaseLabel' and " +
                    "'SelectDatabaseButton'. A temporary fallback UI was created.");
            }

            RefreshSelectedDatabaseLabel();
            selectDatabaseButton.clicked += OpenDatabasePicker;
        }

        private void OpenDatabasePicker()
        {
            DatabaseSelectionWindow.Show(
                balancerConfiguration.SelectDatabase,
                selectedDatabase =>
                {
                    balancerConfiguration.SelectDatabase = selectedDatabase;
                    EditorUtility.SetDirty(balancerConfiguration);
                    RefreshSelectedDatabaseLabel();
                });
        }

        private void RefreshSelectedDatabaseLabel()
        {
            if (selectedDatabaseLabel == null)
                return;

            selectedDatabaseLabel.text = string.IsNullOrWhiteSpace(balancerConfiguration.SelectDatabase)
                ? "No database selected"
                : balancerConfiguration.SelectDatabase;
        }

        private void UpdateTestingValues()
        {
            TestingVariables(DatabaseFetcher.FetchLatestResults(balancerConfiguration.SelectDatabase, balancerSystem.balancerConfigurations[0]));
            EditorUtility.SetDirty(balancerConfiguration);
            AssetDatabase.SaveAssets();

        }

        private void TestingVariables(Dictionary<string, List<float>> latestData)
        {
            testingGroup.Clear(); // Clear existing testing items
            int x = 0;

            foreach (BalancerConfigTestingItemData balancerConfigTestingItemData in balancerSystem.balancerConfigurations[0].balancerConfigTestingItem)
            {
                BalancerConfigTestingItem balancerConfigTestingItem = new BalancerConfigTestingItem(x, balancerConfiguration, balancerSystem, this);
                testingGroup.Add(balancerConfigTestingItem);

                // Set existing values
                balancerConfigTestingItem.m_Enabled.value = balancerConfigTestingItemData.enabled;
                balancerConfigTestingItem.m_VariableName.value = balancerConfigTestingItemData.variable;

                // Update values from DatabaseFetcher results
                if (latestData.ContainsKey(balancerConfigTestingItemData.variable))
                {
                    List<float> fetchedValues = latestData[balancerConfigTestingItemData.variable];

                    balancerConfigTestingItem.m_Values.Clear();
                    int j = 0;

                    foreach (float fetchedValue in fetchedValues)
                    {
                        BalancerConfigTestingItemValueData balancerConfigTestingItemValueData = new BalancerConfigTestingItemValueData(x, j, balancerConfiguration, balancerSystem, this);
                        balancerConfigTestingItem.m_Values.Add(balancerConfigTestingItemValueData);
                        balancerConfigTestingItemValueData.m_Value.value = fetchedValue;
                        if (balancerConfigTestingItemData.balancerConfigTestingValue.Count > j)
                        {
                            balancerConfigTestingItemData.balancerConfigTestingValue[j].value = fetchedValue;
                        }
                        else
                        {
                            // Add new if missing
                            balancerConfigTestingItemData.balancerConfigTestingValue.Add(new BalancerConfigTestingValue { value = fetchedValue });
                        }

                        balancerConfigTestingItemValueData.m_ElementID.text = j.ToString();
                        j++;
                    }
                }
                else
                {
                    Debug.LogWarning($"No data found for variable: {balancerConfigTestingItemData.variable}");
                }

                x++;
            }
        }

        private void CreateDatabase()
        {
            string jsonData = File.ReadAllText(ResultsManager.m_JsonUpdatedFile);
            //CreateDatabaseTables.CreateDatabaseTable(databaseName.value, jsonData);
        }

        private void UpdateTemplate()
        {
            ResultsManager.UpdateTemplate(balancerSystem.balancerConfigurations[0]);
        }

        private void TestingVariables()
        {
            testingGroup.Clear(); // Clear existing testing items
            int x = 0;
            foreach (BalancerConfigTestingItemData balancerConfigTestingItemData in balancerSystem.balancerConfigurations[0].balancerConfigTestingItem)
            {
                BalancerConfigTestingItem balancerConfigTestingItem = new BalancerConfigTestingItem(x, balancerConfiguration, balancerSystem, this);
                testingGroup.Add(balancerConfigTestingItem);
                balancerConfigTestingItem.m_Enabled.value = balancerConfigTestingItemData.enabled;
                balancerConfigTestingItem.m_VariableName.value = balancerConfigTestingItemData.variable;
                int j = 0;

                if (balancerSystem.balancerConfigurations[0].balancerConfigTestingItem[x].balancerConfigTestingValue.Count > 0)
                {
                    balancerConfigTestingItem.m_Values.Clear();
                    foreach (BalancerConfigTestingValue balancerConfigTestingValue in balancerSystem.balancerConfigurations[0].balancerConfigTestingItem[x].balancerConfigTestingValue)
                    {
                        BalancerConfigTestingItemValueData balancerConfigTestingItemValueData = new BalancerConfigTestingItemValueData(x, j, balancerConfiguration, balancerSystem, this);
                        balancerConfigTestingItem.m_Values.Add(balancerConfigTestingItemValueData);
                        balancerConfigTestingItemValueData.m_Value.value = balancerConfigTestingValue.value;
                        balancerConfigTestingItemValueData.m_ElementID.text = j.ToString();
                        j++;
                    }
                }
                x++;
            }
        }

        #region Display Config Data Functions

        private bool IsEvaluationTabActive()
        {
            string currentTab = controller?.currentTab;
            if (string.IsNullOrWhiteSpace(currentTab))
                return false;

            // "fitness" is intentionally retained for existing UXML/tab IDs.
            return currentTab.Contains("evaluation", StringComparison.OrdinalIgnoreCase) ||
                   currentTab.Contains("objective", StringComparison.OrdinalIgnoreCase) ||
                   currentTab.Contains("fitness", StringComparison.OrdinalIgnoreCase);
        }

        public void UpdateConfig()
        {
            UpdateAggregationSelectorVisibility();
            configList.Clear();
            objectiveGroup.Clear();
            if (controller.currentTab.Contains("balancer", StringComparison.OrdinalIgnoreCase))
            {
                foreach (BalancerConfiguration balancerConfiguration in balancerSystem.balancerConfigurations)
                {
                    BalancerConfigEditor balancerConfigEditor = new BalancerConfigEditor(this, balancerConfiguration, balancerSystem);
                    configList.Add(balancerConfigEditor);
                    for (int j = 0; j < balancerConfiguration.balancerConfigItemGroupData.Count; j++)
                    {
                        BalancerConfigItemGroupData balancerConfigItemGroupData = balancerConfiguration.balancerConfigItemGroupData[j];

                        BalancerConfigItemGroup balancerConfigItemGroup = new BalancerConfigItemGroup(j, balancerConfiguration, balancerSystem, this);

                        balancerConfigEditor.configGroup.Add(balancerConfigItemGroup);

                        balancerConfigItemGroup.m_DefaultMinBound.value = balancerConfigItemGroupData.DefaultMinBound;
                        balancerConfigItemGroup.m_DefaultMaxBound.value = balancerConfigItemGroupData.DefaultMaxBound;

                        for (int i = 0; i < balancerConfigItemGroupData.balancerConfigItemData.Count; i++)
                        {
                            BalancerConfigItem balancerConfigItem = new BalancerConfigItem(j, i, balancerConfigItemGroup.configScript, balancerConfiguration, balancerSystem);
                            BalancerConfigItemData balancerConfigItemData = balancerConfigItemGroupData.balancerConfigItemData[i];

                            balancerConfigEditor.balancerConfigItem = balancerConfigItem;

                            //balancerSystem.balancerConfigItem.Add(balancerConfigItem);
                            balancerConfigItemGroup.m_GroupArea.hierarchy.Add(balancerConfigItem);

                            // Each item owns the dropdown choices for its group's selected script.
                            balancerConfigItem.m_Enabled.SetValueWithoutNotify(balancerConfigItemData.enabled);
                            balancerConfigItem.m_VariableName.SetValueWithoutNotify(balancerConfigItemData.watchVariable);
                            balancerConfigItem.m_DataType.SetValueWithoutNotify(balancerConfigItemData.dataType);
                            balancerConfigItem.m_SQLType.SetValueWithoutNotify(balancerConfigItemData.SQLType);
                            balancerConfigItem.m_MinBound.SetValueWithoutNotify(balancerConfigItemData.MinBound);
                            balancerConfigItem.m_MaxBound.SetValueWithoutNotify(balancerConfigItemData.MaxBound);
                        }
                    }
                }
            }

            if (controller.currentTab.Contains("testing", StringComparison.OrdinalIgnoreCase))
            {
                TestingVariables();
            }

            if (IsEvaluationTabActive())
            {
                if (balancerConfiguration.balancerConfigObjectiveItemGroupData == null ||
                    balancerConfiguration.balancerConfigObjectiveItemGroupData.Count == 0)
                {
                    objectiveGroup.Add(new HelpBox(
                        "No Objective configs are loaded in this BalancerConfiguration. " +
                        "If this asset predates the Fitness → Objective rename, use " +
                        "Game Balancer > Repair Legacy Objective Data From JSON…",
                        HelpBoxMessageType.Warning));
                    return;
                }

                for (int j = 0; j < balancerConfiguration.balancerConfigObjectiveItemGroupData.Count; j++)
                {
                    BalancerConfigObjectiveItemGroup balancerConfigObjectiveItemGroup = new BalancerConfigObjectiveItemGroup(j, balancerConfiguration, balancerSystem, this);
                    BalancerConfigEditor balancerConfigEditor = new BalancerConfigEditor(this, balancerConfiguration, balancerSystem);

                    BalancerConfigObjectiveItemGroupData balancerConfigObjectiveItemGroupData = balancerConfiguration.balancerConfigObjectiveItemGroupData[j];

                    objectiveGroup.Add(balancerConfigObjectiveItemGroup);

                    for (int i = 0; i < balancerConfigObjectiveItemGroupData.balancerConfigObjectiveItemData.Count; i++)
                    {
                        BalancerConfigObjectiveItem balancerConfigObjectiveItem = new BalancerConfigObjectiveItem(j, i, balancerConfigObjectiveItemGroup.configScript, balancerConfiguration, balancerSystem, this);
                        balancerConfigObjectiveItem.balancerConfigObjectiveItemGroup = balancerConfigObjectiveItemGroup;

                        balancerConfigEditor.balancerConfigObjectiveItem = balancerConfigObjectiveItem;

                        BalancerConfigObjectiveData balancerConfigObjectiveItemData = balancerConfigObjectiveItemGroupData.balancerConfigObjectiveItemData[i];
                        UpdateObjectiveOptions(balancerConfigObjectiveItem);
                        //EditorUtility.SetDirty(balancerConfigObjectiveData);
                        EditorUtility.SetDirty(balancerConfiguration);

                        //balancerSystem.balancerConfigItem.Add(balancerConfigItem);
                        balancerConfigObjectiveItemGroup.m_GroupArea.hierarchy.Add(balancerConfigObjectiveItem);
                        {
                            balancerConfigObjectiveItem.m_Enabled.value = balancerConfigObjectiveItemData.enabled;
                            balancerConfigObjectiveItem.RefreshVariableChoices();
                            balancerConfigObjectiveItem.m_VariableName.value = balancerConfigObjectiveItemData.objectiveVariableName;
                            balancerConfigObjectiveItem.m_MaximisedMinimised.value = balancerConfigObjectiveItem.GetMaximisedMinimised(balancerConfigObjectiveItemData.maximisedMinimised).ToString();
                            balancerConfigObjectiveItem.m_TargetValue.value = balancerConfigObjectiveItemData.lowerBound;
                            balancerConfigObjectiveItem.m_TargetValue.value = balancerConfigObjectiveItemData.lowerBound;
                            balancerConfigObjectiveItem.m_Weight.value = balancerConfigObjectiveItemData.weight;
                            if (!useWeights.value)
                            {
                                balancerConfigObjectiveItem.m_Weight.focusable = false;
                                balancerConfigObjectiveItem.m_Weight.style.opacity = 0.4f;

                            }
                            else
                            {
                                balancerConfigObjectiveItem.m_Weight.focusable = true;
                                balancerConfigObjectiveItem.m_Weight.style.opacity = 1f;
                            }
                        }
                    }
                }
            }

        }
        #endregion

        #region Button Functions
        private void AddGroup()
        {
            BalancerConfiguration balancerConfiguration = ScriptableObject.CreateInstance<BalancerConfiguration>();
            this.balancerConfiguration = balancerConfiguration;
            balancerConfiguration.name = "New Config";
            balancerSystem.balancerConfigurations.Add(balancerConfiguration);
            AssetDatabase.AddObjectToAsset(balancerConfiguration, balancerSystem);
            AssetDatabase.SaveAssets();
            EditorUtility.SetDirty(balancerConfiguration);
            UpdateConfig();
        }

        private void AddObjectiveGroup()
        {
            BalancerConfigObjectiveItemGroupData configObjectiveItemGroupData = new BalancerConfigObjectiveItemGroupData();
            balancerConfiguration.balancerConfigObjectiveItemGroupData.Add(configObjectiveItemGroupData);
            EditorUtility.SetDirty(balancerConfiguration);
            UpdateConfig();
        }

        private void RemoveAll()
        {
            if (EditorUtility.DisplayDialog("Delete All Configs", "Are you sure you want to delete all of the configs, this cannot be undone?", "Delete All", "Cancel"))
            {
                for (int i = balancerSystem.balancerConfigurations.Count - 1; i >= 0; i--)
                {
                    AssetDatabase.RemoveObjectFromAsset(balancerSystem.balancerConfigurations[i]);
                    balancerSystem.balancerConfigurations.RemoveAt(i);
                }
                AssetDatabase.SaveAssets();
                //AssetDatabase.Refresh();
                EditorUtility.SetDirty(balancerConfiguration);
                UpdateConfig();
            }
        }

        private void RemoveAllObjective()
        {
            if (EditorUtility.DisplayDialog(
                "Delete All Objective Configs",
                "Are you sure you want to delete all objective configs? This cannot be undone.",
                "Delete All",
                "Cancel"))
            {
                Undo.RecordObject(balancerConfiguration, "Delete All Objective Configs");
                balancerConfiguration.balancerConfigObjectiveItemGroupData.Clear();
                EditorUtility.SetDirty(balancerConfiguration);
                AssetDatabase.SaveAssets();
                UpdateConfig();
            }
        }

        internal void AddConfig(BalancerConfiguration balancerConfiguration)
        {
            BalancerConfigItemGroupData configItemGroupData = new BalancerConfigItemGroupData();
            balancerConfiguration.balancerConfigItemGroupData.Add(configItemGroupData);
            EditorUtility.SetDirty(balancerConfiguration);
            UpdateConfig();
        }

        private void AddTestingItemConfig()
        {
            AddTestingItem(balancerConfiguration);
        }
        private void ExportConfigToFile()
        {
            AssetDatabase.SaveAssets();
            ConfigExporter.ExportConfigToStreamingAssets(balancerConfiguration);
        }

        public static void ReserializeAll()
        {
            var guids = AssetDatabase.FindAssets("t:BalancerConfiguration");
            foreach (var guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var config = AssetDatabase.LoadAssetAtPath<BalancerConfiguration>(path);
                EditorUtility.SetDirty(config);
            }
            AssetDatabase.ForceReserializeAssets();
        }


        internal void AddTestingItem(BalancerConfiguration balancerConfiguration)
        {
            BalancerConfigTestingItemData testingItemData = new BalancerConfigTestingItemData();
            balancerConfiguration.balancerConfigTestingItem.Add(testingItemData);
            EditorUtility.SetDirty(balancerConfiguration);
            UpdateConfig();
        }

        public void RemoveConfig(BalancerConfiguration balancerConfiguration, BalancerConfigItem balancerConfigItem)
        {
            balancerSystem.balancerConfigurations.Remove(balancerConfiguration);
            AssetDatabase.RemoveObjectFromAsset(balancerConfiguration);
            AssetDatabase.SaveAssets();
            EditorUtility.SetDirty(balancerConfiguration);
            UpdateConfig();
        }

        #endregion
    }
}