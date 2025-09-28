//Queues pathing requests

using System;
using System.Collections.Generic;
using UnityEngine;

public class PathRequestManager : MonoBehaviour
{
    public static PathRequestManager Instance { get; private set; }
    public AStarPathfinder pathfinder;

    void Awake()
    {
        if (Instance && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        if (!pathfinder) pathfinder = FindObjectOfType<AStarPathfinder>();
    }

    public void RequestPath(Vector3 start, Vector3 goal, Action<bool, List<Vector3>> callback)
    {
        bool ok = pathfinder.TryFindPath(start, goal, out var path);
        callback?.Invoke(ok, path);
    }
}
