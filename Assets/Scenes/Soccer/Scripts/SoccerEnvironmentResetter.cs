using UnityEngine;
using GameBalancer.Framework;

public class SoccerEnvironmentResetter : MonoBehaviour, IResettable
{
    private SoccerEnvController env;

    private void Awake()
    {
        env = GetComponent<SoccerEnvController>();
    }

    public void ResetState()
    {
        if (env == null)
        {
            Debug.LogWarning("[SoccerResetter] Missing env reference.");
            return;
        }

        // Reset timer and scores
        env.m_ResetTimer = 0;
        env.m_PurpleTeamGoals = 0;
        env.m_BlueTeamGoals = 0;
        env.m_TotalGoals = 0;
        env.m_TimeBetweenPurpleGoals = 0;
        env.m_TimeBetweenBlueGoals = 0;
        env.m_TimeBetweenAllGoals = 0;
        env.PurpleGoals.Clear();
        env.BlueGoals.Clear();
        env.AllGoals.Clear();

        // Reset agent positions and physics
        foreach (var agent in env.AgentsList)
        {
            agent.Agent.transform.SetPositionAndRotation(agent.StartingPos, agent.StartingRot);
            agent.Rb.velocity = Vector3.zero;
            agent.Rb.angularVelocity = Vector3.zero;
        }

        // Reset the ball
        env.ResetBall();

        foreach (var agent in env.AgentsList)
        {
            agent.Agent.enabled = true; // Soft reset for ML-Agents logic
        }
    }
}
