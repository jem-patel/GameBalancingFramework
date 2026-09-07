using UnityEngine;
using Unity.MLAgentsExamples;

public class Match3AgentResetter : MonoBehaviour, IResettable
{
    private Match3Agent agent;

    private void Awake()
    {
        agent = GetComponent<Match3Agent>();
    }

    public void ResetState()
    {
        if (agent == null) return;

        agent.m_MovesMade = 0;
        agent.m_TotalMoves = 0;
        agent.m_TotalPoints = 0;
        agent.m_TotalBasicCellPoints = 0;
        agent.m_TotalSpecialCell1Points = 0;
        agent.m_TotalSpecialCell2Points = 0;
        agent.m_TotalRefreshBoard = 0;
        agent.m_AverageBetweenMovesTime = 0f;
        agent.ContainEndTimer.Clear();
        agent.success = false;
        agent.completed = false;

        agent.enabled = true;
        //agent.gameObject.SetActive(true);
    }
}
