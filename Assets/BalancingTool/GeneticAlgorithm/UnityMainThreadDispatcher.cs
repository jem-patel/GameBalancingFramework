using System;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;

public class UnityMainThreadDispatcher : MonoBehaviour
{
    private static readonly Queue<Action> _executionQueue = new();
    private static UnityMainThreadDispatcher _instance;
    private static int _mainThreadId;

    // Automatically create the dispatcher on the main thread before any scene loads
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Initialize()
    {
        if (_instance != null) return;

        _mainThreadId = Thread.CurrentThread.ManagedThreadId;

        var obj = new GameObject("MainThreadDispatcher");
        _instance = obj.AddComponent<UnityMainThreadDispatcher>();
        DontDestroyOnLoad(obj);
    }

    public static UnityMainThreadDispatcher Instance()
    {
        if (_instance == null)
        {
            throw new InvalidOperationException("UnityMainThreadDispatcher not initialized yet. Make sure it is created on the main thread before use.");
        }

        return _instance;
    }

    public static bool IsMainThread =>
        Thread.CurrentThread.ManagedThreadId == _mainThreadId;

    // Queue an action to be executed on the main Unity thread
    // Safe to call from any thread
    public void Enqueue(Action action)
    {
        if (action == null) return;

        lock (_executionQueue)
        {
            _executionQueue.Enqueue(action);
        }
    }

    private void Update()
    {
        lock (_executionQueue)
        {
            while (_executionQueue.Count > 0)
            {
                try
                {
                    _executionQueue.Dequeue().Invoke();
                }
                catch (Exception ex)
                {
                    Debug.LogException(ex);
                }
            }
        }
    }
}
