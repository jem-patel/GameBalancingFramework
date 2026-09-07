using UnityEngine;
using GameBalancer.Framework;
using System.Collections.Generic;
using Unity.MLAgents;

[RequireComponent(typeof(DodgeBallGameController))]
public class DodgeBallResetter : MonoBehaviour, IResettable
{
    private DodgeBallGameController controller;

    private void Awake()
    {
        controller = GetComponent<DodgeBallGameController>();
    }

    public void ResetState()
    {
        if (controller == null)
        {
            Debug.LogWarning("[Resetter] Missing DodgeBallGameController.");
            return;
        }

        controller.StopAllCoroutines();

        // Clear UI and optionally start countdown
        if (controller.ShouldPlayEffects)
        {
            controller.ResetPlayerUI();
            if (controller.CurrentSceneType == DodgeBallGameController.SceneType.Game)
            {
                controller.StartCoroutine(controller.GameCountdown());
            }
        }

        // Reset internal state
        controller.m_NumberOfBluePlayersRemaining = 4;
        controller.m_NumberOfPurplePlayersRemaining = 4;
        controller.m_BlueBallsThrown = 0;
        controller.m_PurpleBallsThrown = 0;
        controller.m_TotalBallsThrown = 0;
        controller.m_GameEnded = false;
        controller.finished = false;
        controller.m_NumFlagDrops = 0;
        controller.m_ResetTimer = 0;
        controller.GameMode = controller.getCurrentGameMode();

        try
        {
            controller.GetType().GetMethod("GetAllParameters", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.Invoke(controller, null);
        }
        catch (System.Exception ex)
        {
            Debug.LogError($"[Resetter] Failed to invoke GetAllParameters: {ex}");
        }

        // Reset balls
        int ballSpawnNum = 0;
        int ballSpawnedInPosition = 0;

        for (int i = 0; i < controller.AllBallsList.Count; i++)
        {
            var ball = controller.AllBallsList[i];
            ball.BallIsInPlay(false);
            ball.rb.velocity = Vector3.zero;
            ball.gameObject.SetActive(true);

            if (ballSpawnNum < controller.BallSpawnPositions.Count)
            {
                var spawnPosition = controller.BallSpawnPositions[ballSpawnNum].position +
                                    Random.insideUnitSphere * controller.m_BallSpawnRadius;
                ball.transform.position = spawnPosition;
                ball.SetResetPosition(spawnPosition);
            }

            ballSpawnedInPosition++;

            if (ballSpawnedInPosition >= controller.m_NumberOfBallsToSpawn)
            {
                ball.gameObject.SetActive(false); // optional: hide overflow balls
            }

            if (ballSpawnedInPosition >= controller.m_MaxNumberOfBallsToSpawn)
            {
                ballSpawnNum++;
                ballSpawnedInPosition = 0;
            }
        }
        
        controller.m_Team0AgentGroup.Dispose();
        controller.m_Team0AgentGroup = new SimpleMultiAgentGroup();

        // Reset team 0 players
        foreach (var item in controller.Team0Players)
        {
            item.Agent.HitPointsRemaining = controller.m_PlayerMaxHitPoints;
            item.Agent.gameObject.SetActive(true);
            item.Agent.enabled = true;
            item.Agent.transform.position = item.Agent.m_StartingPos;
            item.Agent.transform.rotation = item.Agent.m_StartingRot;
            item.Agent.ResetAgent();

            controller.m_Team0AgentGroup.RegisterAgent(item.Agent);
        }

        controller.m_Team1AgentGroup.Dispose();
        controller.m_Team1AgentGroup = new SimpleMultiAgentGroup();

        // Reset team 1 players
        foreach (var item in controller.Team1Players)
        {
            item.Agent.HitPointsRemaining = controller.m_PlayerMaxHitPoints;
            item.Agent.gameObject.SetActive(true);
            item.Agent.enabled = true;
            item.Agent.transform.position = item.Agent.m_StartingPos;
            item.Agent.transform.rotation = item.Agent.m_StartingRot;
            item.Agent.ResetAgent();

            controller.m_Team1AgentGroup.RegisterAgent(item.Agent);
        }

        // Reset flags
        if (controller.GameMode == DodgeBallGameController.GameModeType.CaptureTheFlag)
        {
            controller.resetTeam1Flag();
            controller.resetTeam0Flag();
        }
        else
        {
            if (controller.Team0Flag != null)
                controller.Team0Flag.gameObject.SetActive(false);
            if (controller.Team1Flag != null)
                controller.Team1Flag.gameObject.SetActive(false);
        }

        // Reset loser visuals/UI
        controller.SetActiveLosers(controller.blueLosersList, 0);
        controller.SetActiveLosers(controller.purpleLosersList, 0);
    }
}
