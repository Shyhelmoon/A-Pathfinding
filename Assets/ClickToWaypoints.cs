using System.Collections.Generic;
using UnityEngine;

public class ClickToWaypoints : MonoBehaviour
{
    [Header("Refs")]
    public Camera cam;
    public AStarPathfinder pathfinder;           // must reference your AStarPathfinder
    public WaypointLineRenderer lineRenderer;    // has a LineRenderer

    [Header("Layers")]
    public LayerMask groundMask;                 // include your Ground/Water layer

    [Header("Convenience")]
    public bool autoBakeAround = true;           // rebake a small window around start/goal
    public float bakePadding = 40f;              // meters of margin around the two points

    Vector3? start;

    void Reset()
    {
        cam = Camera.main;
        if (!lineRenderer)
        {
            var go = new GameObject("Path Debug");
            go.transform.position = Vector3.zero;
            lineRenderer = go.AddComponent<WaypointLineRenderer>();
        }
        if (!pathfinder) pathfinder = FindObjectOfType<AStarPathfinder>();
    }


    void Update()
    {
        if (Input.GetMouseButtonDown(0)) // LMB: set start
        {
            if (!RayToGround(out Vector3 hit))
            {
                Debug.LogWarning("[ClickToWaypoints] LMB: Ray did not hit ground (check groundMask & ocean collider/layer).");
                return;
            }

            start = hit;
            Debug.Log($"[ClickToWaypoints] Start set @ {hit}");
            lineRenderer?.Show(new List<Vector3> { hit });
        }
        else if (Input.GetMouseButtonDown(1)) // RMB: set target
        {
            if (!start.HasValue)
            {
                Debug.LogWarning("[ClickToWaypoints] Set a start with LMB first.");
                return;
            }

            if (!pathfinder)
            {
                pathfinder = FindObjectOfType<AStarPathfinder>();
                if (!pathfinder) { Debug.LogError("[ClickToWaypoints] No AStarPathfinder in scene."); return; }
            }

            if (!RayToGround(out Vector3 target))
            {
                Debug.LogWarning("[ClickToWaypoints] RMB: Ray did not hit ground (check groundMask & ocean collider/layer).");
                return;
            }

            var grid = pathfinder.grid;
            if (!grid)
            {
                Debug.LogError("[ClickToWaypoints] A* has no GridBaker assigned.");
                return;
            }

            // Optional: ensure coverage by rebaking a windowed grid
            if (autoBakeAround)
            {
                grid.BakeAround(start.Value, target, bakePadding);
                Debug.Log($"[ClickToWaypoints] Auto-baked window around start/target (padding {bakePadding}). " +
                          $"origin={grid.origin}, size={grid.size}, cell={grid.CellSize}");
            }

            // Check coverage BEFORE calling A*
            bool startInside = WorldInside(grid, start.Value);
            bool goalInside = WorldInside(grid, target);
            if (!startInside || !goalInside)
            {
                Debug.LogWarning($"[ClickToWaypoints] Start/Goal outside grid. " +
                                 $"startInside={startInside}, goalInside={goalInside}. " +
                                 $"Grid origin={grid.origin}, size={grid.size}, cell={grid.CellSize}");
                lineRenderer?.Clear();
                return;
            }

            // Check walkability BEFORE calling A*
            var sNode = grid.NodeFromWorld(start.Value);
            var gNode = grid.NodeFromWorld(target);

            if (!sNode.walkable || !gNode.walkable)
            {
                var (sx, sy) = IndexFromWorld(grid, start.Value);
                var (gx, gy) = IndexFromWorld(grid, target);
                Debug.LogWarning($"[ClickToWaypoints] Start/Goal not walkable. " +
                                 $"startWalkable={sNode.walkable} at ({sx},{sy}) world {sNode.world} | " +
                                 $"goalWalkable={gNode.walkable} at ({gx},{gy}) world {gNode.world}. " +
                                 $"Likely causes: obstacleMask includes water, agentRadius too big, or grid not covering area.");
                lineRenderer?.Clear();
                return;
            }

            // Finally run A*
            if (pathfinder.TryFindPath(start.Value, target, out var path) && path != null && path.Count > 1)
            {
                Debug.Log($"[ClickToWaypoints] Path OK. points={path.Count}");
                PathDebugGizmos.lastPath = path;
                lineRenderer?.Show(path);
            }
            else
            {
                Debug.LogWarning("[ClickToWaypoints] No path found (A* search failed). " +
                                 "If start/goal were walkable & inside grid, corridors may be disconnected due to clearance.");
                lineRenderer?.Clear();
            }
        }
    }

    bool RayToGround(out Vector3 hitPoint)
    {
        hitPoint = default;
        var c = cam ? cam : Camera.main;
        if (!c) { Debug.LogError("[ClickToWaypoints] No camera assigned and no MainCamera found."); return false; }

        var ray = c.ScreenPointToRay(Input.mousePosition);
        if (Physics.Raycast(ray, out var hit, 10000f, groundMask, QueryTriggerInteraction.Ignore))
        {
            hitPoint = new Vector3(hit.point.x, 0f, hit.point.z);
            return true;
        }
        return false;
    }

    // Helpers mirror the ones I suggested adding to GridBaker/A*
    static bool WorldInside(GridBaker grid, Vector3 world)
    {
        return world.x >= grid.origin.x && world.x <= grid.origin.x + grid.size.x &&
               world.z >= grid.origin.z && world.z <= grid.origin.z + grid.size.y;
    }

    static (int ix, int iy) IndexFromWorld(GridBaker grid, Vector3 world)
    {
        int ix = Mathf.RoundToInt((world.x - grid.origin.x) / grid.CellSize);
        int iy = Mathf.RoundToInt((world.z - grid.origin.z) / grid.CellSize);
        return (ix, iy);
    }
}
