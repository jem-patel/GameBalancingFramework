using UnityEngine;
using GameBalancer.Framework;
using Unity.MLAgents;

[RequireComponent(typeof(DungeonEscapeEnvController))]
public class DungeonEscapeResetter : MonoBehaviour, IResettable
{
    private DungeonEscapeEnvController controller;

    private void Awake()
    {
        controller = GetComponent<DungeonEscapeEnvController>();
    }

    public void ResetState()
    {
        if (controller == null)
        {
            Debug.LogWarning("[DungeonResetter] Missing controller.");
            return;
        }

        // Reset timer and episode
        controller.ResetTimer();

        // Reset all control and state variables
        controller.m_LevelEndTime = 0;
        controller.m_ResetTimer = 0;
        controller.counter++;
        controller.success = false;

        controller.m_RemainingAgents = 0;
        controller.m_RemainingDragons = 0;
        controller.m_NumberOfRemainingPlayers = (int)controller.m_ActiveAgents;

        // Dispose/reset group and re-register agents
        controller.m_AgentGroup?.Dispose();
        controller.m_AgentGroup = new SimpleMultiAgentGroup();

        // Hide items
        controller.Key.SetActive(false);
        controller.Tombstone.SetActive(false);

        // Reset dragons
        for (int i = 0; i < controller.DragonsList.Count; i++)
        {
            var dragon = controller.DragonsList[i];
            if (!dragon.Agent) continue;

            dragon.Agent.transform.SetPositionAndRotation(dragon.StartingPos, dragon.StartingRot);
            dragon.Agent.gameObject.SetActive(i < controller.m_ActiveDragons);
        }

        // Reset players
        for (int i = 0; i < controller.AgentsList.Count; i++)
        {
            var agent = controller.AgentsList[i];
            var pos = controller.UseRandomAgentPosition ? controller.GetRandomSpawnPos() : agent.StartingPos;
            var rot = controller.UseRandomAgentRotation ? controller.GetRandomRot() : agent.StartingRot;

            agent.Agent.transform.SetPositionAndRotation(pos, rot);
            agent.Agent.MyKey?.SetActive(false);
            agent.Agent.IHaveAKey = false;

            bool isActive = i < controller.m_ActiveAgents;
            agent.Agent.gameObject.SetActive(isActive);
            if (isActive)
                controller.m_AgentGroup.RegisterAgent(agent.Agent);
        }
    }
}
