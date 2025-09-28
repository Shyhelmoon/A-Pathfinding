//Computes forces of potential fields

using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class PotentialFieldAgent : MonoBehaviour
{
    [Header("Attractive")]
    public float kAttract = 2.0f;

    [Header("Repulsive: Obstacles")]
    public LayerMask obstacleMask;
    public float obstacleRadius = 5f;
    public float kRepulseObs = 2.0f;
    public int obstacleSamples = 12;

    [Header("Repulsive: Agents")]
    public LayerMask agentMask;
    public float agentRadius = 3f;
    public float kRepulseAgent = 1.0f;

    [Header("Motion")]
    public float maxSpeed = 6f;
    public float turnRateDeg = 720f;

    [Header("Integration")]
    public Vector3 currentGoal;     // set by your navigator (waypoint)
    public bool useGoal = true;

    CharacterController cc;
    readonly Collider[] _overlap = new Collider[16];

    void Awake()
    {
        cc = GetComponent<CharacterController>();
    }

    public void SetGoal(Vector3 g) { currentGoal = g; useGoal = true; }
    public void ClearGoal() { useGoal = false; }

    void FixedUpdate()
    {
        Vector3 F = Vector3.zero;

        if (useGoal)
        {
            Vector3 d = (currentGoal - transform.position);
            d.y = 0f;
            F += kAttract * d;
        }

        F += RepulseObstacles();
        F += RepulseAgents();

        // Cap and convert to velocity
        F.y = 0f;
        Vector3 desired = F;
        if (desired.sqrMagnitude > 1f) desired.Normalize();

        Vector3 vel = desired * maxSpeed;

        // Rotate toward motion
        if (desired.sqrMagnitude > 0.0001f)
        {
            var face = Quaternion.LookRotation(desired, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, face, turnRateDeg * Time.fixedDeltaTime);
        }

        // TODO: hook your boat motor here if you have one; else SimpleMove is fine for the assignment
        cc.SimpleMove(new Vector3(vel.x, 0f, vel.z));
    }

    Vector3 RepulseAgents()
    {
        Vector3 sum = Vector3.zero;
        int n = Physics.OverlapSphereNonAlloc(transform.position, agentRadius, _overlap, agentMask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var c = _overlap[i];
            if (!c || c.gameObject == gameObject) continue;
            Vector3 d = transform.position - c.transform.position;
            d.y = 0f;
            float dist = d.magnitude;
            if (dist < 0.0001f) continue;
            float mag = kRepulseAgent * (1f / dist - 1f / agentRadius) / (dist * dist);
            if (mag > 0f) sum += (d / dist) * mag;
        }
        return sum;
    }

    Vector3 RepulseObstacles()
    {
        if (obstacleRadius <= 0f || obstacleSamples <= 0) return Vector3.zero;

        Vector3 sum = Vector3.zero;
        Vector3 p = transform.position + Vector3.up * 0.25f;

        // Sample directions radially
        for (int i = 0; i < obstacleSamples; i++)
        {
            float ang = (Mathf.PI * 2f) * (i / (float)obstacleSamples);
            Vector3 dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
            if (Physics.SphereCast(p, 0.25f, dir, out var hit, obstacleRadius, obstacleMask, QueryTriggerInteraction.Ignore))
            {
                float d = Mathf.Max(0.05f, hit.distance);
                float mag = kRepulseObs * (1f / d - 1f / obstacleRadius) / (d * d);
                if (mag > 0f) sum += (-hit.normal).normalized * mag; // push away from surface
            }
        }
        return sum;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, agentRadius);
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, obstacleRadius);
    }
}
