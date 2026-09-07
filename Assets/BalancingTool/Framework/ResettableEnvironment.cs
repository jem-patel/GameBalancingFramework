using GameBalancer.Framework;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class ResettableEnvironment : MonoBehaviour
{
    private List<IResettable> resettableComponents;
    private Vector3 initialPosition;
    private Quaternion initialRotation;

    public bool IsRunning { get; private set; }

    private void Awake()
    {
        // Cache all IResettable components in children (including inactive)
        resettableComponents = GetComponentsInChildren<IResettable>(true)
            .Where(c => !c.Equals(this))
            .ToList();
        initialPosition = transform.position;
        initialRotation = transform.rotation;
    }

    // Prepares the environment with a DNA and sets game parameters.
    public void Initialize(DNA<float> dna, BalancerManager balancerManager, bool applyDNA)
    {
        if (dna == null || balancerManager == null)
        {
            Debug.LogError("DNA or BalancerManager is null during initialization.");
            return;
        }

        if (applyDNA)
        {
            List<float> geneValues = dna.Genes.Select(Convert.ToSingle).ToList();
            balancerManager.SetCrossoverValues(geneValues);
        }

        ResetEnvironment();
    }

    // Fully resets position, rotation, and all IResettable components
    public void ResetEnvironment()
    {
        transform.position = initialPosition;
        transform.rotation = initialRotation;

        foreach (var component in resettableComponents)
        {
            try
            {
                component.ResetState();
            }
            catch (Exception ex)
            {
                Debug.LogError($"ResetState() failed in {component}: {ex.Message}");
            }
        }

        IsRunning = false;
    }

    // Signals simulation start (optional: hook to agents).
    public void StartSimulation()
    {
        IsRunning = true;
    }

    // Signals simulation stop.
    public void StopSimulation() => IsRunning = false;
}
