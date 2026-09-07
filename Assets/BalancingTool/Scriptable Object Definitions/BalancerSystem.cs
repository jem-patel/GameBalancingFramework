using GameBalancer.Framework;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "New Balancer System", menuName = "Balancer System")]

[System.Serializable]
public class BalancerSystem : ScriptableObject
{
    [SerializeField] public List<BalancerConfiguration> balancerConfigurations = new List<BalancerConfiguration>();

    public List<BalancerConfiguration> BalancerConfigurations => balancerConfigurations;

    private void OnEnable()
    {
        if (balancerConfigurations == null)
            balancerConfigurations = new List<BalancerConfiguration>();
    }
}