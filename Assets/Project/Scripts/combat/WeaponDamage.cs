using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// =====================================================================
// WeaponDamage  =  every hit of a weapon goes through here
//
// Hits are found two ways, so fast swings never pass through a body:
//   - the trigger collider touching the target (OnTriggerEnter)
//   - a sweep each frame from where the blade was to where it is now
// A target is hit once each time the blade enters it (a combo can hit
// again after the blade has left it). Every hit:
//   damage  ->  blood + impact effect + hit stop + shake  ->  small push back
// (SwordBloodEffect / SwordHitFeedback on the same object do the effects.)
// =====================================================================

public class WeaponDamage : MonoBehaviour
{
    [SerializeField] private int damage = 20;
    [SerializeField] private string targetTag = "Enemy";

    [Header("Hit detection")]
    [Tooltip("Sweep the blade between frames so fast swings can't skip a target.")]
    [SerializeField] private bool sweep = true;
    [Tooltip("Same target can't be hit again sooner than this (s).")]
    [SerializeField] private float rehitDelay = 0.3f;

    [Header("Push back on hit (metres)")]
    [SerializeField] private float knockback = 0.45f;

    /// Set by PlayerController for each swing (1 = light attack, e.g. 1.75 = heavy attack).
    public float DamageMultiplier { get; set; } = 1f;

    public int BaseDamage { get { return damage; } }

    private Collider hitbox;
    private SwordBloodEffect blood;
    private SwordHitFeedback feedback;
    private bool wasEnabled;
    private bool hasLast;
    private Vector3 lastPos;
    private Quaternion lastRot;
    private readonly HashSet<Component> touching = new HashSet<Component>();
    private readonly HashSet<Component> touchingNow = new HashSet<Component>();
    private readonly Dictionary<Component, float> lastHit = new Dictionary<Component, float>();
    private readonly Collider[] buffer = new Collider[24];

    private void Awake()
    {
        hitbox = GetComponent<Collider>();
        blood = GetComponent<SwordBloodEffect>();
        feedback = GetComponent<SwordHitFeedback>();
    }

    private void OnTriggerEnter(Collider other)
    {
        TryHit(other, false);
    }

    // sweep from the last frame's blade to this frame's blade
    private void FixedUpdate() { Scan(); }
    private void LateUpdate() { Scan(); }

    private void Scan()
    {
        bool on = hitbox != null && hitbox.enabled && hitbox.gameObject.activeInHierarchy;
        if (!on)
        {
            wasEnabled = false;
            hasLast = false;
            touching.Clear();
            return;
        }
        if (!wasEnabled) { touching.Clear(); wasEnabled = true; }

        BoxCollider box = hitbox as BoxCollider;
        if (!sweep || box == null) { hasLast = false; return; }

        Vector3 half = Vector3.Scale(box.size, transform.lossyScale) * 0.5f;
        Vector3 pos = transform.TransformPoint(box.center);
        Quaternion rot = transform.rotation;

        touchingNow.Clear();
        int steps = 1;
        if (hasLast)
        {
            float moved = Mathf.Max(Vector3.Distance(lastPos, pos), Quaternion.Angle(lastRot, rot) / 180f * half.magnitude * 2f);
            steps = Mathf.Clamp(Mathf.CeilToInt(moved / 0.12f), 1, 12);
        }
        for (int s = 1; s <= steps; s++)
        {
            float k = (float)s / steps;
            Vector3 p = hasLast ? Vector3.Lerp(lastPos, pos, k) : pos;
            Quaternion r = hasLast ? Quaternion.Slerp(lastRot, rot, k) : rot;
            int n = Physics.OverlapBoxNonAlloc(p, half, buffer, r, ~0, QueryTriggerInteraction.Collide);
            for (int i = 0; i < n; i++) TryHit(buffer[i], true);
        }

        // the blade left these targets: they can be hit again by the next swing of a combo
        touching.IntersectWith(touchingNow);
        lastPos = pos;
        lastRot = rot;
        hasLast = true;
    }

    private void TryHit(Collider other, bool fromSweep)
    {
        if (other == null || other == hitbox) return;
        if (other.transform.IsChildOf(transform.root)) return;          // our own body
        // the target itself, or an untagged solid body part of it (not its weapon / shield / feet triggers)
        bool part = !other.isTrigger && other.CompareTag("Untagged") && other.transform.root.CompareTag(targetTag);
        if (!other.CompareTag(targetTag) && !part) return;

        IDamageable damageable = other.GetComponentInParent<IDamageable>();
        if (damageable == null) return;
        Component target = damageable as Component;
        if (target == null) return;

        if (fromSweep) touchingNow.Add(target);
        if (touching.Contains(target)) return;                           // still inside from this hit
        float last;
        if (lastHit.TryGetValue(target, out last) && Time.time - last < rehitDelay) { touching.Add(target); return; }

        touching.Add(target);
        lastHit[target] = Time.time;

        // 1) damage
        damageable.TakeDamage(Mathf.RoundToInt(damage * DamageMultiplier));

        // 2) effects
        Vector3 point = ContactPoint(other);
        if (blood != null) blood.SpawnAt(target.transform, point);
        if (feedback != null) feedback.OnHit(target.gameObject, point, transform.root.position, DamageMultiplier > 1.01f);

        // 3) push back
        Vector3 dir = target.transform.position - transform.root.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f) dir = transform.root.forward;
        float push = knockback * (DamageMultiplier > 1.01f ? 1.6f : 1f);
        LordCommanderBoss boss = target.GetComponent<LordCommanderBoss>();
        if (boss != null) boss.Push(dir.normalized, push);
        else HitPush.Apply(target.gameObject, dir.normalized, push);
    }

    private Vector3 ContactPoint(Collider other)
    {
        Vector3 c = hitbox != null ? hitbox.bounds.center : transform.position;
        MeshCollider mesh = other as MeshCollider;
        bool unsupported = other is CharacterController || (mesh != null && !mesh.convex);
        Vector3 onTarget = unsupported ? other.bounds.ClosestPoint(c) : other.ClosestPoint(c);
        return Vector3.Lerp(onTarget, c, 0.25f);
    }
}

/// Small slide back for enemies that are hit (NavMesh agents or plain objects).
public class HitPush : MonoBehaviour
{
    private Vector3 velocity;
    private NavMeshAgent agent;

    public static void Apply(GameObject target, Vector3 dir, float distance)
    {
        if (target == null || distance <= 0f) return;
        HitPush p = target.GetComponent<HitPush>();
        if (p == null) p = target.AddComponent<HitPush>();
        p.agent = target.GetComponent<NavMeshAgent>();
        p.velocity = dir * distance * 8f;      // decays fast -> about 'distance' metres
    }

    private void Update()
    {
        if (velocity.sqrMagnitude < 0.0004f) { velocity = Vector3.zero; return; }
        Vector3 step = velocity * Time.deltaTime;
        if (agent != null && agent.enabled && agent.isOnNavMesh) agent.Move(step);
        else if (GetComponent<CharacterController>() == null) transform.position += step;
        velocity = Vector3.Lerp(velocity, Vector3.zero, 1f - Mathf.Exp(-8f * Time.deltaTime));
    }
}
