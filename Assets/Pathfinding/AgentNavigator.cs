//Handles waypoint following like a state machine

using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class AgentNavigator : MonoBehaviour
{
    [Header("Movement")]
    public float cruiseSpeed = 6f;
    public float turnRateDeg = 720f;
    public float arriveRadius = 0.75f;

    [Header("Refs")]
    public WaypointLineRenderer debugPathRenderer;

    CharacterController cc;
    List<Vector3> path = new();
    int idx = 0;
    bool navigating = false;

    void Awake()
    {
        cc = GetComponent<CharacterController>();
        if (!debugPathRenderer) debugPathRenderer = GetComponent<WaypointLineRenderer>();
    }

    public AStarPathfinder pathfinder;

    public void GoTo(Vector3 worldTarget)
    {
        if (!pathfinder) pathfinder = FindObjectOfType<AStarPathfinder>();
        if (pathfinder && pathfinder.TryFindPath(transform.position, worldTarget, out var pts)
            && pts != null && pts.Count > 1)
        {
            navigating = true;
            path = pts;
            idx = 0;
            if (debugPathRenderer) debugPathRenderer.Show(path);
        }
        else
        {
            navigating = false;
            path = new List<Vector3>();
            if (debugPathRenderer) debugPathRenderer.Clear();
        }
    }


    void OnPath(bool ok, List<Vector3> pts)
    {
        navigating = ok && pts != null && pts.Count > 1;
        path = navigating ? pts : new List<Vector3>();
        idx = navigating ? 0 : 0;
        if (debugPathRenderer) debugPathRenderer.Show(path);
    }

    public bool HasArrived => navigating == false;

    void Update()
    {
        if (!navigating) return;
        // Advance along waypoints
        var target = path[idx];
        Vector3 to = new Vector3(target.x - transform.position.x, 0f, target.z - transform.position.z);
        float dist = to.magnitude;

        if (dist < arriveRadius)
        {
            idx++;
            if (idx >= path.Count)
            {
                navigating = false;
                if (debugPathRenderer) debugPathRenderer.Clear();
                return;
            }
            return;
        }

        // steer & move
        Vector3 dir = to / Mathf.Max(dist, 0.0001f);

        // Face direction
        if (dir.sqrMagnitude > 0.0001f)
        {
            var targetRot = Quaternion.LookRotation(dir, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, turnRateDeg * Time.deltaTime);
        }

        // Move forward
        Vector3 vel = transform.forward * cruiseSpeed;

        // TODO: hook your boat motor here instead of CharacterController if you have one
        cc.SimpleMove(new Vector3(vel.x, 0f, vel.z));
    }
}
