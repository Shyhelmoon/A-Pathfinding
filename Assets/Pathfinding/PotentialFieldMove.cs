using System.Collections.Generic;
using UnityEngine;
using System.Linq;

public class PotentialFieldMove : Move
{
    public List<Vector3> waypoints = new();
    public float waypointArrive = 0.9f;

    // Attractive
    public float kAttract = 2.0f;

    // Obstacles
    public LayerMask obstacleMask;
    public float obstacleRadius = 5f;
    public float kRepulseObs = 2.0f;
    public int obstacleSamples = 12;

    // Agents
    public LayerMask agentMask;
    public float agentRadius = 3f;
    public float kRepulseAgent = 1.0f;

    // Motion
    public float maxSpeed = 6f;

    private Entity entity;
    private int idx = 0;
    private bool done = false;
    private readonly Collider[] buf = new Collider[16];

    public PotentialFieldMove(Entity e, IEnumerable<Vector3> wpts)
    : base(e, wpts != null ? (Vector3)wpts.First() : Vector3.zero)
{
    entity = e;
    waypoints = new List<Vector3>(wpts ?? new List<Vector3>());
}

    public override void Init()
    {
        done = waypoints == null || waypoints.Count == 0;
        idx = 0;

        if (line && waypoints != null && waypoints.Count > 0)
        {
            line.positionCount = waypoints.Count;
            for (int i = 0; i < waypoints.Count; i++) line.SetPosition(i, waypoints[i]);
            line.gameObject.SetActive(entity.isSelected);
        }
    }

    public override void Tick()
    {
        if (done) return;
        if (idx >= waypoints.Count) { done = true; return; }

        Vector3 p = entity.position;
        Vector3 g = waypoints[idx];
        Vector3 F = Vector3.zero;

        // Attractive
        Vector3 d = (g - p); d.y = 0f;
        F += kAttract * d;

        // Repulse agents
        F += RepulseAgents();

        // Repulse obstacles (radial sampling)
        F += RepulseObstacles();

        // Heading + speed
        F.y = 0f;
        Vector3 dir = F;
        if (dir.sqrMagnitude > 1f) dir.Normalize();

        entity.desiredHeading = HeadingFromDir(dir);
        entity.desiredSpeed = maxSpeed * Mathf.Clamp01(F.magnitude);

        // Waypoint advance
        if ((g - p).WithY(0f).magnitude < waypointArrive)
        {
            idx++;
            if (idx >= waypoints.Count)
            {
                done = true;
                entity.desiredSpeed = 0f;
                if (line) line.positionCount = 0;
            }
        }

        // optional PF debug vector
        if (potentialLine)
        {
            potentialLine.gameObject.SetActive(entity.isSelected);
            potentialLine.positionCount = 2;
            potentialLine.SetPosition(0, p);
            potentialLine.SetPosition(1, p + dir * 5f);
        }
    }

    public override void Stop()
    {
        if (line) line.positionCount = 0;
        if (potentialLine) potentialLine.positionCount = 0;
        entity.desiredSpeed = 0f;
    }

    public override bool IsDone() => done;

    Vector3 RepulseAgents()
    {
        Vector3 sum = Vector3.zero;
        int n = Physics.OverlapSphereNonAlloc(entity.position, agentRadius, buf, agentMask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var c = buf[i];
            if (!c || c.transform == entity.transform) continue;
            Vector3 d = (entity.position - c.transform.position); d.y = 0f;
            float dist = d.magnitude; if (dist < 0.0001f) continue;
            float mag = kRepulseAgent * (1f / dist - 1f / agentRadius) / (dist * dist);
            if (mag > 0f) sum += (d / dist) * mag;
        }
        return sum;
    }

    Vector3 RepulseObstacles()
    {
        if (obstacleRadius <= 0f || obstacleSamples <= 0) return Vector3.zero;
        Vector3 sum = Vector3.zero;
        Vector3 p = entity.position + Vector3.up * 0.25f;

        for (int i = 0; i < obstacleSamples; i++)
        {
            float ang = (Mathf.PI * 2f) * (i / (float)obstacleSamples);
            Vector3 dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
            if (Physics.SphereCast(p, 0.25f, dir, out var hit, obstacleRadius, obstacleMask, QueryTriggerInteraction.Ignore))
            {
                float d = Mathf.Max(0.05f, hit.distance);
                float mag = kRepulseObs * (1f / d - 1f / obstacleRadius) / (d * d);
                if (mag > 0f) sum += (-hit.normal).normalized * mag;
            }
        }
        return sum;
    }

    static float HeadingFromDir(Vector3 dir)
    {
        float rad = Mathf.Atan2(dir.x, dir.z);
        float deg = rad * Mathf.Rad2Deg;
        if (deg < 0f) deg += 360f;
        return deg;
    }
}

static class VecExt
{
    public static Vector3 WithY(this Vector3 v, float y) { v.y = y; return v; }
}
