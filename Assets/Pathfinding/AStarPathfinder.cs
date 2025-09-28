using System.Collections.Generic;
using UnityEngine;

public class AStarPathfinder : MonoBehaviour
{
    public GridBaker grid;

    [Header("Collision / Prune")]
    [Tooltip("Layer(s) considered solid for line-of-sight pruning. Should match GridBaker.obstacleMask.")]
    public LayerMask obstacleMask;
    [Tooltip("If true, remove intermediate points that are visible.")]
    public bool lineOfSightPrune = true;

    [Header("Convenience")]
    [Tooltip("If true, rebake a windowed grid around (start, goal) before searching.")]
    public bool autoBakeAround = false;
    [Tooltip("Padding (meters) added on each side when auto baking around (start, goal).")]
    public float bakePadding = 40f;

    void Reset()
    {
        if (!grid) grid = FindObjectOfType<GridBaker>();
        obstacleMask = grid ? grid.obstacleMask : 0;
    }

    // --- Public API ---------------------------------------------------------

    public bool TryFindPath(Vector3 startWorld, Vector3 goalWorld, out List<Vector3> path)
    {
        path = new List<Vector3>();

        if (!grid)
        {
            Debug.LogError("[A*] Grid is null. Assign your GridBaker.");
            return false;
        }

        // Optional: ensure we actually cover the points clicked
        if (autoBakeAround)
        {
            grid.BakeAround(startWorld, goalWorld, bakePadding);
        }

        // Detect “outside grid” early (GridBaker clamps internally; we want to know!)
        if (!WorldInside(startWorld) || !WorldInside(goalWorld))
        {
            Debug.LogWarning($"[A*] Start/Goal outside grid area. " +
                             $"startInside={WorldInside(startWorld)}, goalInside={WorldInside(goalWorld)} | " +
                             $"origin={grid.origin}, size={grid.size}, cell={grid.CellSize}");
            return false;
        }

        // Check start/goal walkable with clear logs
        var s = grid.NodeFromWorld(startWorld);
        var g = grid.NodeFromWorld(goalWorld);
        var (sx, sy) = IndexFromWorld(startWorld);
        var (gx, gy) = IndexFromWorld(goalWorld);

        if (!s.walkable || !g.walkable)
        {
            Debug.LogWarning($"[A*] Start/Goal not walkable. " +
                             $"startWalkable={s.walkable} at ({sx},{sy}) world {s.world} | " +
                             $"goalWalkable={g.walkable} at ({gx},{gy}) world {g.world}. " +
                             $"Check: obstacleMask excludes water, agentRadius/cellSize, grid coverage.");
            return false;
        }

        // Do the search
        path = FindPathInternal(s, g);
        if (path.Count == 0)
        {
            Debug.LogWarning("[A*] Open set exhausted—no route found (likely corridor fully blocked by clearance or disconnected regions).");
            return false;
        }

        // Optional LOS prune (mask must match bake to avoid cutting through walls)
        if (lineOfSightPrune)
        {
            if (obstacleMask != grid.obstacleMask)
            {
                Debug.LogWarning("[A*] Prune obstacleMask differs from GridBaker.obstacleMask; pruning may be inaccurate. Consider matching them.");
            }
            if (path.Count >= 2) path = Prune(path);
        }

        return path.Count > 0;
    }

    // --- Core search (unchanged logic, plus tiny robustness) ----------------

    List<Vector3> FindPathInternal(GridBaker.Node s, GridBaker.Node g)
    {
        var open = new MinHeap<NodeRec>(64);
        var came = new Dictionary<(int, int), (int, int)>();
        var gScore = new Dictionary<(int, int), float>();

        var sKey = Key(s);
        gScore[sKey] = 0f;
        open.Push(new NodeRec(s, Heuristic(s, g)));

        int expansions = 0;

        while (open.Count > 0)
        {
            var cur = open.Pop();
            expansions++;

            if (cur.node == g)
            {
                var path = Reconstruct(came, s, g);
                // Debug
                Debug.Log($"[A*] Found path. nodes={path.Count}, expansions={expansions}");
                return path;
            }

            foreach (var nb in grid.Neighbors(cur.node))
            {
                float curG = gScore[Key(cur.node)];
                float tentative = curG + grid.StepCost(cur.node, nb);
                var k = Key(nb);

                if (!gScore.TryGetValue(k, out float best) || tentative < best)
                {
                    gScore[k] = tentative;
                    came[k] = Key(cur.node);
                    float f = tentative + Heuristic(nb, g);
                    open.Push(new NodeRec(nb, f));
                }
            }
        }

        return new List<Vector3>();
    }

    float Heuristic(GridBaker.Node a, GridBaker.Node b)
    {
        // Octile (works for 8- or 4-way)
        float dx = Mathf.Abs(a.x - b.x);
        float dy = Mathf.Abs(a.y - b.y);
        const float D = 1f, D2 = 1.41421356f;
        return (dx + dy) + (D2 - 2f * D) * Mathf.Min(dx, dy);
    }

    List<Vector3> Reconstruct(Dictionary<(int, int), (int, int)> came, GridBaker.Node s, GridBaker.Node g)
    {
        var list = new List<Vector3>();
        var cur = Key(g);
        list.Add(g.world);
        while (came.TryGetValue(cur, out var prev))
        {
            var n = Get(prev);
            list.Add(n.world);
            cur = prev;
        }
        list.Add(s.world);
        list.Reverse();
        return list;
    }

    List<Vector3> Prune(List<Vector3> pts)
    {
        if (pts.Count <= 2) return pts;
        var outPts = new List<Vector3> { pts[0] };
        int anchor = 0, probe = 2;

        while (probe < pts.Count)
        {
            if (Blocked(pts[anchor], pts[probe]))
            {
                outPts.Add(pts[probe - 1]);
                anchor = probe - 1;
            }
            probe++;
        }
        outPts.Add(pts[pts.Count - 1]);
        return outPts;
    }

    bool Blocked(Vector3 a, Vector3 b)
    {
        Vector3 p = a + Vector3.up * 0.25f;
        Vector3 d = (b - a);
        float dist = d.magnitude;
        if (dist < 0.001f) return false;
        d /= dist;
        return Physics.SphereCast(p, grid.agentRadius * 0.9f, d, out _, dist, obstacleMask, QueryTriggerInteraction.Ignore);
    }

    // --- Helpers ------------------------------------------------------------

    bool WorldInside(Vector3 world)
    {
        return world.x >= grid.origin.x && world.x <= grid.origin.x + grid.size.x &&
               world.z >= grid.origin.z && world.z <= grid.origin.z + grid.size.y;
    }

    (int ix, int iy) IndexFromWorld(Vector3 world)
    {
        int ix = Mathf.RoundToInt((world.x - grid.origin.x) / grid.CellSize);
        int iy = Mathf.RoundToInt((world.z - grid.origin.z) / grid.CellSize);
        return (ix, iy);
    }

    (int, int) Key(GridBaker.Node n) => (n.x, n.y);
    GridBaker.Node Get((int, int) k) => grid.NodeFromWorld(grid.IndexToWorld(k.Item1, k.Item2));

    struct NodeRec
    {
        public GridBaker.Node node;
        public float f;
        public NodeRec(GridBaker.Node n, float f) { node = n; this.f = f; }
    }

    // Tiny binary min-heap for A*
    class MinHeap<T> where T : struct
    {
        readonly List<T> data;
        readonly System.Comparison<T> cmp;
        public int Count => data.Count;

        public MinHeap(int cap = 32, System.Comparison<T> cmp = null)
        {
            data = new List<T>(cap);
            this.cmp = cmp ?? DefaultCmp;
        }

        static int DefaultCmp(T a, T b)
        {
            var fa = (float)a.GetType().GetField("f").GetValue(a);
            var fb = (float)b.GetType().GetField("f").GetValue(b);
            return fa.CompareTo(fb);
        }

        public void Push(T v)
        {
            data.Add(v);
            SiftUp(Count - 1);
        }

        public T Pop()
        {
            var root = data[0];
            int last = Count - 1;
            data[0] = data[last];
            data.RemoveAt(last);
            if (Count > 0) SiftDown(0);
            return root;
        }

        void SiftUp(int i)
        {
            while (i > 0)
            {
                int p = (i - 1) >> 1;
                if (cmp(data[i], data[p]) >= 0) break;
                (data[i], data[p]) = (data[p], data[i]);
                i = p;
            }
        }

        void SiftDown(int i)
        {
            int n = Count;
            while (true)
            {
                int l = i * 2 + 1, r = l + 1, s = i;
                if (l < n && cmp(data[l], data[s]) < 0) s = l;
                if (r < n && cmp(data[r], data[s]) < 0) s = r;
                if (s == i) break;
                (data[i], data[s]) = (data[s], data[i]);
                i = s;
            }
        }
    }
}
