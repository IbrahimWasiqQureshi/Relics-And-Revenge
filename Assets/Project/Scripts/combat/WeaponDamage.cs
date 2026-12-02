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
        if (hitbox == null) hitbox = GetComponent<Collider>();
        if (other == null || other == hitbox) return;
        if (other.transform.IsChildOf(transform.root)) return;          // our own body
        // the target itself, or an untagged solid body part of it (not its weapon / shield / feet triggers)
        bool part = !other.isTrigger && other.CompareTag("Untagged") && other.transform.root.CompareTag(targetTag);
        // civilians (NPCController) can be hit by the player's weapons too
        NPCController npc = null;
        if (transform.root.CompareTag("Player") && !other.isTrigger)
            npc = other.GetComponentInParent<NPCController>();
        if (npc != null && npc.IsDead()) return;
        AmbientNPC ambient = null;
        if (npc == null && transform.root.CompareTag("Player") && !other.isTrigger)
            ambient = other.GetComponentInParent<AmbientNPC>();
        if (ambient != null && ambient.IsDead()) return;

        IDamageable damageable = null;
        if (npc == null && ambient == null)
        {
            if (!other.CompareTag(targetTag) && !part) return;
            damageable = other.GetComponentInParent<IDamageable>();
            if (damageable == null) return;
        }
        Component target = npc != null ? (Component)npc : ambient != null ? (Component)ambient : damageable as Component;
        if (target == null) return;

        if (fromSweep) touchingNow.Add(target);
        if (touching.Contains(target)) return;                           // still inside from this hit
        float last;
        if (lastHit.TryGetValue(target, out last) && Time.time - last < rehitDelay) { touching.Add(target); return; }

        touching.Add(target);
        lastHit[target] = Time.time;

        // 1) damage
        if (npc != null) npc.ReceiveHit(transform.root, true);
        else if (ambient != null) ambient.ReceiveHit(transform.root, true);
        else damageable.TakeDamage(Mathf.RoundToInt(damage * DamageMultiplier));

        // 2) effects (looked up again in case this object woke up late)
        if (blood == null) blood = GetComponent<SwordBloodEffect>();
        if (feedback == null) feedback = GetComponent<SwordHitFeedback>();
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

    // Where the blade meets the BODY (never the top of the head / above it):
    // closest point between the blade and the enemy's spine (hips -> neck),
    // pushed out to the body surface on the blade's side.
    private Vector3 ContactPoint(Collider other)
    {
        // blade as a segment along the hitbox's longest axis
        Vector3 b0, b1;
        BoxCollider box = hitbox as BoxCollider;
        if (box != null)
        {
            Vector3 size = Vector3.Scale(box.size, transform.lossyScale);
            Vector3 axis = size.x >= size.y && size.x >= size.z ? transform.right * size.x
                         : size.y >= size.z ? transform.up * size.y : transform.forward * size.z;
            Vector3 c = transform.TransformPoint(box.center);
            b0 = c - axis * 0.5f; b1 = c + axis * 0.5f;
        }
        else
        {
            Vector3 c = hitbox != null ? hitbox.bounds.center : transform.position;
            b0 = b1 = c;
        }

        // body axis of the target
        Transform root = other.transform.root;
        Animator an = other.GetComponentInParent<Animator>();
        Vector3 s0, s1;
        float radius = 0.18f;
        if (an != null && an.isHuman && an.GetBoneTransform(HumanBodyBones.Hips) != null)
        {
            Transform hips = an.GetBoneTransform(HumanBodyBones.Hips);
            Transform neck = an.GetBoneTransform(HumanBodyBones.Neck);
            if (neck == null) neck = an.GetBoneTransform(HumanBodyBones.Chest);
            s0 = hips.position - Vector3.up * 0.15f;
            s1 = neck != null ? neck.position : hips.position + Vector3.up * 0.5f;
        }
        else
        {
            Bounds bb = other.bounds;
            s0 = new Vector3(bb.center.x, bb.min.y + bb.size.y * 0.35f, bb.center.z);
            s1 = new Vector3(bb.center.x, bb.min.y + bb.size.y * 0.8f, bb.center.z);
            radius = Mathf.Min(bb.extents.x, bb.extents.z) * 0.8f;
        }

        Vector3 onBlade, onBody;
        ClosestPointsOnSegments(b0, b1, s0, s1, out onBlade, out onBody);
        Vector3 outward = onBlade - onBody;
        outward.y = 0f;
        if (outward.sqrMagnitude < 0.0001f) outward = transform.root.position - onBody;
        outward.y = 0f;
        return onBody + outward.normalized * radius;
    }

    private static void ClosestPointsOnSegments(Vector3 p1, Vector3 q1, Vector3 p2, Vector3 q2, out Vector3 c1, out Vector3 c2)
    {
        Vector3 d1 = q1 - p1, d2 = q2 - p2, r = p1 - p2;
        float a = Vector3.Dot(d1, d1), e = Vector3.Dot(d2, d2), f = Vector3.Dot(d2, r);
        float s, t;
        if (a <= 1e-6f && e <= 1e-6f) { c1 = p1; c2 = p2; return; }
        if (a <= 1e-6f) { s = 0f; t = Mathf.Clamp01(f / e); }
        else
        {
            float c = Vector3.Dot(d1, r);
            if (e <= 1e-6f) { t = 0f; s = Mathf.Clamp01(-c / a); }
            else
            {
                float b = Vector3.Dot(d1, d2), denom = a * e - b * b;
                s = denom > 1e-6f ? Mathf.Clamp01((b * f - c * e) / denom) : 0f;
                t = (b * s + f) / e;
                if (t < 0f) { t = 0f; s = Mathf.Clamp01(-c / a); }
                else if (t > 1f) { t = 1f; s = Mathf.Clamp01((b - c) / a); }
            }
        }
        c1 = p1 + d1 * s;
        c2 = p2 + d2 * t;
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
