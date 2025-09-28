using System.Collections.Generic;
using UnityEngine;

[ExecuteAlways]
[DisallowMultipleComponent]
public class GridBaker : MonoBehaviour
{
    [Header("Fixed Square Grid Area (world space)")]
    [Tooltip("Lower-left corner of the square grid in world space (Y ignored).")]
    public Vector3 origin = new Vector3(-500f, 0f, -500f);

    [Tooltip("Square side length in world units. No auto-resizing occurs unless you call BakeAround*.")]
    public float side = 1000f;

    [Header("Resolution (no autoscale)")]
    [Min(0.25f)] public float cellSize = 3f;
    [Tooltip("Allow 8-way connectivity (diagonals).")]
    public bool allowDiagonals = true;

    [Header("Collision")]
    public LayerMask obstacleMask;
    [Tooltip("Clearance radius around obstacles (meters).")]
    public float agentRadius = 1.0f;
    [Tooltip("Extra inflation (cells) to bias away from walls (does not block).")]
    [Range(0, 3)] public int inflateCells = 1;

    [Header("Debug")]
    public bool drawGizmos = true;

    // Expose a size Vector2 for legacy code that reads grid.size.x / size.y
    public Vector2 size => new Vector2(side, side);

    // === Runtime grid ===
    public class Node
    {
        public bool walkable;
        public Vector3 world;
        public int x, y;
        public float penalty;
    }

    Node[,] _grid;
    int _nx, _ny;
    float _diagCost = 1.41421356f, _straightCost = 1f;

    public int Width => _nx;
    public int Height => _ny;
    public float CellSize => cellSize;

    void OnEnable() { SafeBake(); }
    void OnValidate()
    {
        side = Mathf.Max(1f, side);
        cellSize = Mathf.Max(0.25f, cellSize);
        agentRadius = Mathf.Max(0f, agentRadius);
    }

    void Update()
    {
        if (Application.isPlaying && Input.GetKeyDown(KeyCode.C))
            SafeBake();
    }

    [ContextMenu("Bake Now")]
    void BakeNow() => SafeBake();

    // ----------------- Public helpers kept for compatibility -----------------

    /// <summary>
    /// Returns true if a world point lies inside the current baked square.
    /// </summary>
    public bool WorldInside(Vector3 world)
    {
        return world.x >= origin.x && world.x <= origin.x + side &&
               world.z >= origin.z && world.z <= origin.z + side;
    }

    /// <summary>
    /// Unclamped integer indices for a world position (useful for logs).
    /// </summary>
    public (int ix, int iy) IndexFromWorld(Vector3 world)
    {
        int ix = Mathf.RoundToInt((world.x - origin.x) / cellSize);
        int iy = Mathf.RoundToInt((world.z - origin.z) / cellSize);
        return (ix, iy);
    }

    /// <summary>
    /// Repositions the grid to a RECTANGLE that contains start & goal plus padding, then bakes.
    /// (Kept for API compatibility; you asked to avoid auto-resize by default, so this only runs when you call it.)
    /// </summary>
    public void BakeAround(Vector3 start, Vector3 goal, float padding = 30f)
    {
        float minX = Mathf.Min(start.x, goal.x) - padding;
        float maxX = Mathf.Max(start.x, goal.x) + padding;
        float minZ = Mathf.Min(start.z, goal.z) - padding;
        float maxZ = Mathf.Max(start.z, goal.z) + padding;

        origin = new Vector3(minX, 0f, minZ);
        // Keep it square even for rectangle request so heuristics/vis stay consistent
        float w = maxX - minX, h = maxZ - minZ;
        side = Mathf.Max(w, h);
        SafeBake();
    }

    /// <summary>
    /// Repositions the grid to the SMALLEST SQUARE that contains start & goal plus padding, then bakes.
    /// </summary>
    public void BakeAroundSquare(Vector3 start, Vector3 goal, float padding = 30f, bool centerOnMidpoint = true)
    {
        float minX = Mathf.Min(start.x, goal.x) - padding;
        float maxX = Mathf.Max(start.x, goal.x) + padding;
        float minZ = Mathf.Min(start.z, goal.z) - padding;
        float maxZ = Mathf.Max(start.z, goal.z) + padding;

        float w = maxX - minX, h = maxZ - minZ;
        float s = Mathf.Max(w, h);

        if (centerOnMidpoint)
        {
            float cx = (minX + maxX) * 0.5f;
            float cz = (minZ + maxZ) * 0.5f;
            origin = new Vector3(cx - s * 0.5f, 0f, cz - s * 0.5f);
        }
        else
        {
            origin = new Vector3(minX, 0f, minZ);
        }

        side = s;
        SafeBake();
    }

    // ----------------- Bake (NO autoscale) -----------------
    public void SafeBake()
    {
        try { Bake(); }
        catch (System.Exception ex) { Debug.LogException(ex); }
    }

    public void Bake()
    {
        int nx = Mathf.Max(1, Mathf.RoundToInt(side / cellSize));
        int ny = nx; // square

        _nx = nx; _ny = ny;
        _grid = new Node[_nx, _ny];

        for (int y = 0; y < _ny; y++)
            for (int x = 0; x < _nx; x++)
            {
                var w = IndexToWorld(x, y);
                var n = new Node
                {
                    x = x,
                    y = y,
                    world = w,
                    walkable = IsCellWalkable(w),
                    penalty = 0f
                };
                _grid[x, y] = n;
            }

        // near-wall bias (does NOT block)
        if (inflateCells > 0)
        {
            bool[,] near = new bool[_nx, _ny];
            for (int y = 0; y < _ny; y++)
                for (int x = 0; x < _nx; x++)
                    if (!_grid[x, y].walkable)
                        MarkNeighbors(x, y, inflateCells, near);

            for (int y = 0; y < _ny; y++)
                for (int x = 0; x < _nx; x++)
                    if (near[x, y] && _grid[x, y].walkable)
                        _grid[x, y].penalty = 0.35f;
        }

        // stats
        int walk = 0, block = 0;
        for (int y = 0; y < _ny; y++)
            for (int x = 0; x < _nx; x++)
                if (_grid[x, y].walkable) walk++; else block++;

        Debug.Log($"[GridBaker] Baked square {_nx}x{_ny} cells. Walkable={walk}, Blocked={block}, mask=[{MaskToLayers(obstacleMask)}]");
        if (walk == 0)
        {
            Debug.LogWarning("[GridBaker] All cells blocked. Running probe...");
            DebugProbeBlocked();
        }

    }

    // ----------------- Queries -----------------
    public bool InBounds(int x, int y) => x >= 0 && x < _nx && y >= 0 && y < _ny;

    public Node NodeFromWorld(Vector3 world)
    {
        int ix = Mathf.Clamp(Mathf.RoundToInt((world.x - origin.x) / cellSize), 0, _nx - 1);
        int iy = Mathf.Clamp(Mathf.RoundToInt((world.z - origin.z) / cellSize), 0, _ny - 1);
        return _grid[ix, iy];
    }

    public Vector3 IndexToWorld(int x, int y)
    {
        float wx = origin.x + x * cellSize;
        float wz = origin.z + y * cellSize;
        return new Vector3(wx, 0f, wz);
    }

    public IEnumerable<Node> Neighbors(Node n)
    {
        // 4-way
        int[,] four = { { 1, 0 }, { -1, 0 }, { 0, 1 }, { 0, -1 } };
        for (int i = 0; i < four.GetLength(0); i++)
        {
            int x = n.x + four[i, 0];
            int y = n.y + four[i, 1];
            if (InBounds(x, y))
            {
                var m = _grid[x, y];
                if (m.walkable) yield return m;
            }
        }

        if (allowDiagonals)
        {
            int[,] diag = { { 1, 1 }, { -1, 1 }, { 1, -1 }, { -1, -1 } };
            for (int i = 0; i < diag.GetLength(0); i++)
            {
                int x = n.x + diag[i, 0];
                int y = n.y + diag[i, 1];
                if (InBounds(x, y))
                {
                    var m = _grid[x, y];
                    if (m.walkable) yield return m;
                }
            }
        }
    }

    public float StepCost(Node a, Node b)
    {
        bool diag = (a.x != b.x) && (a.y != b.y);
        float baseCost = diag ? _diagCost : _straightCost;
        return baseCost + 0.5f * (a.penalty + b.penalty);
    }

    // ----------------- Internals -----------------
    void MarkNeighbors(int cx, int cy, int r, bool[,] arr)
    {
        for (int dy = -r; dy <= r; dy++)
            for (int dx = -r; dx <= r; dx++)
            {
                int x = cx + dx, y = cy + dy;
                if (InBounds(x, y)) arr[x, y] = true;
            }
    }

    bool IsCellWalkable(Vector3 p)
    {
        // Slight Y raise to avoid ground collider; ensure obstacleMask EXCLUDES water.
        return !Physics.CheckSphere(p + Vector3.up * 0.5f,
                                    Mathf.Max(0.01f, agentRadius),
                                    obstacleMask,
                                    QueryTriggerInteraction.Ignore);
    }

    // ----------------- Gizmos -----------------
    void OnDrawGizmos()
    {
        if (!drawGizmos) return;

        var center = new Vector3(origin.x + side * 0.5f, 0f, origin.z + side * 0.5f);
        var extents = new Vector3(side, 0.02f, side);
        Gizmos.color = new Color(0f, 1f, 0.2f, 0.6f);
        Gizmos.DrawWireCube(center + Vector3.up * 0.01f, extents);

#if UNITY_EDITOR
        UnityEditor.Handles.Label(center + Vector3.up * 0.6f,
            $"Square side={side:0.##}  cell={cellSize:0.##}");
#endif

        if (_grid == null) return;

        for (int y = 0; y < _ny; y++)
            for (int x = 0; x < _nx; x++)
            {
                var n = _grid[x, y];
                Gizmos.color = n.walkable
                    ? (n.penalty > 0 ? new Color(1f, 0.7f, 0f, 0.2f) : new Color(0, 0.6f, 1f, 0.15f))
                    : new Color(1, 0, 0, 0.35f);
                Gizmos.DrawCube(n.world + Vector3.up * 0.01f,
                                new Vector3(cellSize * 0.98f, 0.02f, cellSize * 0.98f));
            }
    }

    // --- Debug helpers (GridBaker) ---

    string MaskToLayers(LayerMask m)
    {
        if (m.value == 0) return "(empty)";
        var names = new System.Text.StringBuilder();
        for (int i = 0; i < 32; i++)
        {
            if (((1 << i) & m.value) != 0)
            {
                if (names.Length > 0) names.Append(", ");
                names.Append(LayerMask.LayerToName(i));
            }
        }
        return names.ToString();
    }

    void DebugProbeBlocked()
    {
        // sample a few cells across the grid and list what colliders are causing blocks
        var samples = new List<Vector3>();
        samples.Add(new Vector3(origin.x + side * 0.25f, 0f, origin.z + side * 0.25f));
        samples.Add(new Vector3(origin.x + side * 0.50f, 0f, origin.z + side * 0.50f));
        samples.Add(new Vector3(origin.x + side * 0.75f, 0f, origin.z + side * 0.75f));

        var buf = new Collider[32];
        foreach (var p in samples)
        {
            int n = Physics.OverlapSphereNonAlloc(p + Vector3.up * 0.5f,
                                                  Mathf.Max(0.01f, agentRadius),
                                                  buf, obstacleMask,
                                                  QueryTriggerInteraction.Ignore);
            if (n == 0)
            {
                Debug.Log($"[GridBaker/Probe] Sample at {p} hit NOTHING on mask [{MaskToLayers(obstacleMask)}].");
            }
            else
            {
                for (int i = 0; i < n; i++)
                {
                    if (!buf[i]) continue;
                    var go = buf[i].gameObject;
                    Debug.Log($"[GridBaker/Probe] Sample at {p} BLOCKED by '{go.name}' (layer='{LayerMask.LayerToName(go.layer)}', trigger={buf[i].isTrigger})");
                }
            }
        }
    }

}
