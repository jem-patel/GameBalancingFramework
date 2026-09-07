using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace GameBalancer.Framework
{
    public class BalancerConfigItemGroup : VisualElement
    {
        public TextField m_GroupTitle;
        public ListView m_GroupArea;
        public Button m_AddItem; 
        public Button m_DeleteButton;
        public bool m_Visability;
        public VisualElement tree;
        public FloatField m_DefaultMinBound;
        public FloatField m_DefaultMaxBound;
        public BalancerSystemEditor balancerSystemEditor;

        public ObjectField script;
        public ObjectField configScript;
        public BalancerConfiguration balancerConfiguration;
        private BalancerSystem balancerSystem;
        [SerializeField] int groupIndex;

        public BalancerConfigItemGroup(int groupIndex, BalancerConfiguration balancerConfiguration, BalancerSystem balancerSystem, BalancerSystemEditor balancerSystemEditor)
        {
            InitValues(groupIndex);
            this.balancerConfiguration = balancerConfiguration;
            this.balancerSystem = balancerSystem;
            this.balancerSystemEditor = balancerSystemEditor;

            tree = Resources.Load<VisualTreeAsset>("BalancerConfigItemGroup").CloneTree();

            hierarchy.Add(tree);
            m_GroupTitle = tree.Q<TextField>("GroupTitle");
            m_GroupArea = tree.Q<ListView>("GroupArea");
            m_AddItem = tree.Q<Button>("AddItem");
            m_DeleteButton = tree.Q<Button>("DeleteButton");
            m_DefaultMinBound = tree.Q<FloatField>("DefaultMinBound");
            m_DefaultMaxBound = tree.Q<FloatField>("DefaultMaxBound");

            m_DeleteButton.clicked += () => Delete();

            m_AddItem.clicked += AddItem;
            configScript = this.Query<ObjectField>("configScript").First();
            SetupConfigScriptField(configScript, balancerConfiguration.balancerConfigItemGroupData, groupIndex);

            balancerConfiguration.balancerConfigItemGroupData[groupIndex].configScript = configScript;

            m_GroupTitle.value = balancerConfiguration.balancerConfigItemGroupData.Count > groupIndex ? balancerConfiguration.balancerConfigItemGroupData[groupIndex].Title : "";
            m_GroupTitle.RegisterCallback<ChangeEvent<string>>(
                e =>
                {
                    if (!(balancerConfiguration.balancerConfigItemGroupData[groupIndex].Title == e.newValue))
                    {
                        var tempBalancerConfigItemGroupData = balancerConfiguration.balancerConfigItemGroupData[groupIndex];
                        tempBalancerConfigItemGroupData.Title = e.newValue;
                        balancerConfiguration.balancerConfigItemGroupData[groupIndex] = tempBalancerConfigItemGroupData;
                        //EditorUtility.SetDirty(balancerConfiguration.balancerConfigItemGroupData[groupIndex]);
                        EditorUtility.SetDirty(balancerConfiguration);
                    }
                }
            );
             
            m_DefaultMinBound.value = balancerConfiguration.balancerConfigItemGroupData.Count > groupIndex ? balancerConfiguration.balancerConfigItemGroupData[groupIndex].DefaultMinBound : 0;
            m_DefaultMinBound.RegisterCallback<ChangeEvent<float>>(
                e =>
                {
                    if (!(balancerConfiguration.balancerConfigItemGroupData[groupIndex].DefaultMinBound == e.newValue))
                    {
                        var tempBalancerConfigItemGroupData = balancerConfiguration.balancerConfigItemGroupData[groupIndex];
                        tempBalancerConfigItemGroupData.DefaultMinBound = e.newValue;
                        balancerConfiguration.balancerConfigItemGroupData[groupIndex] = tempBalancerConfigItemGroupData;
                        //EditorUtility.SetDirty(balancerConfiguration.balancerConfigItemGroupData[groupIndex]);
                        EditorUtility.SetDirty(balancerConfiguration);
                    }
                }
            );
                       
            m_DefaultMaxBound.value = balancerConfiguration.balancerConfigItemGroupData.Count > groupIndex ? balancerConfiguration.balancerConfigItemGroupData[groupIndex].DefaultMaxBound : 0;
            m_DefaultMaxBound.RegisterCallback<ChangeEvent<float>>(
                e =>
                {
                    if (!(balancerConfiguration.balancerConfigItemGroupData[groupIndex].DefaultMaxBound == e.newValue))
                    {
                        var tempBalancerConfigItemGroupData = balancerConfiguration.balancerConfigItemGroupData[groupIndex];
                        tempBalancerConfigItemGroupData.DefaultMaxBound = e.newValue;
                        balancerConfiguration.balancerConfigItemGroupData[groupIndex] = tempBalancerConfigItemGroupData;
                        //EditorUtility.SetDirty(balancerConfiguration.balancerConfigItemGroupData[groupIndex]);
                        EditorUtility.SetDirty(balancerConfiguration);
                    }
                }
            );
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
            balancerConfiguration.balancerConfigItemGroupData.RemoveAt(groupIndex);
            //balancerSystem.balancerConfigItem.RemoveAt(itemIndex);
            balancerConfiguration.totalConfigItems--;
            EditorUtility.SetDirty(balancerConfiguration);
        }

        public void AddItem()
        {
            int itemIndex = balancerConfiguration.balancerConfigItemGroupData[groupIndex].balancerConfigItemData.Count;

            BalancerConfigItem balancerConfigItem = new BalancerConfigItem(groupIndex, itemIndex, script, balancerConfiguration, balancerSystem);
            DataTypeChanged(null);
            m_GroupArea.hierarchy.Add(balancerConfigItem);

            BalancerConfigItemData configItemData = new BalancerConfigItemData();
            balancerConfiguration.totalConfigItems++;

            //configItemData.name = "New Config";
            balancerConfiguration.balancerConfigItemGroupData[groupIndex].balancerConfigItemData.Add(configItemData);
            //AssetDatabase.AddObjectToAsset(configItemData, balancerSystem);
            //AssetDatabase.SaveAssets();
            //AssetDatabase.Refresh();
            //EditorUtility.SetDirty(configItemData);
            //EditorUtility.SetDirty(balancerConfiguration.balancerConfigItemGroupData[groupIndex]);
            EditorUtility.SetDirty(balancerConfiguration);
            balancerSystemEditor.UpdateConfig();

            //items.Add(itemCount.ToString());

            //Func<VisualElement> makeItem = () => new BalancerConfigItem(m_Visability);

            //Action<VisualElement, int> bindItem = (e, i) =>
            //{
            //    BalancerConfigItem a = e as BalancerConfigItem;
            //    var id = a.Q<Label>("ID");
            //    id.text = items[i].ToString();
            //};

            //m_GroupArea.makeItem = makeItem;
            //m_GroupArea.bindItem = bindItem;
            //m_GroupArea.itemsSource = items;
            //m_GroupArea.selectionType = SelectionType.Multiple;     
            //itemCount++;
        }

        private void SetupConfigScriptField(ObjectField configScript, List<BalancerConfigItemGroupData> groupList, int groupIndex)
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

                // Rebuild this groups item controls so every dropdown is sourced
                // from this group's script rather than a shared global list
                balancerSystemEditor.UpdateConfig();
            });
        }

        public void DataTypeChanged(ChangeEvent<UnityEngine.Object> evt)
        {
            try
            {
                if (configScript.value != null)
                {
                    var a = ((MonoScript)configScript.value).GetClass();
                    var b = a.Assembly;
                    FieldInfo[] objectFields = a.GetFields(BindingFlags.Instance | BindingFlags.Public);
                    List<string> fieldNames = new List<string>();
                    for (int i = 0; i < objectFields.Length; i++)
                    {
                        BalancerAttribute attribute = Attribute.GetCustomAttribute(objectFields[i], typeof(BalancerAttribute)) as BalancerAttribute;
                        if (attribute != null)
                            fieldNames.Add(objectFields[i].Name);
                    }
                }
            }
            catch (Exception e)
            {
                Debug.Log("An exception occurred: {0}" + e.Message);
            }
        }
    }
}
