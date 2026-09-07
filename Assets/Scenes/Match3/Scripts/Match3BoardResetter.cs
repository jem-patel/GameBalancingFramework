using System.Collections;
using UnityEngine;
using Unity.MLAgentsExamples;

public class Match3BoardResetter : MonoBehaviour, IResettable
{
    private Match3Board board;
    private Coroutine resetRoutine;

    private void Awake()
    {
        board = GetComponent<Match3Board>();
    }

    public void ResetState()
    {
        if (board == null)
            return;

        if (resetRoutine != null)
            StopCoroutine(resetRoutine);

        resetRoutine = StartCoroutine(DelayedBoardReset());
    }

    private IEnumerator DelayedBoardReset()
    {
        // Wait one frame so the balancer can apply
        // m_BoardRows, m_BoardColumns and NumCellTypes.
        yield return null;

        board.ResetBoard();
        board.InitSettled();

        resetRoutine = null;
    }
}
