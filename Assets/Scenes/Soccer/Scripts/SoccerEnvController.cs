using GameBalancer.Framework;
using NUnit;
using System.Collections.Generic;
using System.Linq;
using Unity.MLAgents;
using UnityEngine;

public class SoccerEnvController : MonoBehaviour
{
    [System.Serializable]
    public class PlayerInfo
    {
        public AgentSoccer Agent;
        [HideInInspector]
        public Vector3 StartingPos;
        [HideInInspector]
        public Quaternion StartingRot;
        [HideInInspector]
        public Rigidbody Rb;
    }


    /// <summary>
    /// Max Academy steps before this platform resets
    /// </summary>
    /// <returns></returns>
    [Tooltip("Max Environment Steps")] public int MaxEnvironmentSteps = 25000;

    /// <summary>
    /// The area bounds.
    /// </summary>

    /// <summary>
    /// We will be changing the ground material based on success/failue
    /// </summary>

    public GameObject ball;
    [HideInInspector]
    public Rigidbody ballRb;
    Vector3 m_BallStartingPos;

    //List of Agents On Platform
    public List<PlayerInfo> AgentsList = new List<PlayerInfo>();

    private SoccerSettings m_SoccerSettings;


    private SimpleMultiAgentGroup m_BlueAgentGroup;
    private SimpleMultiAgentGroup m_PurpleAgentGroup;

    public int m_ResetTimer;

    [Balancer] public int m_PurpleTeamGoals;
    [Balancer] public int m_BlueTeamGoals;
    [Balancer] public int m_TotalGoals;
    [Balancer] public float elapsedTime;
    [Balancer] public float m_TimeBetweenPurpleGoals;
    [Balancer] public float m_TimeBetweenBlueGoals;
    [Balancer] public float m_TimeBetweenAllGoals;
    public List<float> PurpleGoals = new List<float>();
    public List<float> BlueGoals = new List<float>();
    public List<float> AllGoals = new List<float>();
    public GA_Balancer balancer;
    public int environmentID;
    public bool success;

    public bool UseFixedStartingConditions = true;
    public bool CenterBallOnReset = true;
    public int FixedStartingSeed = 12345;

    private System.Random m_FixedRandom;
    void Start()
    {
        m_SoccerSettings = FindFirstObjectByType<SoccerSettings>();

        // Initialize deterministic RNG
        m_FixedRandom = new System.Random(FixedStartingSeed);

        // Initialize TeamManager
        m_BlueAgentGroup = new SimpleMultiAgentGroup();
        m_PurpleAgentGroup = new SimpleMultiAgentGroup();

        ballRb = ball.GetComponent<Rigidbody>();
        m_BallStartingPos = new Vector3(
            ball.transform.position.x,
            ball.transform.position.y,
            ball.transform.position.z
        );

        foreach (var item in AgentsList)
        {
            item.StartingPos = item.Agent.transform.position;
            item.StartingRot = item.Agent.transform.rotation;
            item.Rb = item.Agent.GetComponent<Rigidbody>();

            if (item.Agent.team == Team.Blue)
            {
                m_BlueAgentGroup.RegisterAgent(item.Agent);
            }
            else
            {
                m_PurpleAgentGroup.RegisterAgent(item.Agent);
            }
        }

        ResetScene();
    }
    private void Update()
    {
        m_TimeBetweenPurpleGoals += Time.deltaTime;
        m_TimeBetweenBlueGoals += Time.deltaTime;
        m_TimeBetweenAllGoals += Time.deltaTime;
    }

    void FixedUpdate()
    {
        m_ResetTimer += 1;
        if (m_ResetTimer >= MaxEnvironmentSteps && MaxEnvironmentSteps > 0)
        {
            m_BlueAgentGroup.GroupEpisodeInterrupted();
            m_PurpleAgentGroup.GroupEpisodeInterrupted();
            ResetScene();
        }

        //if (balancer.finishedCalculations[environmentID] == true)
        //{
        //    balancer.finishedCalculations[environmentID] = false;
        //    elapsedTime = 0;
        //    m_TotalGoals = 0;
        //    m_PurpleTeamGoals = 0;
        //    m_BlueTeamGoals = 0;
        //    m_TimeBetweenPurpleGoals = 0;
        //    m_TimeBetweenBlueGoals = 0;
        //    m_TimeBetweenAllGoals = 0;
        //    PurpleGoals.Clear();
        //    BlueGoals.Clear();
        //    AllGoals.Clear();
        //    ResetScene();
        //}

        if (balancer.elapsedTimePerRun >= 60 && balancer.completed[environmentID] == false)
        {
            //m_PurpleAgentGroup.EndGroupEpisode();
            //m_BlueAgentGroup.EndGroupEpisode();

            m_TimeBetweenPurpleGoals = CalculateAverageTime(PurpleGoals);
            m_TimeBetweenBlueGoals = CalculateAverageTime(BlueGoals);
            m_TimeBetweenAllGoals = CalculateAverageTime(AllGoals);

            balancer.completed[environmentID] = true;
            balancer.success[environmentID] = true;


            foreach (var agent in AgentsList)
            {
                agent.Agent.enabled = false;
            }
            //balancer.environments[environmentID].SetActive(false);
        }
    }

    public float CalculateAverageTime(List<float> Times)
    {
        float result = CalculateAverageTimer(Times);

        if (!float.IsNaN(result))
        {
            return result;
        }
        return -1;
    }

    public static float CalculateAverageTimer(List<float> endTimerList)
    {
        int totalItems = endTimerList.Count;
        float totalSeconds = 0;

        foreach (var endTimer in endTimerList)
        {
            totalSeconds += endTimer;
        }

        float averageTotalSeconds = totalSeconds / totalItems;

        return averageTotalSeconds;
    }

    public void ResetBall()
    {
        Vector3 offset = Vector3.zero;

        // Perfectly symmetric setup:
        // ball always starts in center
        if (!CenterBallOnReset)
        {
            if (UseFixedStartingConditions)
            {
                // deterministic random placement
                float randomPosX =
                    Mathf.Lerp(-2.5f, 2.5f, (float)m_FixedRandom.NextDouble());

                float randomPosZ =
                    Mathf.Lerp(-2.5f, 2.5f, (float)m_FixedRandom.NextDouble());

                offset = new Vector3(randomPosX, 0f, randomPosZ);
            }
            else
            {
                // normal random training mode
                offset = new Vector3(
                    Random.Range(-2.5f, 2.5f),
                    0f,
                    Random.Range(-2.5f, 2.5f)
                );
            }
        }

        ball.transform.position = m_BallStartingPos + offset;

        ballRb.velocity = Vector3.zero;
        ballRb.angularVelocity = Vector3.zero;
    }

    public void GoalTouched(Team scoredTeam)
    {
        if (scoredTeam == Team.Blue)
        {
            if (m_TimeBetweenBlueGoals != 0)
            {
                m_BlueAgentGroup.AddGroupReward(1 - (float)m_ResetTimer / MaxEnvironmentSteps);
                m_PurpleAgentGroup.AddGroupReward(-1);
                BlueGoals.Add(m_TimeBetweenBlueGoals);
                m_TimeBetweenBlueGoals = 0;
                AllGoals.Add(m_TimeBetweenAllGoals);
                m_TimeBetweenAllGoals = 0;
                m_BlueTeamGoals++;
                m_TotalGoals++;
            }
        }
        else
        {
            if (m_TimeBetweenPurpleGoals != 0)
            {
                m_PurpleAgentGroup.AddGroupReward(1 - (float)m_ResetTimer / MaxEnvironmentSteps);
                m_BlueAgentGroup.AddGroupReward(-1);
                PurpleGoals.Add(m_TimeBetweenPurpleGoals);
                m_TimeBetweenPurpleGoals = 0;
                AllGoals.Add(m_TimeBetweenAllGoals);
                m_TimeBetweenAllGoals = 0;
                m_PurpleTeamGoals++;
                m_TotalGoals++;
            }
        }

        ResetScene();
    }

    public void ResetScene()
    {
        m_ResetTimer = 0;

        //Reset Agents      
        foreach (var item in AgentsList)
        {

            item.Agent.transform.SetPositionAndRotation(item.StartingPos, item.StartingRot);


            item.Rb.velocity = Vector3.zero;
            item.Rb.angularVelocity = Vector3.zero;
        }

        //Reset Ball
        ResetBall();
    }
}
