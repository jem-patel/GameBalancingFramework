using GameBalancer.Framework;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Unity.MLAgents;
using UnityEngine;
using Random = UnityEngine.Random;

public class DungeonEscapeEnvController : MonoBehaviour
{
    [System.Serializable]
    public class PlayerInfo
    {
        public PushAgentEscape Agent;
        [HideInInspector]
        public Vector3 StartingPos;
        [HideInInspector]
        public Quaternion StartingRot;
        [HideInInspector]
        public Rigidbody Rb;
        [HideInInspector]
        public Collider Col;
    }

    [System.Serializable]
    public class DragonInfo
    {
        public SimpleNPC Agent;
        [HideInInspector]
        public Vector3 StartingPos;
        [HideInInspector]
        public Quaternion StartingRot;
        [HideInInspector]
        public Rigidbody Rb;
        [HideInInspector]
        public Collider Col;
        public Transform T;
        public bool IsDead;
    }

    /// <summary>
    /// Max Academy steps before this platform resets
    /// </summary>
    /// <returns></returns>
    [Header("Max Environment Steps")] public int MaxEnvironmentSteps = 25000;
    public int m_ResetTimer;

    /// <summary>
    /// The area bounds.
    /// </summary>
    [HideInInspector]
    public Bounds areaBounds;
    /// <summary>
    /// The ground. The bounds are used to spawn the elements.
    /// </summary>
    public GameObject ground;

    Material m_GroundMaterial; //cached on Awake()

    /// <summary>
    /// We will be changing the ground material based on success/failue
    /// </summary>
    Renderer m_GroundRenderer;

    public bool Asymmetetric = true;

    public List<PlayerInfo> AgentsList = new List<PlayerInfo>();
    public List<DragonInfo> DragonsList = new List<DragonInfo>();
    private Dictionary<PushAgentEscape, PlayerInfo> m_PlayerDict = new Dictionary<PushAgentEscape, PlayerInfo>();
    public bool UseRandomAgentRotation = false;
    public bool UseRandomAgentPosition = false;
    PushBlockSettings m_PushBlockSettings;

    public int m_NumberOfRemainingPlayers;
    public GameObject Key;
    public GameObject Tombstone;
    public SimpleMultiAgentGroup m_AgentGroup;

    public GA_Balancer balancer;
    public BalancerManager balancerManager;

    public List<EndTimer> timer = new List<EndTimer>();
    [Balancer] public float m_LevelEndTime;
    public float endTimer(EndTimer time) => (time.minutes * 60) + time.seconds + (time.milliseconds / 1000f);

    public int counter;

    public Material goalScoredMaterial;
    public Material failMaterial;

    public struct EndTimer {
        public float minutes;
        public float seconds;
        public float milliseconds;
        private int counter;

        public EndTimer(int counter, float minutes, float seconds, float milliseconds) : this()
        {
            this.counter = counter;
            this.minutes = minutes;
            this.seconds = seconds;
            this.milliseconds = milliseconds;
        }
    }

    float minutes = 0;
    float seconds = 0;
    float milliseconds = 0;


    [Balancer] public float m_ActiveDragons;
    [Balancer] public float m_ActiveAgents;
    [Balancer] public float m_RemainingDragons;
    [Balancer] public float m_RemainingAgents;
    public int environmentID;
    public bool success;

    void Timer()
    {
        if (milliseconds >= 1000)
        {
            if (seconds >= 60)
            {
                minutes++;
                seconds = 59;
            }
            else if (seconds <= 60)
            {
                seconds++;
            }

            milliseconds = 100;
        }

        milliseconds += Time.deltaTime * 100;
    }

    public void ResetTimer()
    {
        minutes = 0;
        seconds = 0;
        milliseconds = 0;
    }

    private void Awake()
    {
        UseRandomAgentRotation = Asymmetetric;
        UseRandomAgentPosition = Asymmetetric;
    }

    void Start()
    {
        counter++;
        // Get the ground's bounds
        areaBounds = ground.GetComponent<Collider>().bounds;
        // Get the ground renderer so we can change the material when a goal is scored
        m_GroundRenderer = ground.GetComponent<Renderer>();
        // Starting material
        m_GroundMaterial = m_GroundRenderer.material;
        m_PushBlockSettings = FindFirstObjectByType<PushBlockSettings>();

        //if (balancer.LastValues.Count > 0)
        //{
        //    foreach (var item in balancer.LastValues)
        //    {
        //        balancerManager.UpdateAllScriptsInScene(item.First, item.Second, item.Third);
        //    }
        //}

        //Reset Players Remaining
        m_NumberOfRemainingPlayers = (int)m_ActiveAgents;

        //Hide The Key
        Key.SetActive(false);

        // Initialize TeamManager
        m_AgentGroup = new SimpleMultiAgentGroup();
        for (int i = 0; i < AgentsList.Count; i++)
        {
            AgentsList[i].StartingPos = AgentsList[i].Agent.transform.position;
            AgentsList[i].StartingRot = AgentsList[i].Agent.transform.rotation;

            //var pos = UseRandomAgentPosition ? GetRandomSpawnPos() : AgentsList[i].StartingPos;
            //var rot = UseRandomAgentRotation ? GetRandomRot() : AgentsList[i].StartingRot;

            //AgentsList[i].Agent.transform.SetPositionAndRotation(pos, rot);

            AgentsList[i].Rb = AgentsList[i].Agent.GetComponent<Rigidbody>();
            AgentsList[i].Col = AgentsList[i].Agent.GetComponent<Collider>();
            // Add to team manage
            if (i < m_ActiveAgents)
            {
                m_AgentGroup.RegisterAgent(AgentsList[i].Agent);
                AgentsList[i].Agent.gameObject.SetActive(true);

            }
            else
            {
                AgentsList[i].Agent.gameObject.SetActive(false);
            }
        }
        for (int i = 0; i < DragonsList.Count; i++)
        {
            DragonsList[i].StartingPos = DragonsList[i].Agent.transform.position;
            DragonsList[i].StartingRot = DragonsList[i].Agent.transform.rotation;
            DragonsList[i].T = DragonsList[i].Agent.transform;
            DragonsList[i].Col = DragonsList[i].Agent.GetComponent<Collider>();

            if(i < m_ActiveDragons)
                DragonsList[i].Agent.gameObject.SetActive(true);
            else
                DragonsList[i].Agent.gameObject.SetActive(false);
        }


        //EndRuns();
    }

    private void Update()
    {
        //elapsedTime += Time.deltaTime;
    }

    // Update is called once per frame
    void FixedUpdate()
    {
        m_ResetTimer += 1;
        Timer();


        //if (balancer.finishedCalculations[environmentID] == true && balancer.gatherResults == true)
        //{
        //    balancer.finishedCalculations[environmentID] = false;
        //    StartReset();
        //}

        if (m_ResetTimer >= MaxEnvironmentSteps && MaxEnvironmentSteps > 0)
        {
            m_AgentGroup.GroupEpisodeInterrupted();
            EndRuns();
        }                
        
        if (balancer.elapsedTimePerRun >= 15)
        {
            EndRuns();
        }

    }

    public void TouchedHazard(PushAgentEscape agent)
    {
        m_NumberOfRemainingPlayers--;
        if (m_NumberOfRemainingPlayers == 0 || agent.IHaveAKey)
        {
            //m_AgentGroup.EndGroupEpisode();
            EndRuns();
        }
        else
        {
            agent.gameObject.SetActive(false);
        }
    }

    void EndRuns()
    {
        m_LevelEndTime = balancer.elapsedTimePerRun;

        m_RemainingAgents = 0;
        m_RemainingDragons = 0;

        if (success)
        {
            foreach (var item in AgentsList)
            {
                if (item.Agent.gameObject.activeInHierarchy == true)
                {
                    m_RemainingAgents++;
                }
            }
            foreach (var item in DragonsList)
            {
                if (item.Agent.gameObject.activeInHierarchy == true)
                {
                    m_RemainingDragons++;
                }
            }
        }

        //m_AgentGroup.EndGroupEpisode();
        balancer.completed[environmentID] = true;
        balancer.success[environmentID] = true;
        counter++;
        //balancer.environments[environmentID].SetActive(false);
    }

    public void UnlockDoor()
    {
        m_AgentGroup.AddGroupReward(1f);
        success = true;
        //StartCoroutine(GoalScoredSwapGroundMaterial(goalScoredMaterial, 0.5f));       

        //m_AgentGroup.EndGroupEpisode();
        EndRuns();
    }

    public void HitExteriorWall(PushAgentEscape agent)
    {
        agent.gameObject.SetActive(false);
        m_NumberOfRemainingPlayers--;
        if (m_NumberOfRemainingPlayers == 0)
        {
            //m_AgentGroup.EndGroupEpisode();
            EndRuns();
        }
    }

    public void KilledByBaddie(PushAgentEscape agent, Collision baddieCol)
    {
        baddieCol.gameObject.SetActive(false);
        m_NumberOfRemainingPlayers--;
        agent.gameObject.SetActive(false);

        if (m_NumberOfRemainingPlayers == 0)
        {
            //m_AgentGroup.EndGroupEpisode();
            EndRuns();
        }

        //Spawn Tombstone
        Tombstone.transform.SetPositionAndRotation(agent.transform.position, agent.transform.rotation);
        Tombstone.SetActive(true);

        //Spawn the Key Pickup
        Key.transform.SetPositionAndRotation(baddieCol.collider.transform.position, baddieCol.collider.transform.rotation);
        Key.SetActive(true);
    }

    /// <summary>
    /// Use the ground's bounds to pick a random spawn position.
    /// </summary>
    public Vector3 GetRandomSpawnPos()
    {
        var foundNewSpawnLocation = false;
        var randomSpawnPos = Vector3.zero;
        while (foundNewSpawnLocation == false)
        {
            var randomPosX = Random.Range(-areaBounds.extents.x * m_PushBlockSettings.spawnAreaMarginMultiplier,
                areaBounds.extents.x * m_PushBlockSettings.spawnAreaMarginMultiplier);

            var randomPosZ = Random.Range(-areaBounds.extents.z * m_PushBlockSettings.spawnAreaMarginMultiplier,
                areaBounds.extents.z * m_PushBlockSettings.spawnAreaMarginMultiplier);
            randomSpawnPos = ground.transform.position + new Vector3(randomPosX, 1f, randomPosZ);
            if (Physics.CheckBox(randomSpawnPos, new Vector3(2.5f, 0.01f, 2.5f)) == false)
            {
                foundNewSpawnLocation = true;
            }
        }
        return randomSpawnPos;
    }

    /// <summary>
    /// Swap ground material, wait time seconds, then swap back to the regular material.
    /// </summary>
    IEnumerator GoalScoredSwapGroundMaterial(Material mat, float time)
    {
        m_GroundRenderer.material = mat;
        yield return new WaitForSeconds(time); // Wait for 2 sec
        m_GroundRenderer.material = m_GroundMaterial;
    }

    public void BaddieTouchedBlock()
    {
        //m_AgentGroup.EndGroupEpisode();

        // Swap ground material for a bit to indicate we scored.
        //StartCoroutine(GoalScoredSwapGroundMaterial(failMaterial, 0.5f));
        EndRuns();
    }

    public Quaternion GetRandomRot()
    {
        return Quaternion.Euler(0, Random.Range(0.0f, 360.0f), 0);
    }


    private void StartReset()
    {
        ResetTimer();
        //Reset Players Remaining
        m_NumberOfRemainingPlayers = (int)m_ActiveAgents;
        m_RemainingAgents = 0;
        m_RemainingDragons = 0;
        m_ResetTimer = 0;
        success = false;

        m_AgentGroup.Dispose();

        //balancer.triggerNewGeneration = false;
        m_NumberOfRemainingPlayers = (int)m_ActiveAgents;

        ResetAgentsAndBoard();

        //Reset Key
        Key.SetActive(false);

        //Reset Tombstone
        Tombstone.SetActive(false);

        //End Episode
        for (int i = 0; i < DragonsList.Count; i++)
        {
            if (!DragonsList[i].Agent)
            {
                return;
            }

            DragonsList[i].Agent.transform.SetPositionAndRotation(DragonsList[i].StartingPos, DragonsList[i].StartingRot);

            if (i < m_ActiveDragons)
            {
                DragonsList[i].Agent.gameObject.SetActive(true);
            }
            else
            {
                DragonsList[i].Agent.gameObject.SetActive(false);
            }
        }
    }
    void ResetAgentsAndBoard()
    {
        if (UseRandomAgentRotation || UseRandomAgentPosition)
        {
            //Random platform rot
            var rotation = Random.Range(0, 4);
            var rotationAngle = rotation * 90f;
            transform.Rotate(new Vector3(0f, rotationAngle, 0f));
        }

        //Reset Agents
        for (int i = 0; i < AgentsList.Count; i++)
        {
            var pos = UseRandomAgentPosition ? GetRandomSpawnPos() : AgentsList[i].StartingPos;
            var rot = UseRandomAgentRotation ? GetRandomRot() : AgentsList[i].StartingRot;

            AgentsList[i].Agent.transform.SetPositionAndRotation(pos, rot);
            AgentsList[i].Rb.velocity = Vector3.zero;
            AgentsList[i].Rb.angularVelocity = Vector3.zero;
            AgentsList[i].Agent.MyKey.SetActive(false);
            AgentsList[i].Agent.IHaveAKey = false;
            AgentsList[i].Agent.gameObject.SetActive(true);

            if (i < m_ActiveAgents)
            {
                m_AgentGroup.RegisterAgent(AgentsList[i].Agent);

            }
            else
            {
                AgentsList[i].Agent.gameObject.SetActive(false);
            }
        }
    }
}
