using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace GameBalancer.Framework
{
    public class BalancerConfigObjectiveItemGroup : VisualElement
    {
        public ListView m_GroupArea;
        public Button m_AddItem;
        public Button m_DeleteButton;
        public bool m_Visability;
        public VisualElement tree;
        public BalancerSystemEditor balancerSystemEditor;

        public ObjectField script;
        public ObjectField configScript;
        public BalancerConfiguration balancerConfiguration;
        private BalancerSystem balancerSystem;
        [SerializeField] int groupIndex;

        public Label withMaxMin;
        public Label withoutMaxMin;

        public BalancerConfigObjectiveItemGroup(int groupIndex, BalancerConfiguration balancerConfiguration, BalancerSystem balancerSystem, BalancerSystemEditor balancerSystemEditor)
        {
            InitValues(groupIndex);
            this.balancerConfiguration = balancerConfiguration;
            this.balancerSystem = balancerSystem;
            this.balancerSystemEditor = balancerSystemEditor;

            VisualTreeAsset template =
                Resources.Load<VisualTreeAsset>("BalancerConfigObjectiveItemGroup") ??
                Resources.Load<VisualTreeAsset>("BalancerConfigFitnessItemGroup");

            if (template == null)
                throw new InvalidOperationException(
                    "Could not load BalancerConfigObjectiveItemGroup or legacy BalancerConfigFitnessItemGroup UXML.");

            tree = template.CloneTree();

            hierarchy.Add(tree);
            m_GroupArea = tree.Q<ListView>("GroupArea");
            m_AddItem = tree.Q<Button>("AddItem");
            m_DeleteButton = tree.Q<Button>("DeleteButton");

            m_DeleteButton.clicked += () => Delete();

            m_AddItem.clicked += AddItem;
            configScript = this.Query<ObjectField>("configScript").First();
            SetupConfigScriptField(configScript, balancerConfiguration.balancerConfigObjectiveItemGroupData, groupIndex);

            withMaxMin = this.Query<Label>("withMaxMin").First();
            withoutMaxMin = this.Query<Label>("withoutMaxMin").First();


            balancerConfiguration.balancerConfigObjectiveItemGroupData[groupIndex].configScript = balancerConfiguration.balancerConfigObjectiveItemGroupData.Count > groupIndex ? balancerConfiguration.balancerConfigObjectiveItemGroupData[groupIndex].configScript : null; ;
            //EditorUtility.SetDirty(balancerConfiguration.balancerConfigObjectiveItemGroupData[groupIndex]);
            EditorUtility.SetDirty(balancerConfiguration);

        }
        private void SetupConfigScriptField(ObjectField configScript, List<BalancerConfigObjectiveItemGroupData> groupList, int groupIndex)
        {
            if (groupList.Count <= groupIndex)
                return;

            var group = groupList[groupIndex];

            configScript.objectType = typeof(MonoScript);
            configScript.value = group.script;

            configScript.RegisterCallback<ChangeEvent<UnityEngine.Object>>(e =>
            {
                if (e.newValue == null)
                {
                    group.script = null;
                    group.scriptClassName = string.Empty;
                }
                else
                {
                    var newScript = (MonoScript)e.newValue;
                    var newClassName = newScript.GetClass()?.AssemblyQualifiedName;

                    if (!string.IsNullOrEmpty(newClassName) && newClassName != group.scriptClassName)
                    {
                        group.script = newScript;
                        group.scriptClassName = newClassName;
                    }
                }

                EditorUtility.SetDirty(balancerConfiguration);
                balancerSystemEditor.UpdateConfig();
            });
        }


        public void InitValues(int groupIndex)
        {
            SetGroupIndex(groupIndex);
        }

        public void SetGroupIndex(int i)
        {
            groupIndex = i;
        }
        public void Delete()
        {
            this.RemoveFromHierarchy();
            balancerConfiguration.balancerConfigObjectiveItemGroupData.RemoveAt(groupIndex);
            //balancerSystem.balancerConfigItem.RemoveAt(itemIndex);
            EditorUtility.SetDirty(balancerConfiguration);
            balancerSystemEditor.UpdateConfig();
        }

        public void AddItem()
        {
            var items = balancerConfiguration.balancerConfigObjectiveItemGroupData[groupIndex].balancerConfigObjectiveItemData;
            int itemIndex = items.Count;
            items.Add(new BalancerConfigObjectiveData());

            var balancerConfigItem = new BalancerConfigObjectiveItem(
                groupIndex, itemIndex, configScript, balancerConfiguration, balancerSystem, balancerSystemEditor);
            DataTypeChanged(null);
            m_GroupArea.hierarchy.Add(balancerConfigItem);
            //AssetDatabase.AddObjectToAsset(configItemData, balancerSystem);
            AssetDatabase.SaveAssets();
            //AssetDatabase.Refresh();
            //EditorUtility.SetDirty(configItemData);
            EditorUtility.SetDirty(balancerConfiguration);
            balancerSystemEditor.UpdateConfig();
        }

        public void DataTypeChanged(ChangeEvent<UnityEngine.Object> evt)
        {
            try
            {
                if (configScript.value != null)
                {
                    // Each item reads choices directly from this group's script.
                    // Do not overwrite a configuration-wide shared list.
                }
            }
            catch (Exception e)
            {
                Debug.Log("An exception occurred: {0}" + e.Message);
            }
        }
    }
}