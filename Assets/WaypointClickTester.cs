using System.Collections.Generic;
using UnityEngine;

public class WaypointClickTester : MonoBehaviour
{
    [Header("Scene Refs")]
    public AStarPathfinder pathfinder;          // assign in Inspector
    public WaypointLineRenderer lineRenderer;   // assign in Inspector
    public LayerMask groundMask;                // layer(s) you click on (water/ground)

    [Header("Visuals")]
    public bool drawGizmos = true;
    public Color startColor = Color.green;
    public Color targetColor = Color.red;
    public float gizmoRadius = 0.5f;

    private Vector3 startPoint;
    private bool hasStart = false;

    void Reset()
    {
        if (!pathfinder) pathfinder = FindObjectOfType<AStarPathfinder>();
        if (!lineRenderer) lineRenderer = FindObjectOfType<WaypointLineRenderer>();
    }

    void Update()
    {
        // Left click: set start (or clear if Shift held)
        if (Input.GetMouseButtonDown(0))
        {
            if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift))
            {
                hasStart = false;
                if (lineRenderer) lineRenderer.Clear();
                return;
            }

            if (RayToGround(out var hitPos))
            {
                if (IsWalkable(hitPos))
                {
                    startPoint = Flatten(hitPos);
                    hasStart = true;
                }
                else
                {
                    Debug.LogWarning("Start point is not walkable. Pick an empty cell.");
                }
            }
        }

        // Right click: set target and run A*
        if (Input.GetMouseButtonDown(1) && hasStart)
        {
            if (RayToGround(out var hitPos))
            {
                var target = Flatten(hitPos);
                if (!IsWalkable(target))
                {
                    Debug.LogWarning("Target point is not walkable. Pick an empty cell.");
                    return;
                }

                if (pathfinder.TryFindPath(startPoint, target, out List<Vector3> path))
                {
                    if (lineRenderer) lineRenderer.Show(path);
                }
                else
                {
                    if (lineRenderer) lineRenderer.Clear();
                    Debug.LogWarning("A* found no path between start and target.");
                }
            }
        }
    }

    bool RayToGround(out Vector3 point)
    {
        var ray = Camera.main.ScreenPointToRay(Input.mousePosition);
        if (Physics.Raycast(ray, out var hit, 10000f, groundMask, QueryTriggerInteraction.Ignore))
        {
            point = hit.point;
            return true;
        }
        point = default;
        return false;
    }

    bool IsWalkable(Vector3 world)
    {
        if (!pathfinder || !pathfinder.grid) return true; // best-effort if not assigned
        var node = pathfinder.grid.NodeFromWorld(world);
        return node.walkable;
    }

    static Vector3 Flatten(Vector3 v) { v.y = 0f; return v; }

    void OnDrawGizmos()
    {
        if (!drawGizmos) return;

        if (hasStart)
        {
            Gizmos.color = startColor;
            Gizmos.DrawSphere(startPoint + Vector3.up * 0.05f, gizmoRadius);
        }

        if (lineRenderer != null && lineRenderer.enabled)
        {
            // Draw last clicked target (end of the line) if available
            var lr = lineRenderer.GetComponent<LineRenderer>();
            if (lr && lr.positionCount > 0)
            {
                Gizmos.color = targetColor;
                var end = lr.GetPosition(lr.positionCount - 1);
                Gizmos.DrawSphere(end + Vector3.up * 0.05f, gizmoRadius);
            }
        }
    }
}
