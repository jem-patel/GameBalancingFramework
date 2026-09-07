using GameBalancer.Framework;
using System;
using Unity.MLAgents.Integrations.Match3;
using UnityEngine;
using UnityEngine.Serialization;

namespace Unity.MLAgentsExamples
{


    public class Match3Board : AbstractBoard
    {
        [Balancer] public int MinRows;
        [FormerlySerializedAs("Rows")]
        [Balancer] public int MaxRows;
        [Balancer] public int m_BoardRows;


        [Balancer] public int MinColumns;
        [FormerlySerializedAs("Columns")]
        [Balancer] public int MaxColumns;
        [Balancer] public int m_BoardColumns;

        [Balancer] public int NumCellTypes;
        public int NumSpecialTypes;

        public const int k_EmptyCell = -1;
        [Tooltip("Points earned for clearing a basic cell (cube)")]
        [Balancer] public int m_BasicCellPoints = 1;

        [Tooltip("Points earned for clearing a special cell (sphere)")]
        [Balancer] public int m_SpecialCell1Points = 2;

        [Tooltip("Points earned for clearing an extra special cell (plus)")]
        [Balancer] public int m_SpecialCell2Points = 3;

        /// <summary>
        /// Seed to initialize the <see cref="System.Random"/> object.
        /// </summary>
        public int RandomSeed;

        [Header("Deterministic Board")]
        [Tooltip("When enabled, the board randomizer is reset to FixedBoardSeed whenever the board resets, so the same board is generated every run.")]
        public bool UseFixedBoardSeed = false;

        [Tooltip("Seed used when UseFixedBoardSeed is enabled.")]
        public int FixedBoardSeed = 12345;

        (int CellType, int SpecialType)[,] m_Cells;
        bool[,] m_Matched;

        private BoardSize m_CurrentBoardSize;

        System.Random m_Random;
        public Match3Agent Agent;
        Match3Drawer match3Drawer;


        void Awake()
        {
            m_Cells = new (int, int)[MaxColumns, MaxRows];
            m_Matched = new bool[MaxColumns, MaxRows];

            // Start using the upperBound rows and columns, but we'll update the current size at the start of each episode.
            m_CurrentBoardSize = new BoardSize
            {
                Rows = MaxRows,
                Columns = MaxColumns,
                NumCellTypes = NumCellTypes,
                NumSpecialTypes = NumSpecialTypes
            };

        }

        void Start()
        {
            Agent.enabled = false;

            ResetRandomGenerator();
            InitRandom();
            match3Drawer = gameObject.GetComponent<Match3Drawer>();
            Agent.enabled = true;
        }

        public override BoardSize GetMaxBoardSize()
        {
            return new BoardSize
            {
                Rows = MaxRows,
                Columns = MaxColumns,
                NumCellTypes = NumCellTypes,
                NumSpecialTypes = NumSpecialTypes
            };
        }

        public override BoardSize GetCurrentBoardSize()
        {
            return new BoardSize
            {
                Rows = m_CurrentBoardSize.Rows,
                Columns = m_CurrentBoardSize.Columns,
                NumCellTypes = NumCellTypes,
                NumSpecialTypes = NumSpecialTypes
            };
        }


        /// <summary>
        /// Change the board size to a random size between the lowerBound and upperBound rows and columns. This is
        /// cached so that the size is consistent until it is updated.
        /// This is just for an example; you can change your board size however you want.
        /// </summary>
        public void UpdateCurrentBoardSize()
        {
            //var newRows = m_Random.Next(MinRows, MaxRows + 1);
            //var newCols = m_Random.Next(MinColumns, MaxColumns + 1);
            m_CurrentBoardSize.Rows = m_BoardRows;
            m_CurrentBoardSize.Columns = m_BoardColumns;

            if (m_BoardRows == 0 || m_BoardColumns == 0)
                Debug.Log(m_BoardRows + " " + m_BoardColumns);
        }

        public override bool MakeMove(Move move)
        {
            if (!IsMoveValid(move))
            {
                return false;
            }
            var originalValue = m_Cells[move.Column, move.Row];
            var (otherRow, otherCol) = move.OtherCell();
            var destinationValue = m_Cells[otherCol, otherRow];

            m_Cells[move.Column, move.Row] = destinationValue;
            m_Cells[otherCol, otherRow] = originalValue;
            return true;
        }

        public override int GetCellType(int row, int col)
        {
            //if (row >= m_CurrentBoardSize.Rows || col >= m_CurrentBoardSize.Columns)
            //{
            //    throw new IndexOutOfRangeException();
            //}
            return m_Cells[col, row].CellType;
        }

        public override int GetSpecialType(int row, int col)
        {
            if (row >= m_CurrentBoardSize.Rows || col >= m_CurrentBoardSize.Columns)
            {
                throw new IndexOutOfRangeException();
            }
            return m_Cells[col, row].SpecialType;
        }

        public override bool IsMoveValid(Move m)
        {
            if (m_Cells == null)
            {
                return false;
            }

            return SimpleIsMoveValid(m);
        }

        public bool MarkMatchedCells(int[,] cells = null)
        {
            ClearMarked();
            bool madeMatch = false;
            for (var i = 0; i < m_CurrentBoardSize.Rows; i++)
            {
                for (var j = 0; j < m_CurrentBoardSize.Columns; j++)
                {
                    // Check vertically
                    var matchedRows = 0;
                    for (var iOffset = i; iOffset < m_CurrentBoardSize.Rows; iOffset++)
                    {
                        if (m_Cells[j, i].CellType != m_Cells[j, iOffset].CellType)
                        {
                            break;
                        }

                        matchedRows++;
                    }

                    if (matchedRows >= 3)
                    {
                        madeMatch = true;
                        for (var k = 0; k < matchedRows; k++)
                        {
                            m_Matched[j, i + k] = true;
                        }
                    }

                    // Check vertically
                    var matchedCols = 0;
                    for (var jOffset = j; jOffset < m_CurrentBoardSize.Columns; jOffset++)
                    {
                        if (m_Cells[j, i].CellType != m_Cells[jOffset, i].CellType)
                        {
                            break;
                        }

                        matchedCols++;
                    }

                    if (matchedCols >= 3)
                    {
                        madeMatch = true;
                        for (var k = 0; k < matchedCols; k++)
                        {
                            m_Matched[j + k, i] = true;
                        }
                    }
                }
            }

            return madeMatch;
        }

        /// <summary>
        /// Sets cells that are matched to the empty cell, and returns the score earned.
        /// </summary>
        /// <returns></returns>
        public int ClearMatchedCells()
        {
            var pointsByType = new[] { m_BasicCellPoints, m_SpecialCell1Points, m_SpecialCell2Points };
            int pointsEarned = 0;
            for (var i = 0; i < m_CurrentBoardSize.Rows; i++)
            {
                for (var j = 0; j < m_CurrentBoardSize.Columns; j++)
                {
                    if (m_Matched[j, i])
                    {
                        var speciaType = GetSpecialType(i, j);
                        pointsEarned += pointsByType[speciaType];
                        m_Cells[j, i] = (k_EmptyCell, 0);

                        switch (speciaType)
                        {
                            case 0: // BasicCell
                                Agent.m_TotalBasicCellPoints += pointsByType[speciaType];
                                break;
                            case 1: // SpecialCell1
                                Agent.m_TotalSpecialCell1Points += pointsByType[speciaType];
                                break;
                            case 2: // SpecialCell2
                                Agent.m_TotalSpecialCell2Points += pointsByType[speciaType];
                                break;
                        }
                    }
                }
            }

            ClearMarked(); // TODO clear here or at start of matching?

            Agent.m_TotalPoints += pointsEarned;
            return pointsEarned;
        }

        public bool DropCells()
        {
            var madeChanges = false;
            // Gravity is applied in the negative row direction
            for (var j = 0; j < m_CurrentBoardSize.Columns; j++)
            {
                var writeIndex = 0;
                for (var readIndex = 0; readIndex < m_CurrentBoardSize.Rows; readIndex++)
                {
                    m_Cells[j, writeIndex] = m_Cells[j, readIndex];
                    if (m_Cells[j, readIndex].CellType != k_EmptyCell)
                    {
                        writeIndex++;
                    }
                }

                // Fill in empties at the end
                for (; writeIndex < m_CurrentBoardSize.Rows; writeIndex++)
                {
                    madeChanges = true;
                    m_Cells[j, writeIndex] = (k_EmptyCell, 0);
                }
            }

            return madeChanges;
        }

        public bool FillFromAbove()
        {
            bool madeChanges = false;
            for (var i = 0; i < m_CurrentBoardSize.Rows; i++)
            {
                for (var j = 0; j < m_CurrentBoardSize.Columns; j++)
                {
                    if (m_Cells[j, i].CellType == k_EmptyCell)
                    {
                        madeChanges = true;
                        m_Cells[j, i] = (GetRandomCellType(), GetRandomSpecialType());
                    }
                }
            }

            return madeChanges;
        }

        public (int, int)[,] Cells
        {
            get { return m_Cells; }
        }

        public bool[,] Matched
        {
            get { return m_Matched; }
        }

        // Initialize the board to random values.
        public void InitRandom()
        {
            for (var i = 0; i < MaxRows; i++)
            {
                for (var j = 0; j < MaxColumns; j++)
                {
                    m_Cells[j, i] = (GetRandomCellType(), GetRandomSpecialType());
                }
            }
        }

        public void InitSettled()
        {
            InitRandom();
            while (true)
            {
                var anyMatched = MarkMatchedCells();
                if (!anyMatched)
                {
                    return;
                }
                ClearMatchedCells();
                DropCells();
                FillFromAbove();
            }
        }

        void ClearMarked()
        {
            for (var i = 0; i < MaxRows; i++)
            {
                for (var j = 0; j < MaxColumns; j++)
                {
                    m_Matched[j, i] = false;
                }
            }
        }

        void ClearBoard()
        {
            for (var i = 0; i < 9; i++)
            {
                for (var j = 0; j < 8; j++)
                {
                    m_Cells[j, i] = (k_EmptyCell, 0);
                }
            }
        }


        public void ResetBoard()
        {
            UpdateCurrentBoardSize();
            ResetRandomGenerator();
        }

        void ResetRandomGenerator()
        {
            var seed = UseFixedBoardSeed
                ? FixedBoardSeed
                : (RandomSeed == -1 ? gameObject.GetInstanceID() : RandomSeed);

            m_Random = new System.Random(seed);
        }

        int GetRandomCellType()
        {
            if (m_Random != null)
                return m_Random.Next(0, NumCellTypes);
            else
                return 0;
        }

        int GetRandomSpecialType()
        {
            // 1 in N chance to get a type-2 special
            // 2 in N chance to get a type-1 special
            // otherwise 0 (boring)
            var N = 10;
            var val = m_Random.Next(0, N);
            if (val == 0)
            {
                return 2;
            }

            if (val <= 2)
            {
                return 1;
            }

            return 0;
        }

    }
}
