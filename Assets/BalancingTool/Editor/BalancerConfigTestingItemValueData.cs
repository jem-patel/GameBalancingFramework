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
    public class BalancerConfigTestingItemValueData : VisualElement
    {
        private BalancerSystem balancerSystem;
        public Toggle m_Enabled;
        public FloatField m_Value;
        public Label m_ElementID;
        public Button m_DeleteButton;
        public BalancerConfiguration balancerConfiguration;
        [SerializeField] int itemIndex;
        [SerializeField] int groupIndex;
        public BalancerSystemEditor balancerSystemEditor;

        public BalancerConfigTestingItemValueData(int groupIndex, int itemIndex, BalancerConfiguration balancerConfiguration, BalancerSystem balancerSystem, BalancerSystemEditor balancerSystemEditor)
        {
            InitValues(groupIndex, itemIndex);

            this.balancerConfiguration = balancerConfiguration;
            this.balancerSystem = balancerSystem;
            this.balancerSystemEditor = balancerSystemEditor;

            List<BalancerConfigTestingValue> balancerConfigTestingValue = balancerConfiguration.balancerConfigTestingItem[groupIndex].balancerConfigTestingValue;

            VisualTreeAsset visualTree = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/BalancingTool/Resources/BalancerConfigTestingValue.uxml");
            visualTree.CloneTree(this);

            StyleSheet stylesheet = AssetDatabase.LoadAssetAtPath<StyleSheet>("Assets/BalancingTool/Resources/BalancerConfigEditor.uss");
            this.styleSheets.Add(stylesheet);

            m_DeleteButton = this.Query<Button>("DeleteButton").First();
            m_DeleteButton.clicked += Delete;

            m_Value = this.Query<FloatField>("value").First();
            m_Value.value = balancerConfigTestingValue.Count > itemIndex ? balancerConfigTestingValue[itemIndex].value : 0;
            m_Value.RegisterCallback<ChangeEvent<float>>(
                e =>
                {
                    if (!(balancerConfiguration.balancerConfigTestingItem[groupIndex].balancerConfigTestingValue[itemIndex].value == e.newValue))
                    {
                        var tempBalancerConfigItemData = balancerConfigTestingValue[itemIndex];
                        tempBalancerConfigItemData.value = e.newValue;
                        balancerConfigTestingValue[itemIndex] = tempBalancerConfigItemData;
                        EditorUtility.SetDirty(balancerConfiguration);
                    }
                }
            );

            m_ElementID = this.Query<Label>("ElementID").First();
            m_ElementID.text = itemIndex.ToString();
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
            balancerConfiguration.balancerConfigTestingItem[groupIndex].balancerConfigTestingValue.RemoveAt(itemIndex);
            //balancerSystem.balancerConfigItem.RemoveAt(itemIndex);
            EditorUtility.SetDirty(balancerConfiguration);
            balancerSystemEditor.UpdateConfig();

        }
    }
}

