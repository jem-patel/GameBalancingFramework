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
    public class BalancerConfigTestingItem : VisualElement
    {
        [SerializeField] private BalancerSystem balancerSystem;
        [SerializeField] private BalancerConfiguration balancerConfiguration;
        public Toggle m_Enabled;
        public DropdownField m_VariableName;
        //public FloatField m_Value;
        public Foldout m_Values;
        [SerializeField] int groupIndex;
        //[SerializeField] int itemIndex;
        public Button m_DeleteButton;
        public Button m_AddItem;
        public BalancerSystemEditor balancerSystemEditor;

        public BalancerConfigTestingItem(int groupIndex, BalancerConfiguration balancerConfiguration, BalancerSystem balancerSystem, BalancerSystemEditor balancerSystemEditor)
        {
            InitValues(groupIndex);

            this.balancerConfiguration = balancerConfiguration;
            this.balancerSystem = balancerSystem;
            this.balancerSystemEditor = balancerSystemEditor;

            BalancerConfigTestingItemData balancerConfigTestingItem = balancerConfiguration.balancerConfigTestingItem[groupIndex];

            VisualTreeAsset visualTree = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/BalancingTool/Resources/BalancerConfigTestingItem.uxml");
            visualTree.CloneTree(this);

            StyleSheet stylesheet = AssetDatabase.LoadAssetAtPath<StyleSheet>("Assets/BalancingTool/Resources/BalancerConfigEditor.uss");
            this.styleSheets.Add(stylesheet);

            m_DeleteButton = this.Query<Button>("DeleteButton").First();
            m_DeleteButton.clicked += Delete;

            m_AddItem = this.Query<Button>("AddItem").First();
            m_AddItem.clicked += AddItem;

            m_Values = this.Query<Foldout>("foldout").First();

            m_Enabled = this.Query<Toggle>("enabled").First();
            m_Enabled.value = balancerConfigTestingItem.enabled;
            m_Enabled.RegisterCallback<ChangeEvent<bool>>(
                e =>
                {

                    if (!(balancerConfigTestingItem.enabled == e.newValue))
                    {
                        var tempBalancerConfigItemData = balancerConfigTestingItem;
                        tempBalancerConfigItemData.enabled = e.newValue;
                        balancerConfiguration.balancerConfigTestingItem[groupIndex] = tempBalancerConfigItemData;
                        balancerConfigTestingItem = tempBalancerConfigItemData;
                        EditorUtility.SetDirty(balancerConfiguration);
                    }
                }
            );

            m_VariableName = this.Query<DropdownField>("variable").First();
            m_VariableName.value = balancerConfigTestingItem.variable;
            m_VariableName.RegisterCallback<ChangeEvent<string>>(
                e =>
                {

                    if (!(balancerConfigTestingItem.variable == e.newValue))
                    {
                        var tempBalancerConfigItemData = balancerConfigTestingItem;
                        tempBalancerConfigItemData.variable = e.newValue;
                        balancerConfiguration.balancerConfigTestingItem[groupIndex] = tempBalancerConfigItemData;
                        balancerConfigTestingItem = tempBalancerConfigItemData;
                        EditorUtility.SetDirty(balancerConfiguration);
                    }
                }
            );

            m_VariableName.choices = choices();          
        }

        List<string> choices()
        {
            List<string> variableChoices = new List<string>();

            foreach (BalancerConfiguration config in balancerSystem.balancerConfigurations)
            {
                foreach (BalancerConfigItemGroupData groupData in config.balancerConfigItemGroupData)
                {
                    foreach (BalancerConfigItemData itemData in groupData.balancerConfigItemData)
                    {
                        variableChoices.Add(itemData.watchVariable);
                    }
                }
            }

            return variableChoices
                .Where(value => !string.IsNullOrWhiteSpace(value))
                .Distinct()
                .OrderBy(value => value)
                .ToList();
        }


        public void InitValues(int groupIndex)
        {
            SetGroupIndex(groupIndex);
        }

        //public void SetItemIndex(int i)
        //{
        //    itemIndex = i;
        //}            
        
        public void SetGroupIndex(int i)
        {
            groupIndex = i;
        }           
        
        public void AddItem()
        {
            var values = balancerConfiguration.balancerConfigTestingItem[groupIndex].balancerConfigTestingValue;
            int itemIndex = values.Count;
            values.Add(new BalancerConfigTestingValue());

            var valueElement = new BalancerConfigTestingItemValueData(
                groupIndex, itemIndex, balancerConfiguration, balancerSystem, balancerSystemEditor);
            m_Values.Add(valueElement);
            EditorUtility.SetDirty(balancerConfiguration);
            balancerSystemEditor.UpdateConfig();
        }

        public void Delete()
        {
            this.RemoveFromHierarchy();
            balancerConfiguration.balancerConfigTestingItem[groupIndex].balancerConfigTestingValue.Clear();
            balancerConfiguration.balancerConfigTestingItem.RemoveAt(groupIndex);
            EditorUtility.SetDirty(balancerConfiguration);
            balancerSystemEditor.UpdateConfig();
        }
    }
}

