using UnityEngine;

// =====================================================================
// ArrowProjectile  =  one flying arrow
//
//   - flies on a real arc (speed + gravity), pointing where it goes
//   - leaves a thin pale streak behind it (like Ghost of Tsushima), so
//     arrows that miss you are easy to see flying past
//   - checks the path it travelled every frame (never passes through)
//   - hits the player: PlayerHealth.TakeDamage (blocking / dodging work
//     as for any hit), blood, the arrow sticks in the body for a while
//   - blocked by the shield: breaks with sparks
//   - hits the world: sticks in it and fades away later
// =====================================================================

public class ArrowProjectile : MonoBehaviour
{
    public float gravity = 4.5f;
    public float radius = 0.06f;
    public float maxLifetime = 6f;
    public float stuckLifetime = 8f;
    public GameObject bloodPrefab;

    private Vector3 velocity;
    private int damage;
    private Transform owner;
    private bool flying;
    private float born;
    private TrailRenderer trail;
    private LayerMask mask = ~0;
    private Transform bodyBone;          // body part the arrow went into
    private bool guarded;                // stopped by the player's guard
    private bool deflected;              // bounced off the guard, tumbling to the ground
    private Vector3 spin;

    /// Fire the arrow from its current position.
    public void Launch(Vector3 vel, int dmg, Transform shooter)
    {
        velocity = vel;
        damage = dmg;
        owner = shooter;
        flying = true;
        born = Time.time;
        transform.rotation = Quaternion.LookRotation(vel.normalized);
        trail = GetComponentInChildren<TrailRenderer>();
        if (trail != null) { trail.Clear(); trail.emitting = true; }
    }

    /// Velocity that lands at 'target' from 'from' with this speed (low arc). Falls back to a straight shot.
    public static Vector3 SolveVelocity(Vector3 from, Vector3 target, float speed, float gravity)
    {
        Vector3 d = target - from;
        Vector3 flat = new Vector3(d.x, 0f, d.z);
        float x = flat.magnitude;
        float y = d.y;
        float v2 = speed * speed;
        float disc = v2 * v2 - gravity * (gravity * x * x + 2f * y * v2);
        if (x < 0.01f || disc < 0f) return d.normalized * speed;
        float angle = Mathf.Atan((v2 - Mathf.Sqrt(disc)) / (gravity * x));   // the flatter of the two arcs
        Vector3 dir = flat.normalized;
        return dir * Mathf.Cos(angle) * speed + Vector3.up * Mathf.Sin(angle) * speed;
    }

    private void Update()
    {
        if (!flying) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        Vector3 start = transform.position;
        velocity += Vector3.down * gravity * dt;
        Vector3 end = start + velocity * dt;
        Vector3 step = end - start;

        RaycastHit[] hits = Physics.SphereCastAll(start, radius, step.normalized, step.magnitude, mask, QueryTriggerInteraction.Collide);
        RaycastHit best = new RaycastHit();
        bool found = false;
        foreach (RaycastHit h in hits)
        {
            if (h.collider == null) continue;
            if (owner != null && h.collider.transform.IsChildOf(owner)) continue;   // the archer himself
            if (h.collider.isTrigger && !IsPlayerPart(h.collider)) continue;        // triggers don't stop arrows (except the player's shield)
            if (h.collider.GetComponentInParent<ArrowProjectile>() != null) continue;
            if (IsPlayerPart(h.collider))
            {
                if (deflected) continue;
                PlayerHealth guardPh = h.collider.GetComponentInParent<PlayerHealth>();
                if (guardPh != null && guardPh.IsDodgingNow) continue;          // dodge: flies through
                if (guardPh != null && guardPh.CanBlockProjectile(step))
                {
                    // holding block towards it: it meets the shield / sword
                    Vector3 g = ShieldBlock.Instance != null ? ShieldBlock.Instance.GuardPoint : h.collider.bounds.center;
                    float along = Mathf.Max(0f, Vector3.Dot(g - start, step.normalized));
                    Vector3 gp = start + step.normalized * along;
                    if (!found || along < best.distance) { best = h; best.point = gp; best.distance = along; bodyBone = null; guarded = true; found = true; }
                    continue;
                }
                // the player's capsule is bigger than his body: only a real hit on a body part counts,
                // otherwise the arrow flies on past him
                Vector3 entry; Transform bone;
                if (!HitsBody(h.collider.transform.root, start, step, out entry, out bone)) continue;
                float d = Vector3.Dot(entry - start, step.normalized);
                if (!found || d < best.distance) { best = h; best.point = entry; best.distance = Mathf.Max(0f, d); bodyBone = bone; guarded = false; found = true; }
                continue;
            }
            if (!found || h.distance < best.distance) { best = h; found = true; bodyBone = null; guarded = false; }
        }

        if (found)
        {
            Vector3 point = best.point == Vector3.zero ? start : best.point;
            transform.position = point;
            Impact(best.collider, point, best.normal);
            return;
        }

        transform.position = end;
        if (deflected) transform.Rotate(spin * dt, Space.World);
        else if (velocity.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(velocity.normalized);
        if (Time.time - born > maxLifetime) Destroy(gameObject);
    }

    // bounce off the guard: loses most of its speed, flips up and tumbles to the ground
    private void Deflect(Vector3 normal)
    {
        Vector3 back = -velocity.normalized;
        Vector3 side = Vector3.Cross(Vector3.up, back).normalized * Random.Range(-1f, 1f);
        velocity = (back * Random.Range(2f, 4f) + side * 2f + Vector3.up * Random.Range(3f, 5f));
        gravity = 9.81f;
        spin = new Vector3(Random.Range(-1f, 1f), Random.Range(-1f, 1f), Random.Range(-1f, 1f)).normalized * Random.Range(720f, 1400f);
        deflected = true;
        guarded = false;
        flying = true;
        born = Time.time;
        maxLifetime = 4f;
    }

    private static bool IsPlayerPart(Collider c)
    {
        return c.transform.root.CompareTag("Player");
    }

    private void Impact(Collider col, Vector3 point, Vector3 normal)
    {
        flying = false;
        if (trail != null) trail.emitting = false;

        PlayerHealth ph = col.GetComponentInParent<PlayerHealth>();
        if (deflected)
        {
            // tumbling arrow lands: lies there and disappears
            transform.SetParent(col.transform, true);
            Destroy(gameObject, 3f);
            return;
        }
        if (ph != null && guarded)
        {
            // exactly like a sword hitting the shield: block recoil, sparks, stamina, shake
            ph.BlockProjectile(point, velocity);
            Deflect(normal);
            return;
        }
        if (ph != null && !ph.IsDead())
        {
            int before = ph.CurrentHealth;
            ph.TakeDamage(damage);
            bool landed = ph.CurrentHealth < before;

            if (landed)
            {
                // blood, then the arrow stays in the body
                SpawnBlood(point, velocity);
                Transform bone = bodyBone != null ? bodyBone : ClosestBone(ph.transform, point);
                transform.position = point + velocity.normalized * 0.1f;     // head buried in the body
                transform.SetParent(bone != null ? bone : ph.transform, true);
                Destroy(gameObject, 4f);
            }
            else
            {
                // blocked or dodged: the arrow breaks / falls away
                BossVFX.Sparks(point, new Color(1f, 0.85f, 0.55f), 14, 4f);
                Destroy(gameObject);
            }
            return;
        }

        // something else that can be hurt (another enemy, an NPC) takes the hit too
        IDamageable dmg = col.GetComponentInParent<IDamageable>();
        if (dmg != null && (owner == null || !col.transform.IsChildOf(owner)))
        {
            dmg.TakeDamage(damage);
            SpawnBlood(point, velocity);
            transform.SetParent(col.transform, true);
            Destroy(gameObject, 4f);
            return;
        }

        // world: stick in it, a little dust
        transform.position = point - velocity.normalized * 0.05f + velocity.normalized * 0.18f;
        transform.SetParent(col.transform, true);
        BossVFX.Sparks(point, new Color(0.75f, 0.68f, 0.55f), 6, 2f);
        Destroy(gameObject, stuckLifetime);
    }

    private void SpawnBlood(Vector3 point, Vector3 vel)
    {
        GameObject blood = bloodPrefab;
        if (blood == null) return;
        GameObject fx = Instantiate(blood, point, Quaternion.LookRotation((vel.normalized + Vector3.up * 0.3f).normalized));
        Destroy(fx, 6f);
    }

    // ---- body parts as capsules between humanoid bones (radius in metres)
    private struct Part { public HumanBodyBones a, b; public float r; public Part(HumanBodyBones a, HumanBodyBones b, float r) { this.a = a; this.b = b; this.r = r; } }
    private static readonly Part[] Parts =
    {
        new Part(HumanBodyBones.Hips, HumanBodyBones.Spine, 0.16f),
        new Part(HumanBodyBones.Spine, HumanBodyBones.Chest, 0.16f),
        new Part(HumanBodyBones.Chest, HumanBodyBones.Neck, 0.17f),
        new Part(HumanBodyBones.Neck, HumanBodyBones.Head, 0.07f),
        new Part(HumanBodyBones.Head, HumanBodyBones.Head, 0.12f),
        new Part(HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, 0.095f),
        new Part(HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, 0.095f),
        new Part(HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, 0.07f),
        new Part(HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, 0.07f),
        new Part(HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, 0.065f),
        new Part(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, 0.065f),
        new Part(HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, 0.055f),
        new Part(HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, 0.055f),
    };

    /// Does the line start -> start+step (extended through the body) go through a body part?
    /// entry = where it enters the body surface, bone = the bone that part hangs on.
    private static bool HitsBody(Transform root, Vector3 start, Vector3 step, out Vector3 entry, out Transform bone)
    {
        entry = Vector3.zero; bone = null;
        Animator an = root.GetComponentInChildren<Animator>();
        if (an == null || !an.isHuman) { entry = start; bone = root; return true; }

        Vector3 dir = step.normalized;
        // walk from the start of this frame's step a little past the body (capsule can be hit before the body)
        float len = step.magnitude + 1.2f;
        const float stepLen = 0.02f;
        for (float s = 0f; s <= len; s += stepLen)
        {
            Vector3 q = start + dir * s;
            foreach (Part part in Parts)
            {
                Transform ta = an.GetBoneTransform(part.a);
                Transform tb = an.GetBoneTransform(part.b);
                if (ta == null || tb == null) continue;
                Vector3 pa = ta.position, pb = tb.position;
                if (part.a == part.b) pa = pb = ta.position + root.up * 0.09f;   // head: sphere a bit above the head bone
                if (DistToSegment(q, pa, pb) <= part.r)
                {
                    entry = q;
                    bone = ta;
                    return true;
                }
            }
        }
        return false;
    }

    private static float DistToSegment(Vector3 p, Vector3 a, Vector3 b)
    {
        Vector3 ab = b - a;
        float l2 = ab.sqrMagnitude;
        if (l2 < 1e-6f) return Vector3.Distance(p, a);
        float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / l2);
        return Vector3.Distance(p, a + ab * t);
    }

    private static Transform ClosestBone(Transform root, Vector3 point)
    {
        Animator an = root.GetComponentInChildren<Animator>();
        if (an == null || !an.isHuman) return null;
        HumanBodyBones[] bones = { HumanBodyBones.Chest, HumanBodyBones.Spine, HumanBodyBones.Hips, HumanBodyBones.Head,
                                   HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm, HumanBodyBones.LeftUpperLeg, HumanBodyBones.RightUpperLeg };
        Transform best = null;
        float bestD = float.MaxValue;
        foreach (HumanBodyBones b in bones)
        {
            Transform t = an.GetBoneTransform(b);
            if (t == null) continue;
            float d = (t.position - point).sqrMagnitude;
            if (d < bestD) { bestD = d; best = t; }
        }
        return best;
    }
}
