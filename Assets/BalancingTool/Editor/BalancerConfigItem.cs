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
    public enum DataType
    {
       INT,
       FLOAT,
       STRING,
       BOOL
    }

    public class BalancerConfigItem : VisualElement
    {
        private BalancerSystem balancerSystem;
        public Toggle m_Enabled;
        public DropdownField m_VariableName;
        public DropdownField m_DataType;
        public DropdownField m_SQLType;
        public FloatField m_MinBound;
        public FloatField m_MaxBound;
        public Button m_DeleteButton;
        public ObjectField script;
        public BalancerConfiguration balancerConfiguration;
        [SerializeField] int itemIndex;
        [SerializeField] int groupIndex;

        public BalancerConfigItem(int groupIndex, int itemIndex, ObjectField script, BalancerConfiguration balancerConfiguration, BalancerSystem balancerSystem)
        {
            InitValues(groupIndex, itemIndex);

            this.script = script;
            this.balancerConfiguration = balancerConfiguration;
            this.balancerSystem = balancerSystem;

            List<BalancerConfigItemData> balancerConfigItemData = balancerConfiguration.balancerConfigItemGroupData[groupIndex].balancerConfigItemData;

            VisualTreeAsset visualTree = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/BalancingTool/Resources/BalancerConfigItem.uxml");
            visualTree.CloneTree(this);

            StyleSheet stylesheet = AssetDatabase.LoadAssetAtPath<StyleSheet>("Assets/BalancingTool/Resources/BalancerConfigEditor.uss");
            this.styleSheets.Add(stylesheet);

            m_VariableName = this.Query<DropdownField>("variable").First();
            m_DataType = this.Query<DropdownField>("DataType").First();
            m_SQLType = this.Query<DropdownField>("SQLType").First();
            m_MinBound = this.Query<FloatField>("minBound").First();
            m_MaxBound = this.Query<FloatField>("maxBound").First();
            m_SQLType.visible = true;
            m_DeleteButton = this.Query<Button>("DeleteButton").First();

            m_DeleteButton.clicked += Delete;
            m_DataType.choices = Enum.GetValues(typeof(DataType)).Cast<DataType>().Select(v => v.ToString()).ToList();
            m_SQLType.choices = Enum.GetValues(typeof(SqlDbType)).Cast<SqlDbType>().Select(v => v.ToString()).ToList();
            m_DataType.RegisterValueChangedCallback(DataTypeChanged);

            if (script != null)
            {
                script.RegisterValueChangedCallback(VariableTypeChanged);
                RefreshVariableChoices();
            }

            m_Enabled = this.Query<Toggle>("enabled").First();
            m_Enabled.value = balancerConfigItemData[itemIndex].enabled;
            m_Enabled.RegisterCallback<ChangeEvent<bool>>(
                e =>
                {

                    if (!(balancerConfigItemData[itemIndex].enabled == e.newValue))
                    {
                        var tempBalancerConfigItemData = balancerConfigItemData[itemIndex];
                        tempBalancerConfigItemData.enabled = e.newValue;
                        balancerConfigItemData[itemIndex] = tempBalancerConfigItemData;
                        //EditorUtility.SetDirty(balancerConfigItemData[itemIndex]);
                        EditorUtility.SetDirty(balancerConfiguration);
                    }
                }
            );

            m_VariableName.value = balancerConfiguration.balancerConfigItemGroupData[groupIndex].balancerConfigItemData.Count > itemIndex ? balancerConfigItemData[itemIndex].watchVariable : "";
            m_VariableName.RegisterCallback<ChangeEvent<string>>(
                e =>
                {

                    if (!(balancerConfigItemData[itemIndex].watchVariable == e.newValue))
                    {
                        var tempBalancerConfigItemData = balancerConfigItemData;
                        tempBalancerConfigItemData[itemIndex].watchVariable = e.newValue;
                        balancerConfigItemData = tempBalancerConfigItemData;
                        //EditorUtility.SetDirty(balancerConfigItemData[itemIndex]);
                        EditorUtility.SetDirty(balancerConfiguration);
                    }
                }
            );

            m_DataType.value = balancerConfiguration.balancerConfigItemGroupData[groupIndex].balancerConfigItemData.Count > itemIndex ? balancerConfigItemData[itemIndex].dataType : "";
            m_DataType.RegisterCallback<ChangeEvent<string>>(
                e =>
                {
                    if (!(balancerConfigItemData[itemIndex].dataType == e.newValue))
                    {
                        var tempBalancerConfigItemData = balancerConfigItemData;
                        tempBalancerConfigItemData[itemIndex].dataType = e.newValue;
                        balancerConfigItemData = tempBalancerConfigItemData;
                        //EditorUtility.SetDirty(balancerConfigItemData[itemIndex]);
                        EditorUtility.SetDirty(balancerConfiguration);
                    }
                }
            );

            m_SQLType.value = balancerConfiguration.balancerConfigItemGroupData[groupIndex].balancerConfigItemData.Count > itemIndex ? balancerConfigItemData[itemIndex].SQLType : "";
            m_SQLType.RegisterCallback<ChangeEvent<string>>(
                e =>
                {
                    if (!(balancerConfigItemData[itemIndex].SQLType == e.newValue))
                    {
                        var tempBalancerConfigItemData = balancerConfigItemData;
                        tempBalancerConfigItemData[itemIndex].SQLType = e.newValue;
                        balancerConfigItemData = tempBalancerConfigItemData;
                        //EditorUtility.SetDirty(balancerConfigItemData[itemIndex]);
                        EditorUtility.SetDirty(balancerConfiguration);
                    }
                }
            );

            m_MinBound.value = balancerConfiguration.balancerConfigItemGroupData[groupIndex].balancerConfigItemData.Count > itemIndex ? balancerConfigItemData[itemIndex].MinBound : balancerConfiguration.balancerConfigItemGroupData[groupIndex].DefaultMinBound;
            m_MinBound.RegisterCallback<ChangeEvent<float>>(
                e =>
                {
                    //if (!(balancerConfiguration.balancerConfigItemGroupData[groupIndex].balancerConfigItemData.Any(item => item.MaxBound == e.newValue)))

                    if (!(balancerConfigItemData[itemIndex].MinBound == e.newValue))
                    {
                        var tempBalancerConfigItemData = balancerConfigItemData;
                        tempBalancerConfigItemData[itemIndex].MinBound = e.newValue;
                        balancerConfigItemData = tempBalancerConfigItemData;
                        //EditorUtility.SetDirty(balancerConfigItemData[itemIndex]);
                        EditorUtility.SetDirty(balancerConfiguration);
                    }
                }
            );

            m_MaxBound.value = balancerConfiguration.balancerConfigItemGroupData[groupIndex].balancerConfigItemData.Count > itemIndex ? balancerConfigItemData[itemIndex].MaxBound : balancerConfiguration.balancerConfigItemGroupData[groupIndex].DefaultMaxBound;
            m_MaxBound.RegisterCallback<ChangeEvent<float>>(
                e =>
                {
                    //if (!(balancerConfiguration.balancerConfigItemGroupData[groupIndex].balancerConfigItemData.Any(item => item.MaxBound == e.newValue)))

                    if (!(balancerConfigItemData[itemIndex].MaxBound == e.newValue))
                    {


                        var tempBalancerConfigItemData = balancerConfigItemData;
                        tempBalancerConfigItemData[itemIndex].MaxBound = e.newValue;
                        balancerConfigItemData = tempBalancerConfigItemData;
                        //EditorUtility.SetDirty(balancerConfigItemData[itemIndex]);
                        EditorUtility.SetDirty(balancerConfiguration);
                    }
                }
            );
        }

        public void InitValues(int groupIndex, int itemIndex)
        {
            SetGroupIndex(groupIndex);
            SetItemIndex(itemIndex);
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
            balancerConfiguration.balancerConfigItemGroupData[groupIndex].balancerConfigItemData.RemoveAt(itemIndex);
            //balancerSystem.balancerConfigItem.RemoveAt(itemIndex);
            EditorUtility.SetDirty(balancerConfiguration);
        }

        public void DataTypeChanged(ChangeEvent<string> evt)
        {
            Enum.TryParse(m_DataType.value, out DataType m_DataTypeCurrent);

            switch (m_DataTypeCurrent)
            {
                case DataType.INT:
                    m_SQLType.value = SqlDbType.Int.ToString();
                    break;
                case DataType.FLOAT:
                    m_SQLType.value = SqlDbType.Float.ToString();
                    break;
                case DataType.STRING:
                    m_SQLType.value = SqlDbType.VarChar.ToString();
                    break;
                case DataType.BOOL:
                    m_SQLType.value = SqlDbType.Bit.ToString();
                    break;
                default:
                    break;
            }
        }

        public void VariableTypeChanged(ChangeEvent<UnityEngine.Object> evt)
        {
            RefreshVariableChoices();
        }

        private void RefreshVariableChoices()
        {
            try
            {
                var monoScript = script?.value as MonoScript;
                var scriptType = monoScript?.GetClass();

                if (scriptType == null)
                {
                    m_VariableName.choices = new List<string>();
                    return;
                }

                var fieldNames = scriptType
                    .GetFields(BindingFlags.Instance | BindingFlags.Public)
                    .Where(field => Attribute.IsDefined(field, typeof(BalancerAttribute)))
                    .Select(field => field.Name)
                    .Distinct()
                    .OrderBy(name => name)
                    .ToList();

                m_VariableName.choices = fieldNames;

                string savedValue = balancerConfiguration
                    .balancerConfigItemGroupData[groupIndex]
                    .balancerConfigItemData[itemIndex]
                    .watchVariable;

                if (!string.IsNullOrEmpty(savedValue) && fieldNames.Contains(savedValue))
                {
                    m_VariableName.SetValueWithoutNotify(savedValue);
                }
                else if (fieldNames.Count > 0)
                {
                    m_VariableName.SetValueWithoutNotify(fieldNames[0]);
                }
            }
            catch (Exception e)
            {
                Debug.LogError($"Failed to load control variables for group {groupIndex}: {e.Message}");
                m_VariableName.choices = new List<string>();
            }
        }
    }
}

