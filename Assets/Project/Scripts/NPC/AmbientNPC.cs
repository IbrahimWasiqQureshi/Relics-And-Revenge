using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// =====================================================================
// AmbientNPC  =  NPCs that stand in place (talking in groups)
//
// Same hit rules as walking civilians (NPCController):
//   hit  -> blood + impact, hit reaction (stunned a moment), small push,
//           then runs away from the attacker; its group panics and runs too
//   'hitsToDie' hits -> death animation, collider off, removed later
// Animator needs: Hit / Death triggers, Speed float, a Run state
// (added by Tools > Relics > Set Up Talking NPCs).
// =====================================================================

[RequireComponent(typeof(Animator))]
public class AmbientNPC : MonoBehaviour
{
    [SerializeField] private int hitsToDie = 2;
    [SerializeField] private float hitStunTime = 0.75f;
    [SerializeField] private float hitCooldown = 0.25f;
    [SerializeField] private float fleeDistance = 18f;
    [SerializeField] private float runSpeed = 4f;
    [SerializeField] private float destroyDelay = 15f;

    private Animator animator;
    private NavMeshAgent agent;
    private int hitCount;
    private float lastHit = -10f;
    private float stunnedUntil;
    private bool fleeing, dead;
    private Transform threat;

    private static readonly int SpeedHash = Animator.StringToHash("Speed");

    public bool IsDead() { return dead; }

    private void Awake()
    {
        animator = GetComponent<Animator>();
        animator.applyRootMotion = false;
        agent = GetComponent<NavMeshAgent>();
        if (agent != null) agent.enabled = false;   // stands still until it has to run
    }

    private void Update()
    {
        if (dead || !fleeing) return;
        if (agent != null && agent.enabled)
            animator.SetFloat(SpeedHash, agent.velocity.magnitude > 0.3f ? 2f : 0f, 0.08f, Time.deltaTime);
        if (Time.time < stunnedUntil) return;

        if (agent != null && agent.enabled && agent.isOnNavMesh)
        {
            if (agent.isStopped || (!agent.pathPending && !agent.hasPath)) Flee();
            else if (!agent.pathPending && agent.remainingDistance < 0.5f) { fleeing = false; agent.ResetPath(); animator.SetFloat(SpeedHash, 0f); }
        }
    }

    public void ReceiveHit(Transform attacker, bool byPlayer)
    {
        if (dead || Time.time - lastHit < hitCooldown) return;
        lastHit = Time.time;
        hitCount++;
        threat = attacker;

        if (hitCount >= hitsToDie) { Die(); return; }

        if (attacker != null)
        {
            Vector3 to = attacker.position - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(to);
        }
        stunnedUntil = Time.time + hitStunTime;
        StartRunning(true);
        animator.ResetTrigger("Hit");
        animator.SetTrigger("Hit");

        // the people around it panic too
        if (transform.parent != null)
            foreach (AmbientNPC other in transform.parent.GetComponentsInChildren<AmbientNPC>())
                if (other != this) other.Panic(attacker);
    }

    /// Someone next to it was attacked: run.
    public void Panic(Transform from)
    {
        if (dead || fleeing) return;
        threat = from;
        stunnedUntil = Time.time + Random.Range(0.1f, 0.4f);
        StartRunning(false);
    }

    private void StartRunning(bool stopNow)
    {
        fleeing = true;
        if (agent == null) agent = gameObject.AddComponent<NavMeshAgent>();
        if (!agent.enabled)
        {
            NavMeshHit h;
            if (NavMesh.SamplePosition(transform.position, out h, 2f, NavMesh.AllAreas)) { agent.enabled = true; agent.Warp(h.position); }
        }
        if (!agent.enabled || !agent.isOnNavMesh) return;
        agent.speed = runSpeed;
        agent.angularSpeed = 540f;
        agent.acceleration = 16f;
        float s = Mathf.Max(0.0001f, transform.lossyScale.y);   // agent size is in local units
        agent.radius = 0.3f / s;
        agent.height = 1.8f / s;
        agent.baseOffset = 0f;
        if (stopNow) { agent.isStopped = true; agent.ResetPath(); agent.velocity = Vector3.zero; }
    }

    private void Flee()
    {
        Vector3 away = threat != null ? transform.position - threat.position : -transform.forward;
        away.y = 0f;
        if (away.sqrMagnitude < 0.01f) away = -transform.forward;
        away.Normalize();

        // try straight away, then angled away
        float[] angles = { 0f, 35f, -35f, 70f, -70f, 110f, -110f };
        foreach (float a in angles)
        {
            Vector3 p = transform.position + Quaternion.Euler(0f, a, 0f) * away * fleeDistance;
            NavMeshHit h;
            if (!NavMesh.SamplePosition(p, out h, 4f, NavMesh.AllAreas)) continue;
            NavMeshPath path = new NavMeshPath();
            if (!agent.CalculatePath(h.position, path) || path.status != NavMeshPathStatus.PathComplete) continue;
            agent.isStopped = false;
            agent.SetPath(path);
            return;
        }
        fleeing = false;   // nowhere to go: stays put
    }

    private void Die()
    {
        dead = true;
        fleeing = false;
        if (agent != null) { if (agent.enabled && agent.isOnNavMesh) agent.ResetPath(); agent.enabled = false; }
        foreach (Collider c in GetComponents<Collider>()) c.enabled = false;
        animator.SetFloat(SpeedHash, 0f);
        animator.ResetTrigger("Hit");
        animator.SetTrigger("Death");
        if (transform.parent != null)
            foreach (AmbientNPC other in transform.parent.GetComponentsInChildren<AmbientNPC>())
                if (other != this) other.Panic(threat);
        Destroy(gameObject, destroyDelay);
    }
}
