using UnityEngine;
using GameBalancer.Framework;

public class PyramidAgentResetter : MonoBehaviour, IResettable
{
    private PyramidAgent agent;

    private void Awake()
    {
        agent = GetComponent<PyramidAgent>();
    }

    public void ResetState()
    {
        if (agent == null)
        {
            Debug.LogWarning("[Resetter] Missing PyramidAgent reference.");
            return;
        }

        // Clear all timers and flags
        agent.ContainEndTimer.Clear();
        agent.ContainFindButtonTimer.Clear();
        agent.elapsedTimePerRun = 0f;
        agent.timeTakenToFindButton = 0f;
        agent.buttonFound = false;
        agent.success = false;

        // clean new episode
        agent.enabled = true;
    }
}
