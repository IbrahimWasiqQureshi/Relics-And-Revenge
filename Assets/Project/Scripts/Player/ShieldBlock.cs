using UnityEngine;

public class ShieldBlock : MonoBehaviour
{
    public static bool IsBlocking = false;
    public static ShieldBlock Instance { get; private set; }

    [Header("Sparks")]
    [Tooltip("Particle system that gets cloned where the enemy weapon hits the shield.")]
    [SerializeField] private ParticleSystem sparks;
    [Tooltip("Size of the shield sparks. 1 = normal, 2 = twice as big, 0.5 = half the size.")]
    [SerializeField, Min(0.05f)] private float sparkSize = 1f;
    [Tooltip("Extra offset applied to the spark position (world space).")]
    [SerializeField] private Vector3 sparkOffset = Vector3.zero;
    [Tooltip("Fallback cleanup time for the spawned sparks.")]
    [SerializeField, Min(0.1f)] private float cleanupDelay = 3f;

    [Header("Impact (steel on the shield face)")]
    [Tooltip("Size of the impact sparks. 1 = a sword blow.")]
    [SerializeField, Min(0.1f)] private float impactScale = 1f;
    [Tooltip("Use the code-built hot-metal impact (true) or the original spark prefab (false, default).")]
    [SerializeField] private bool useSteelImpact = false;

    [Header("Targeting")]
    [SerializeField] private string enemyWeaponTag = "EnemyWeapon";

    private Collider shieldCollider;
    private Vector3 lastContactPoint;
    private bool hasContact;
    private Collider lastWeapon;
    private Vector3 lastAlong;
    private Bounds face;              // the visible shield, in this object's local space
    private bool hasFace;

    private PlayerController playerController;
    private PlayerHealth playerHealth;

    private void Awake()
    {
        Instance = this;
        shieldCollider = GetComponent<Collider>();
        playerController = GetComponentInParent<PlayerController>();
        playerHealth = GetComponentInParent<PlayerHealth>();
        FindFace();
    }

    private void OnEnable()
    {
        Instance = this;
    }

    // The shield collider is only on while the player holds block
    private void Update()
    {
        bool blocking = playerController != null && playerController.isBlocking;

        if (shieldCollider != null && shieldCollider.enabled != blocking)
        {
            shieldCollider.enabled = blocking;

            if (!blocking)
                IsBlocking = false;
        }
    }

    private void OnDisable()
    {
        if (Instance == this) Instance = null;
        IsBlocking = false;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag(enemyWeaponTag)) return;

        IsBlocking = true;
        UpdateContact(other);

        Debug.Log("BLOCKED");

        // Recoil animation, sparks and invincible time
        if (playerController != null && playerController.isBlocking && playerHealth != null)
            playerHealth.OnBlockedHit();

        // Sword blowback on the enemy
        if (playerController != null && playerController.isBlocking)
            EnemyBlockReaction.Play(other);
    }

    private void OnTriggerStay(Collider other)
    {
        if (!other.CompareTag(enemyWeaponTag)) return;

        UpdateContact(other);
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.CompareTag(enemyWeaponTag))
        {
            IsBlocking = false;
        }
    }

    // Where a projectile (arrow) hit the guard: the sparks go there
    public void SetContactPoint(Vector3 point)
    {
        SetContactPoint(point, Vector3.zero);
    }

    /// A projectile hit the guard at 'point' flying along 'dir': the impact goes on the shield face.
    public void SetContactPoint(Vector3 point, Vector3 dir)
    {
        lastWeapon = null;
        lastAlong = dir;
        lastContactPoint = OnFace(point, point - dir.normalized);
        hasContact = true;
    }

    /// Centre of the shield (where arrows are stopped when blocking)
    public Vector3 GuardPoint
    {
        get { return shieldCollider != null ? shieldCollider.bounds.center : transform.position; }
    }

    // Called by PlayerHealth when an attack was actually blocked
    public void PlayBlockSparks()
    {
        if (useSteelImpact)
        {
            Vector3 p, n, along;
            ComputeImpact(out p, out n, out along);
            ShieldImpactFX.Spawn(p + sparkOffset, n, along, impactScale);
            return;
        }
        if (sparks == null) return;

        Vector3 cp, cn, ca;
        ComputeImpact(out cp, out cn, out ca);
        Vector3 point = cp + sparkOffset;

        ParticleSystem fx = Instantiate(sparks, point, Quaternion.identity);
        fx.gameObject.SetActive(true);

        ApplySparkSize(fx);

        ParticleSystem.MainModule main = fx.main;
        main.stopAction = ParticleSystemStopAction.Destroy;

        fx.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        fx.Play(true);

        Destroy(fx.gameObject, cleanupDelay);
    }

    // Makes the spawned sparks bigger or smaller, whatever scaling mode their particle systems use
    private void ApplySparkSize(ParticleSystem fx)
    {
        if (Mathf.Approximately(sparkSize, 1f))
            return;

        fx.transform.localScale *= sparkSize;

        foreach (ParticleSystem ps in fx.GetComponentsInChildren<ParticleSystem>(true))
        {
            ParticleSystem.MainModule main = ps.main;

            if (main.scalingMode == ParticleSystemScalingMode.Shape)
            {
                main.startSizeMultiplier *= sparkSize;
            }
            else if (main.scalingMode == ParticleSystemScalingMode.Local && ps.transform != fx.transform)
            {
                ps.transform.localScale *= sparkSize;
            }
        }
    }

    // ---------------------------------------------------------------
    // where steel meets the visible shield
    // ---------------------------------------------------------------
    private void FindFace()
    {
        MeshFilter mf = GetComponent<MeshFilter>();
        if (mf != null && mf.sharedMesh != null) { face = mf.sharedMesh.bounds; hasFace = true; return; }
        // a shield model under / next to this object
        foreach (Renderer r in transform.parent != null ? transform.parent.GetComponentsInChildren<Renderer>() : GetComponentsInChildren<Renderer>())
        {
            if (r.name.ToLower().Contains("shield") || r.transform.IsChildOf(transform))
            {
                Bounds wb = r.bounds;
                face = new Bounds(transform.InverseTransformPoint(wb.center), Vector3.zero);
                Vector3 e = wb.extents;
                for (int i = 0; i < 8; i++)
                    face.Encapsulate(transform.InverseTransformPoint(wb.center + new Vector3((i & 1) == 0 ? -e.x : e.x, (i & 2) == 0 ? -e.y : e.y, (i & 4) == 0 ? -e.z : e.z)));
                hasFace = true;
                return;
            }
        }
        BoxCollider bc = shieldCollider as BoxCollider;
        if (bc != null) { face = new Bounds(bc.center, Vector3.Scale(bc.size, new Vector3(0.55f, 0.55f, 1f))); hasFace = true; }
    }

    private int ThinAxis()
    {
        Vector3 s = face.size;
        return s.x <= s.y && s.x <= s.z ? 0 : s.y <= s.z ? 1 : 2;
    }

    /// Closest point on the shield's front face (the side facing 'from') to 'p'.
    private Vector3 OnFace(Vector3 p, Vector3 from)
    {
        if (!hasFace) return p;
        int thin = ThinAxis();
        Vector3 lp = transform.InverseTransformPoint(p);
        Vector3 lf = transform.InverseTransformPoint(from);
        Vector3 c = face.center, e = face.extents;
        // inside the outline (an ellipse fits round / kite shields better than a box)
        int a0 = thin == 0 ? 1 : 0, a1 = thin == 2 ? 1 : 2;
        Vector2 q = new Vector2((lp[a0] - c[a0]) / Mathf.Max(0.001f, e[a0]), (lp[a1] - c[a1]) / Mathf.Max(0.001f, e[a1]));
        if (q.magnitude > 0.9f) q = q.normalized * 0.9f;
        lp[a0] = c[a0] + q.x * e[a0];
        lp[a1] = c[a1] + q.y * e[a1];
        // on the outer surface, on the attacker's side
        float side = Mathf.Sign(lf[thin] - c[thin]);
        if (side == 0f) side = 1f;
        lp[thin] = c[thin] + side * e[thin];
        return transform.TransformPoint(lp);
    }

    private Vector3 FaceNormal(Vector3 from)
    {
        int thin = ThinAxis();
        Vector3 axis = thin == 0 ? transform.right : thin == 1 ? transform.up : transform.forward;
        Vector3 c = transform.TransformPoint(face.center);
        return Vector3.Dot(from - c, axis) >= 0f ? axis : -axis;
    }

    private void ComputeImpact(out Vector3 point, out Vector3 normal, out Vector3 along)
    {
        Vector3 centre = hasFace ? transform.TransformPoint(face.center) : transform.position;
        Vector3 from = centre + (playerController != null ? playerController.transform.forward : transform.forward);
        along = lastAlong;
        point = hasContact ? lastContactPoint : centre;

        BoxCollider blade = lastWeapon as BoxCollider;
        if (blade != null && hasFace)
        {
            // blade = segment along its longest axis; take the blade point nearest the shield
            Transform bt = blade.transform;
            Vector3 size = Vector3.Scale(blade.size, bt.lossyScale);
            Vector3 ax = size.x >= size.y && size.x >= size.z ? bt.right * size.x : size.y >= size.z ? bt.up * size.y : bt.forward * size.z;
            Vector3 b0 = bt.TransformPoint(blade.center) - ax * 0.5f;
            float best = float.MaxValue;
            Vector3 bestBlade = b0;
            for (int i = 0; i <= 12; i++)
            {
                Vector3 bp = b0 + ax * (i / 12f);
                float d = (OnFace(bp, bp) - bp).sqrMagnitude;
                if (d < best) { best = d; bestBlade = bp; }
            }
            from = blade.transform.root.position + Vector3.up * 1.2f;
            point = OnFace(bestBlade, from);
            along = ax;
        }
        else if (hasContact)
        {
            point = OnFace(point, from);
        }
        normal = FaceNormal(from);
        if (along.sqrMagnitude < 0.001f) along = Vector3.down;
    }

    private void UpdateContact(Collider other)
    {
        lastWeapon = other;
        if (shieldCollider == null) return;

        Vector3 onShield = Closest(shieldCollider, other.bounds.center);
        Vector3 onWeapon = Closest(other, onShield);
        lastContactPoint = (onShield + onWeapon) * 0.5f;
        hasContact = true;
    }

    private static Vector3 Closest(Collider c, Vector3 point)
    {
        // Collider.ClosestPoint is not supported on CharacterController / non-convex meshes
        MeshCollider mesh = c as MeshCollider;
        bool unsupported = c is CharacterController || (mesh != null && !mesh.convex);
        return unsupported ? c.bounds.ClosestPoint(point) : c.ClosestPoint(point);
    }
}
