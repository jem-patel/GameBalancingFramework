using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using System;
using System.Linq;

namespace GameBalancer.Framework
{
    public enum FileType
    {
        JSON
    }
    public class BalancerConfigWindow : EditorWindow
    {
        public ListView m_ItemArea;
        public Button m_AddGroup;
        public DropdownField m_FileType;
        public Button m_Save;

        [MenuItem("Game Balancer/BalancerConfig")]
        public static void ShowExample()
        {
            Instance.InitLayout(Instance);
        }

        public static BalancerConfigWindow Instance
        {
            get { GetWindow<BalancerConfigWindow>().Close(); return GetWindow<BalancerConfigWindow>(); }
        }

        public void InitLayout(BalancerConfigWindow window)
        {
            window.titleContent = new GUIContent("BalancerConfig");
            window.ShowUtility();
        }

        public void CreateGUI()
        {
            VisualElement tree = Resources.Load<VisualTreeAsset>("BalancerConfigWindow").CloneTree();
            rootVisualElement.Add(tree);
            
            m_AddGroup = rootVisualElement.Q<Button>("AddGroup");
            m_ItemArea = rootVisualElement.Q<ListView>("ItemArea");
            m_FileType = rootVisualElement.Q<DropdownField>("FileType");
            m_Save = rootVisualElement.Q<Button>("Save");


            m_FileType.choices = Enum.GetValues(typeof(FileType)).Cast<FileType>().Select(v => v.ToString()).ToList();
            m_AddGroup.clicked += AddGroup;
        }

        public bool EnableSQLType()
        {
            return rootVisualElement.Q<Toggle>("ToggleEnableSQL").value;
        }

        public void AddGroup()
        {
            //BalancerConfigItemGroup balancerConfigItem = new BalancerConfigItemGroup(EnableSQLType());
            //m_ItemArea.hierarchy.Add(balancerConfigItem);

            //items.Add(itemCount.ToString());

            //Func<VisualElement> makeItem = () => new BalancerConfigItemGroup(EnableSQLType());

            //Action<VisualElement, int> bindItem = (e, i) =>
            //{
            //    BalancerConfigItemGroup a = e as BalancerConfigItemGroup;
            //    var id = a.Q<Label>("ID");
            //    id.text = items[i].ToString();
            //};

            //m_ItemArea.makeItem = makeItem;
            //m_ItemArea.bindItem = bindItem;
            //m_ItemArea.itemsSource = items;
            //m_ItemArea.selectionType = SelectionType.Multiple;
            //itemCount++;
        }
    }
}