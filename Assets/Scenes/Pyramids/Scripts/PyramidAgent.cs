using System;
using UnityEngine;
using Unity.MLAgents;
using Unity.MLAgents.Actuators;
using Unity.MLAgents.Sensors;
using GameBalancer.Framework;
using System.Collections.Generic;
using Google.Protobuf.WellKnownTypes;

public class PyramidAgent : Agent
{
    public GameObject area;
    PyramidArea m_MyArea;
    Rigidbody m_AgentRb;
    PyramidSwitch m_SwitchLogic;
    public GameObject areaSwitch;
    public bool useVectorObs;

    [Header("Symmetric Starting Conditions")]
    public bool UseFixedStartingConditions = false;
    public int FixedStartingSeed = 12345;
    [Balancer] public float m_AgentRunSpeed = 2f;
    [Balancer] public float m_AgentRotationSpeed = 200f;
    [Balancer] public int m_StonePyramidQuantity1 = 1;
    [Balancer] public int m_StonePyramidQuantity2 = 1;
    [Balancer] public int m_StonePyramidQuantity3 = 1;
    [Balancer] public int m_StonePyramidQuantity4 = 1;
    [Balancer] public int m_StonePyramidQuantity5 = 1;
    [Balancer] public int m_StonePyramidQuantity6 = 1;
    [Balancer] public int m_SuccessfulRuns;
    public List<float> ContainEndTimer = new List<float>();
    public List<float> ContainFindButtonTimer = new List<float>();
    public int environmentID;

    public struct EndTimer
    {
        public float minutes;
        public float seconds;
        public float milliseconds;

        public EndTimer(float totalSeconds)
        {
            this.minutes = Mathf.FloorToInt(totalSeconds / 60f);
            this.seconds = Mathf.FloorToInt(totalSeconds % 60f);
            this.milliseconds = Mathf.FloorToInt((totalSeconds - Mathf.Floor(totalSeconds)) * 1000f);
        }
    }

    float minutes = 0;
    float seconds = 0;
    float milliseconds = 0;

    public float elapsedTimePerRun = 0f;
    public float timeTakenToFindButton = 0f;
    public List<EndTimer> timer = new List<EndTimer>();
    [Balancer] public float m_LevelEndTime;
    public float endTimer(EndTimer time) => (time.minutes * 60) + time.seconds + (time.milliseconds / 1000f);
    [Balancer] public float m_AverageCompletionTime;
    [Balancer] public float m_AverageFindButtonTime;
    public bool buttonFound;
    public bool success;
    public GA_Balancer balancer;

    private void Start()
    {

    }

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

    private void Update()
    {
        elapsedTimePerRun += Time.deltaTime;

        if (!buttonFound)
            timeTakenToFindButton += Time.deltaTime;
    }

    // Update is called once per frame
    void FixedUpdate()
    {
        Timer();

        if (balancer.elapsedTimePerRun >= 60 && balancer.completed[environmentID] == false)
        {
            //Timer Run out

            m_AverageCompletionTime = CalculateEndOfRuns();
            m_AverageFindButtonTime = CalculateAverageFindButton();

            m_SuccessfulRuns = ContainEndTimer.Count;
            ContainEndTimer.Clear();
            ContainFindButtonTimer.Clear();
            buttonFound = false;

            balancer.completed[environmentID] = true;
            balancer.success[environmentID] = true;
            this.enabled = false;
            //balancer.environments[environmentID].SetActive(false);
        }
    }

    public float CalculateEndOfRuns()
    {
        float result = CalculateAverageTimer(ContainEndTimer);

        if (!float.IsNaN(result))
        {
            return result;
        }
        return -1;
    }
    public float CalculateAverageFindButton()
    {
        float result = CalculateAverageTimer(ContainFindButtonTimer);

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

    public override void Initialize()
    {
        m_AgentRb = GetComponent<Rigidbody>();
        m_MyArea = area.GetComponent<PyramidArea>();
        m_SwitchLogic = areaSwitch.GetComponent<PyramidSwitch>();
    }

    public override void CollectObservations(VectorSensor sensor)
    {
        if (useVectorObs)
        {
            sensor.AddObservation(m_SwitchLogic.GetState());
            sensor.AddObservation(transform.InverseTransformDirection(m_AgentRb.velocity));
        }
    }

    public void MoveAgent(ActionSegment<int> act)
    {
        var dirToGo = Vector3.zero;
        var rotateDir = Vector3.zero;

        var action = act[0];
        switch (action)
        {
            case 1:
                dirToGo = transform.forward * 1f;
                break;
            case 2:
                dirToGo = transform.forward * -1f;
                break;
            case 3:
                rotateDir = transform.up * 1f;
                break;
            case 4:
                rotateDir = transform.up * -1f;
                break;
        }
        transform.Rotate(rotateDir, Time.deltaTime * m_AgentRotationSpeed);
        m_AgentRb.AddForce(dirToGo * m_AgentRunSpeed, ForceMode.VelocityChange);
    }

    public override void OnActionReceived(ActionBuffers actionBuffers)

    {
        AddReward(-1f / MaxStep);
        MoveAgent(actionBuffers.DiscreteActions);
    }

    public override void Heuristic(in ActionBuffers actionsOut)
    {
        var discreteActionsOut = actionsOut.DiscreteActions;
        if (Input.GetKey(KeyCode.D))
        {
            discreteActionsOut[0] = 3;
        }
        else if (Input.GetKey(KeyCode.W))
        {
            discreteActionsOut[0] = 1;
        }
        else if (Input.GetKey(KeyCode.A))
        {
            discreteActionsOut[0] = 4;
        }
        else if (Input.GetKey(KeyCode.S))
        {
            discreteActionsOut[0] = 2;
        }
    }

    public override void OnEpisodeBegin()
    {
        if (UseFixedStartingConditions)
        {
            m_MyArea.BeginDeterministicReset(FixedStartingSeed);
        }

        var items = m_MyArea.GetSpawnOrder(9);

        m_MyArea.CleanPyramidArea();

        m_AgentRb.velocity = Vector3.zero;
        m_AgentRb.angularVelocity = Vector3.zero;
        m_MyArea.PlaceObject(gameObject, items[0]);
        transform.rotation = Quaternion.Euler(new Vector3(0f, m_MyArea.GetRandomYRotation()));

        m_SwitchLogic.ResetSwitch(items[1], items[2]);
        m_MyArea.CreateStonePyramid(m_StonePyramidQuantity1, items[3]);
        m_MyArea.CreateStonePyramid(m_StonePyramidQuantity2, items[4]);
        m_MyArea.CreateStonePyramid(m_StonePyramidQuantity3, items[5]);
        m_MyArea.CreateStonePyramid(m_StonePyramidQuantity4, items[6]);
        m_MyArea.CreateStonePyramid(m_StonePyramidQuantity5, items[7]);
        m_MyArea.CreateStonePyramid(m_StonePyramidQuantity6, items[8]);

        if (UseFixedStartingConditions)
        {
            m_MyArea.EndDeterministicReset();
        }
    }

    void OnCollisionEnter(Collision collision)
    {
        if (collision.gameObject.CompareTag("goal"))
        {
            SetReward(2f);
            success = true;
            balancer.success[environmentID] = true;
            EndRuns();
        }

        if (collision.gameObject.CompareTag("switchOn"))
        {
            buttonFound = true;
        }

        if (collision.gameObject.CompareTag("exterior"))
        {
            success = false;
            balancer.success[environmentID] = false;
            buttonFound = false;
            EndRuns();
        }
    }

    public void EndRuns()
    {
        if (success)
        {
            ContainEndTimer.Add(elapsedTimePerRun);
            ContainFindButtonTimer.Add(timeTakenToFindButton);
        }
        elapsedTimePerRun = 0;
        timeTakenToFindButton = 0;
        buttonFound = false;
        success = false;
        EndEpisode();
    }
}
