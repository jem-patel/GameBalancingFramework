using UnityEditor;
using UnityEngine.UIElements;
using GameBalancer.Framework;

public class BalancerConfigEditor : VisualElement
{
    public VisualElement configGroup;
    BalancerConfiguration balancerConfiguration;
    BalancerSystemEditor balancerSystemEditor;
    BalancerSystem balancerSystem;
    DropdownField watchVariable;
    public BalancerConfigItem balancerConfigItem;
    public BalancerConfigObjectiveItem balancerConfigObjectiveItem;
    public TextField nameField;

    public BalancerConfigEditor(BalancerSystemEditor balancerSystemEditor, BalancerConfiguration balancerConfiguration, BalancerSystem balancerSystem)
    {
        this.balancerSystemEditor = balancerSystemEditor;
        this.balancerConfiguration = balancerConfiguration;
        this.balancerSystem = balancerSystem;

        VisualTreeAsset visualTree = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/BalancingTool/Resources/BalancerConfigEditor.uxml");
        visualTree.CloneTree(this);

        StyleSheet stylesheet = AssetDatabase.LoadAssetAtPath<StyleSheet>("Assets/BalancingTool/Resources/BalancerConfigEditor.uss");
        this.styleSheets.Add(stylesheet);

        this.AddToClassList("balancerConfigEditor");

        #region Fields
        configGroup = this.Query<VisualElement>("rootElement").First();

        nameField = this.Query<TextField>("configName").First();
        nameField.value = balancerConfiguration.name;
        nameField.RegisterCallback<ChangeEvent<string>>(
            e =>
            {
                balancerConfiguration.name = e.newValue;
                EditorUtility.SetDirty(balancerConfiguration);
            }
        );
        
        #endregion

        #region Buttons

        Button btnAdd = this.Query<Button>("btnAdd").First();
        btnAdd.clickable.clicked += AddConfig;

        Button btnRemove= this.Query<Button>("btnRemove").First();
        btnRemove.clickable.clicked += RemoveConfig;
        #endregion
    }

    #region Button Functions
    private void AddConfig()
    {
        balancerSystemEditor.AddConfig(balancerConfiguration);
    } 
    
    private void RemoveConfig()
    {
        if (EditorUtility.DisplayDialog("Delete Config", "Are you sure you want to delete this balancerConfiguration?", "Delete", "Cancel"))
            balancerSystemEditor.RemoveConfig(balancerConfiguration, balancerConfigItem);
    }
    #endregion

}
