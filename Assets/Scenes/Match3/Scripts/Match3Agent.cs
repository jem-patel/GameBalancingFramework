using System;
using UnityEngine;
using Unity.MLAgents;
using System.Collections.Generic;
using GameBalancer.Framework;
using System.Linq;

namespace Unity.MLAgentsExamples
{

    /// <summary>
    /// State of the "game" when showing all steps of the simulation. This is only used outside of training.
    /// The state diagram is
    ///
    ///      | <--------------------------------------- ^
    ///      |                                          |
    ///      v                                          |
    ///  +--------+      +-------+      +-----+      +------+
    ///  |Find    | ---> |Clear  | ---> |Drop | ---> |Fill  |
    ///  |Matches |      |Matched|      |     |      |Empty |
    ///  +--------+      +-------+      +-----+      +------+
    ///
    ///    |     ^
    ///    |     |
    ///    v     |
    ///
    ///  +--------+
    ///  |Wait for|
    ///  |Move    |
    ///  +--------+
    ///
    /// The stats advances each "MoveTime" seconds.
    /// </summary>
    enum State
    {
        /// <summary>
        /// Guard value, should never happen.
        /// </summary>
        Invalid = -1,

        /// <summary>
        /// Look for matches. If there are matches, the next state is ClearMatched, otherwise WaitForMove.
        /// </summary>
        FindMatches = 0,

        /// <summary>
        /// Remove matched cells and replace them with a placeholder value.
        /// </summary>
        ClearMatched = 1,

        /// <summary>
        /// Move cells "down" to fill empty space.
        /// </summary>
        Drop = 2,

        /// <summary>
        /// Replace empty cells with new random values.
        /// </summary>
        FillEmpty = 3,

        /// <summary>
        /// Request a move from the Agent.
        /// </summary>
        WaitForMove = 4,
    }

    public class Match3Agent : Agent
    {
        [HideInInspector]
        public Match3Board Board;

        public float MoveTime = 1.0f;
        public float MoveTimeMax = 0.45f;
        public float MoveTimeMin = 1.0f;
        public int MaxMoves = 500;

        State m_CurrentState = State.WaitForMove;
        float m_TimeUntilMove;
        [Balancer] public int m_MovesMade;
        private ModelOverrider m_ModelOverrider;

        private const float k_RewardMultiplier = 0.01f;
        void Awake()
        {
            Board = GetComponent<Match3Board>();
            m_ModelOverrider = GetComponent<ModelOverrider>();
        }

        private void Start()
        {
            MoveTimeMin = MoveTime;
        }

        public override void OnEpisodeBegin()
        {
            base.OnEpisodeBegin();

            m_CurrentState = State.FindMatches;
            m_TimeUntilMove = UnityEngine.Random.Range(MoveTimeMin, MoveTimeMax);
            m_MovesMade = 0;
        }

        public bool completed;
        //public GA_Balancer balancer;
        public List<float> ContainEndTimer = new List<float>();
        [Balancer] public int m_SuccessfulRuns;
        [Balancer] public int m_TotalMoves;
        [Balancer] public int m_TotalPoints;
        [Balancer] public int m_TotalBasicCellPoints;
        [Balancer] public int m_TotalSpecialCell1Points;
        [Balancer] public int m_TotalSpecialCell2Points;
        [Balancer] public int m_TotalRefreshBoard;
        [Balancer] public float m_AverageBetweenMovesTime;
        public GA_Balancer balancer;
        public int environmentID;
        public bool success;

        private void Update()
        {
            if(balancer.completed[environmentID] == false)
            { 
                m_AverageBetweenMovesTime += Time.deltaTime;
            }
        }

        private void FixedUpdate()
        {
            // Make a move every step if we're training, or we're overriding models in CI.
            var useFast = Academy.Instance.IsCommunicatorOn || (m_ModelOverrider != null && m_ModelOverrider.HasOverrides);
            if (useFast)
            {
                FastUpdate();
            }
            else
            {
                AnimatedUpdate();
            }

            //old reset logic
            //if (balancer.finishedCalculations[environmentID] == true && balancer.gatherResults == true)
            //{
            //    balancer.finishedCalculations[environmentID] = false;
            //    //Board.ResetBoard();
            //    m_AverageBetweenMovesTime = 0;
            //    ContainEndTimer.Clear();
            //    m_TotalMoves = 0;
            //    m_TotalPoints = 0;
            //    m_TotalBasicCellPoints = 0;
            //    m_TotalSpecialCell1Points = 0;
            //    m_TotalSpecialCell2Points = 0;
            //    m_TotalRefreshBoard = 0;
            //}

            // We can't use the normal MaxSteps system to decide when to end an episode,
            // since different agents will make moves at different frequencies (depending on the number of
            // chained moves). So track a number of moves per Agent and manually interrupt the episode.
            if (m_MovesMade >= MaxMoves)
            {
                EpisodeInterrupted();
            }

            if (balancer.elapsedTimePerRun >= 60 && balancer.completed[environmentID] == false)
            {
                m_AverageBetweenMovesTime = CalculateAverageTime(ContainEndTimer);
                m_TotalMoves = ContainEndTimer.Count;
                balancer.completed[environmentID] = true;
                balancer.success[environmentID] = true;
                this.enabled = false;
                //EndEpisode();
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


        void FastUpdate()
        {
            while (true)
            {
                var hasMatched = Board.MarkMatchedCells();
                if (!hasMatched)
                {
                    break;
                }
                var pointsEarned = Board.ClearMatchedCells();
                AddReward(k_RewardMultiplier * pointsEarned);
                Board.DropCells();
                Board.FillFromAbove();
            }

            while (!HasValidMoves())
            {
                m_TotalRefreshBoard++;
                // Shuffle the board until we have a valid move.
                Board.InitSettled();
            }
            RequestDecision();
            m_MovesMade++;
        }

        void AnimatedUpdate()
        {
            State nextState;

            m_TimeUntilMove -= Time.deltaTime;
            if (m_TimeUntilMove > 0.0f)
            {
                return;
            }

            m_TimeUntilMove = UnityEngine.Random.Range(MoveTimeMin, MoveTimeMax);

            switch (m_CurrentState)
            {
                case State.FindMatches:
                    var hasMatched = Board.MarkMatchedCells();
                    nextState = hasMatched ? State.ClearMatched : State.WaitForMove;
                    if (nextState == State.WaitForMove)
                    {
                        m_MovesMade++;

                    }
                    break;
                case State.ClearMatched:
                    var pointsEarned = Board.ClearMatchedCells();
                    AddReward(k_RewardMultiplier * pointsEarned);
                    ContainEndTimer.Add(m_AverageBetweenMovesTime);
                    m_AverageBetweenMovesTime = 0;
                    nextState = State.Drop;
                    break;
                case State.Drop:
                    Board.DropCells();
                    nextState = State.FillEmpty;
                    break;
                case State.FillEmpty:
                    Board.FillFromAbove();
                    nextState = State.FindMatches;
                    break;
                case State.WaitForMove:
                    while (true)
                    {
                        m_TotalRefreshBoard++;

                        // Shuffle the board until we have a valid move.
                        bool hasMoves = HasValidMoves();
                        if (hasMoves)
                        {
                            break;
                        }
                        Board.InitSettled();
                    }
                    RequestDecision();

                    nextState = State.FindMatches;
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }

            m_CurrentState = nextState;
        }

        bool HasValidMoves()
        {
            foreach (var unused in Board.ValidMoves())
            {
                return true;
            }

            return false;
        }

    }

}
