using System;
using System.Data;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEditor.UIElements;
using UnityEditor;
using System.Reflection;
using System.Collections.Generic;

namespace GameBalancer.Framework
{
    public enum MaximisedMinimised
    {
        Maximised = 1,
        Minimised = 0
    }

    public class BalancerConfigObjectiveItem : VisualElement
    {
        private BalancerSystem balancerSystem;
        private List<BalancerConfigObjectiveData> balancerConfigObjectiveData;

        public BalancerConfiguration balancerConfiguration;

        public Label m_ID;
        public Toggle m_Enabled;
        public TextField m_PermutationId;
        public DropdownField m_VariableName;
        public DropdownField m_ValueComparison;
        public DropdownField m_MaximisedMinimised;
        public FloatField m_TargetValue;
        public FloatField m_Weight;
        public FloatField m_MaxBound;
        public Button m_DeleteButton;
        public ObjectField script;
        public BalancerSystemEditor balancerSystemEditor;
        public BalancerConfigObjectiveItemGroup balancerConfigObjectiveItemGroup;

        [SerializeField] int itemIndex;
        [SerializeField] int groupIndex;
        private FloatField m_AbsoluteMax;
        private FloatField m_LowerBound;
        private FloatField m_UpperBound;

        public BalancerConfigObjectiveItem(int groupIndex, int itemIndex, ObjectField script, BalancerConfiguration balancerConfiguration, BalancerSystem balancerSystem, BalancerSystemEditor balancerSystemEditor)
        {
            InitValues(groupIndex, itemIndex);
            this.script = script;
            this.balancerConfiguration = balancerConfiguration;
            this.balancerSystem = balancerSystem;
            this.balancerSystemEditor = balancerSystemEditor;

            VisualTreeAsset visualTree =
                AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(
                    "Assets/BalancingTool/Resources/BalancerConfigObjectiveItem.uxml") ??
                AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(
                    "Assets/BalancingTool/Resources/BalancerConfigFitnessItem.uxml");

            if (visualTree == null)
                throw new InvalidOperationException(
                    "Could not load BalancerConfigObjectiveItem.uxml or legacy BalancerConfigFitnessItem.uxml.");

            visualTree.CloneTree(this);

            StyleSheet stylesheet = AssetDatabase.LoadAssetAtPath<StyleSheet>("Assets/BalancingTool/Resources/BalancerConfigEditor.uss");
            this.styleSheets.Add(stylesheet);

            m_DeleteButton = this.Query<Button>("DeleteButton").First();
            m_DeleteButton.clicked += Delete;

            if (script != null)
                script.RegisterValueChangedCallback(VariableTypeChanged);

            balancerConfigObjectiveData = balancerConfiguration.balancerConfigObjectiveItemGroupData[groupIndex].balancerConfigObjectiveItemData;
            m_PermutationId = this.Query<TextField>("PermutationId").First();

            m_PermutationId.value =
                balancerConfigObjectiveData.Count > itemIndex
                    ? balancerConfigObjectiveData[itemIndex].permutationId ?? string.Empty
                    : string.Empty;

            m_PermutationId.RegisterValueChangedCallback(e =>
            {
                string newId = SanitisePermutationId(e.newValue);

                Undo.RecordObject(balancerConfiguration, "Change Objective ID");
                if (balancerSystem != null)
                    Undo.RecordObject(balancerSystem, "Change Objective ID");

                var objective = balancerConfigObjectiveData[itemIndex];
                objective.permutationId = newId;
                balancerConfigObjectiveData[itemIndex] = objective;
                m_PermutationId.SetValueWithoutNotify(newId);

                EditorUtility.SetDirty(balancerConfiguration);
                if (balancerSystem != null)
                    EditorUtility.SetDirty(balancerSystem);

                balancerSystemEditor?.UpdateConfig();
                AssetDatabase.SaveAssets();
            });

            m_PermutationId.RegisterCallback<FocusOutEvent>(_ =>
            {
                EditorUtility.SetDirty(balancerConfiguration);
                if (balancerSystem != null)
                    EditorUtility.SetDirty(balancerSystem);
                AssetDatabase.SaveAssets();
            });

            m_Enabled = this.Query<Toggle>("enabled").First();
            m_Enabled.value = balancerConfigObjectiveData.Count > itemIndex ? balancerConfigObjectiveData[itemIndex].enabled : true;
            m_Enabled.RegisterCallback<ChangeEvent<bool>>(
                e =>
                {

                    if (!(balancerConfigObjectiveData[itemIndex].enabled == e.newValue))
                    {
                        var tempBalancerConfigItemData = balancerConfigObjectiveData[itemIndex];
                        tempBalancerConfigItemData.enabled = e.newValue;
                        balancerConfigObjectiveData[itemIndex] = tempBalancerConfigItemData;
                        //EditorUtility.SetDirty(balancerConfigObjectiveData[itemIndex]);
                        EditorUtility.SetDirty(balancerConfiguration);
                    }
                }
            );

            m_VariableName = this.Query<DropdownField>("variable").First();
            RefreshVariableChoices();
            m_VariableName.value = balancerConfigObjectiveData.Count > itemIndex ? balancerConfigObjectiveData[itemIndex].objectiveVariableName : "";
            m_VariableName.RegisterCallback<ChangeEvent<string>>(
                e =>
                {
                    if (!(balancerConfigObjectiveData[itemIndex].objectiveVariableName == e.newValue))
                    {
                        var tempBalancerConfigItemData = balancerConfigObjectiveData[itemIndex];
                        tempBalancerConfigItemData.objectiveVariableName = e.newValue;
                        balancerConfigObjectiveData[itemIndex] = tempBalancerConfigItemData;
                        //EditorUtility.SetDirty(balancerConfigObjectiveData[itemIndex]);
                        EditorUtility.SetDirty(balancerConfiguration);
                    }
                }
            );

            //m_ValueComparison = this.Query<DropdownField>("ValueComparison").First();
            //m_ValueComparison.choices = Enum.GetValues(typeof(DataComparison)).Cast<DataComparison>().Select(v => v.ToString()).ToList();
            //m_ValueComparison.value = balancerConfigObjectiveData.Count > itemIndex ? balancerConfigObjectiveData[itemIndex].valueComparison : "";
            //m_ValueComparison.RegisterCallback<ChangeEvent<string>>(
            //    e =>
            //    {
            //        if (!(balancerConfigObjectiveData[itemIndex].valueComparison == e.newValue))
            //        {
            //            var tempBalancerConfigItemData = balancerConfigObjectiveData[itemIndex];
            //            tempBalancerConfigItemData.valueComparison = e.newValue;
            //            balancerConfigObjectiveData[itemIndex] = tempBalancerConfigItemData;
            //            //EditorUtility.SetDirty(balancerConfigObjectiveData[itemIndex]);
            //            EditorUtility.SetDirty(balancerConfiguration);
            //        }
            //    }
            //);

            m_MaximisedMinimised = this.Query<DropdownField>("MinMax").First();
            m_MaximisedMinimised.choices = Enum.GetValues(typeof(MaximisedMinimised)).Cast<MaximisedMinimised>().Select(v => v.ToString()).ToList();
            m_MaximisedMinimised.visible = true;
            m_MaximisedMinimised.value = balancerConfigObjectiveData.Count > itemIndex ? GetMaximisedMinimised(balancerConfigObjectiveData[itemIndex].maximisedMinimised).ToString() : (MaximisedMinimised.Minimised).ToString();
            m_MaximisedMinimised.RegisterCallback<ChangeEvent<string>>(
                e =>
                {
                    if (!(balancerConfigObjectiveData[itemIndex].maximisedMinimised == SetMaximisedMinimised(e.newValue)))
                    {
                        var tempBalancerConfigItemData = balancerConfigObjectiveData[itemIndex];
                        tempBalancerConfigItemData.maximisedMinimised = SetMaximisedMinimised(e.newValue);
                        balancerConfigObjectiveData[itemIndex] = tempBalancerConfigItemData;

                        //EditorUtility.SetDirty(balancerConfigObjectiveData[itemIndex]);
                        EditorUtility.SetDirty(balancerConfiguration);
                    }
                }
            );

            m_TargetValue = this.Query<FloatField>("TargetValue").First();
            m_TargetValue.value = balancerConfigObjectiveData.Count > itemIndex ? balancerConfigObjectiveData[itemIndex].lowerBound : 0;
            m_TargetValue.RegisterCallback<ChangeEvent<float>>(
                e =>
                {
                    if (!(balancerConfigObjectiveData[itemIndex].lowerBound == e.newValue))
                    {
                        var tempBalancerConfigItemData = balancerConfigObjectiveData[itemIndex];
                        tempBalancerConfigItemData.lowerBound = e.newValue;
                        balancerConfigObjectiveData[itemIndex] = tempBalancerConfigItemData;
                        //EditorUtility.SetDirty(balancerConfigObjectiveData[itemIndex]);
                        EditorUtility.SetDirty(balancerConfiguration);
                    }
                }
            );

            m_Weight = this.Query<FloatField>("Weight").First();
            m_Weight.value = balancerConfigObjectiveData.Count > itemIndex ? balancerConfigObjectiveData[itemIndex].weight : 0;
            m_Weight.RegisterCallback<ChangeEvent<float>>(
                e =>
                {


                    if (!(balancerConfigObjectiveData[itemIndex].weight == e.newValue))
                    {
                        var tempBalancerConfigItemData = balancerConfigObjectiveData[itemIndex];
                        float clamped = Mathf.Clamp(e.newValue, 0f, 10f);
                        m_Weight.SetValueWithoutNotify(clamped);
                        tempBalancerConfigItemData.weight = clamped;
                        balancerConfigObjectiveData[itemIndex] = tempBalancerConfigItemData;
                        //EditorUtility.SetDirty(balancerConfigObjectiveData[itemIndex]);
                        EditorUtility.SetDirty(balancerConfiguration);
                    }
                }
            );

            m_AbsoluteMax = this.Query<FloatField>("AbsoluteMax").First();
            m_AbsoluteMax.value = balancerConfigObjectiveData.Count > itemIndex ? balancerConfigObjectiveData[itemIndex].upperBound : 0;
            m_AbsoluteMax.RegisterValueChangedCallback(e =>
            {
                if (balancerConfigObjectiveData[itemIndex].upperBound != e.newValue)
                {
                    var temp = balancerConfigObjectiveData[itemIndex];
                    temp.upperBound = e.newValue;
                    balancerConfigObjectiveData[itemIndex] = temp;
                    EditorUtility.SetDirty(balancerConfiguration);
                }
            });

            m_LowerBound = this.Query<FloatField>("LowerBound").First();
            m_LowerBound.value = balancerConfigObjectiveData.Count > itemIndex ? balancerConfigObjectiveData[itemIndex].minBound : 0;
            m_LowerBound.RegisterCallback<ChangeEvent<float>>(
                e =>
                {
                    if (!(balancerConfigObjectiveData[itemIndex].minBound == e.newValue))
                    {
                        var tempBalancerConfigItemData = balancerConfigObjectiveData[itemIndex];
                        tempBalancerConfigItemData.minBound = e.newValue;
                        balancerConfigObjectiveData[itemIndex] = tempBalancerConfigItemData;
                        //EditorUtility.SetDirty(balancerConfigObjectiveData[itemIndex]);
                        EditorUtility.SetDirty(balancerConfiguration);
                    }
                }
            );


            m_UpperBound = this.Query<FloatField>("UpperBound").First();
            m_UpperBound.value = balancerConfigObjectiveData.Count > itemIndex ? balancerConfigObjectiveData[itemIndex].maxBound : 0;
            m_UpperBound.RegisterCallback<ChangeEvent<float>>(
                e =>
                {
                    if (!(balancerConfigObjectiveData[itemIndex].maxBound == e.newValue))
                    {
                        var tempBalancerConfigItemData = balancerConfigObjectiveData[itemIndex];
                        tempBalancerConfigItemData.maxBound = e.newValue;
                        balancerConfigObjectiveData[itemIndex] = tempBalancerConfigItemData;
                        //EditorUtility.SetDirty(balancerConfigObjectiveData[itemIndex]);
                        EditorUtility.SetDirty(balancerConfiguration);
                    }
                }
            );
        }

        private static string SanitisePermutationId(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return string.Empty;

            return new string(
                value
                    .Trim()
                    .ToUpperInvariant()
                    .Select(character =>
                        char.IsLetterOrDigit(character) || character == '_'
                            ? character
                            : '_')
                    .ToArray());
        }

        public MaximisedMinimised GetMaximisedMinimised(bool i)
        {
            if (i == false)
                return MaximisedMinimised.Minimised;
            else
                return MaximisedMinimised.Maximised;
        }

        public bool SetMaximisedMinimised(string i)
        {
            if (i == "Maximised")
                return true;

            return false;
        }

        public void SetItemIndex(int i)
        {
            itemIndex = i;
        }

        public void SetGroupIndex(int i)
        {
            groupIndex = i;
        }

        public void Delete()
        {
            this.RemoveFromHierarchy();
            balancerConfigObjectiveData.RemoveAt(itemIndex);
            //balancerSystem.balancerConfigItem.RemoveAt(itemIndex);
            EditorUtility.SetDirty(balancerConfiguration);
            balancerSystemEditor.UpdateConfig();

        }

        public void InitValues(int groupIndex, int itemIndex)
        {
            SetGroupIndex(groupIndex);
            SetItemIndex(itemIndex);
        }


        public void RefreshVariableChoices()
        {
            if (m_VariableName == null)
                return;

            string selected = m_VariableName.value;
            m_VariableName.choices = script != null
                ? BalancerEditorUtility.GetBalancerFieldNames(script.value)
                : new List<string>();

            if (!string.IsNullOrEmpty(selected) && m_VariableName.choices.Contains(selected))
            {
                m_VariableName.SetValueWithoutNotify(selected);
            }
            else if (balancerConfigObjectiveData != null &&
                     balancerConfigObjectiveData.Count > itemIndex)
            {
                string saved = balancerConfigObjectiveData[itemIndex].objectiveVariableName;
                if (!string.IsNullOrEmpty(saved) && m_VariableName.choices.Contains(saved))
                    m_VariableName.SetValueWithoutNotify(saved);
            }
        }

        public void VariableTypeChanged(ChangeEvent<UnityEngine.Object> evt)
        {
            try
            {
                if (script != null)
                    RefreshVariableChoices();
            }
            catch (Exception e)
            {
                Debug.Log("An exception occurred: {0}" + e.Message);
            }
        }
    }
}
