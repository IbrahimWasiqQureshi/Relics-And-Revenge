using UnityEngine;

// =====================================================================
// PlayerClothSetup  =  makes a piece of clothing (tunic, skirt, cape)
// swing with Unity's built-in Cloth physics.
//
// Put it on the clothing object (the one with the SkinnedMeshRenderer,
// e.g. "Tunic"). It will:
//   - add / configure the Cloth component
//   - pin everything above "Pin Height" to the body (no movement)
//   - let the cloth below swing more and more toward the hem
//   - build invisible collision spheres on the hips and legs so the
//     cloth doesn't pass through the body
//   - calm the cloth during dodges and teleports so it never explodes
//
// Change values in the Inspector, then right-click the component
// header -> "Rebuild Cloth" (it also rebuilds automatically on Play).
// =====================================================================

[ExecuteAlways]
[RequireComponent(typeof(SkinnedMeshRenderer))]
public class PlayerClothSetup : MonoBehaviour
{
    [Header("Character")]
    [Tooltip("The player's root (has the Animator). Found automatically.")]
    [SerializeField] private Animator characterAnimator;

    [Header("Which part moves")]
    [Tooltip("Height above the feet (metres) where the cloth starts to move. Everything above stays glued to the body.")]
    [SerializeField] private float pinHeight = 0.92f;

    [Tooltip("Height above the feet (metres) where the cloth reaches its full swing (usually around the hem).")]
    [SerializeField] private float fullSwingHeight = 0.45f;

    [Tooltip("How far (metres) the hem may move away from where the animation puts it.")]
    [SerializeField] private float maxSwingDistance = 0.2f;

    [Tooltip("Shape of the swing from the pin line (0) to the hem (1). Curving up late = stiff waist, loose hem.")]
    [SerializeField] private AnimationCurve swingFalloff = new AnimationCurve(
        new Keyframe(0f, 0f, 0f, 0.4f),
        new Keyframe(1f, 1f, 1.8f, 0f));

    [Tooltip("Lets cloth push slightly into the body before the colliders stop it (metres). Small = tighter.")]
    [SerializeField] private float collisionSphereDistance = 0f;

    [Header("Cloth feel")]
    [Range(0f, 1f)]
    [Tooltip("How much the fabric resists stretching. 1 = no stretch.")]
    [SerializeField] private float stretchingStiffness = 0.95f;

    [Range(0f, 1f)]
    [Tooltip("How much the fabric resists folding. Low = soft linen, high = heavy leather.")]
    [SerializeField] private float bendingStiffness = 0.35f;

    [Range(0f, 1f)]
    [Tooltip("Slows the motion down. Higher = heavier, calmer cloth.")]
    [SerializeField] private float damping = 0.25f;

    [Range(0f, 1f)]
    [Tooltip("How much the character's movement speed drags the cloth (running, dodging).")]
    [SerializeField] private float worldVelocityScale = 0.45f;

    [Range(0f, 1f)]
    [Tooltip("How much sudden starts / stops whip the cloth.")]
    [SerializeField] private float worldAccelerationScale = 0.8f;

    [Tooltip("Gravity on / off for the cloth.")]
    [SerializeField] private bool useGravity = true;

    [Tooltip("Upward push that cancels part of gravity (m/s²). Keeps the skirt from collapsing onto the hips and legs. 0 = full gravity, 9.8 = weightless.")]
    [Range(0f, 9.8f)]
    [SerializeField] private float antiSagLift = 3.5f;

    [Tooltip("Small breeze so the cloth is never perfectly still.")]
    [SerializeField] private Vector3 windAcceleration = new Vector3(0f, 0f, 0f);

    [Tooltip("Random wind gusts strength.")]
    [SerializeField] private float randomGusts = 1.5f;

    [Tooltip("Simulation steps per second. Higher = more stable, slightly more expensive.")]
    [SerializeField] private float solverFrequency = 180f;

    [Header("Dodges & teleports")]
    [Tooltip("During a dodge the movement drag is multiplied by this, so a 4 m dive doesn't fling the cloth.")]
    [Range(0f, 1f)]
    [SerializeField] private float dodgeDragMultiplier = 0.55f;

    [Tooltip("If the player moves further than this in one frame (respawn, player switch), the cloth is reset instead of flying.")]
    [SerializeField] private float teleportDistance = 1.5f;

    [Header("Body colliders")]
    [SerializeField] private bool buildBodyColliders = true;

    [Tooltip("Radius of the pelvis collider (metres). Measured body: ~0.15.")]
    [SerializeField] private float hipRadius = 0.17f;

    [Tooltip("Radius at the top of the thigh. Measured leg: ~0.15.")]
    [SerializeField] private float thighRadius = 0.15f;

    [Tooltip("Radius at the knee. Measured leg: ~0.10.")]
    [SerializeField] private float kneeRadius = 0.11f;

    [Tooltip("Radius at the shin. Measured leg: ~0.11.")]
    [SerializeField] private float shinRadius = 0.11f;

    [Tooltip("Extra thickness added to every body collider (metres). Raise it if legs still poke through the cloth.")]
    [SerializeField] private float colliderPadding = 0.025f;

    [Tooltip("Layer for the invisible collider spheres. Must not collide with anything (set in Physics settings).")]
    [SerializeField] private string colliderLayerName = "ClothCollider";

    [Tooltip("Name for this clothing's collider set. Each clothing piece needs its own (e.g. 'auto' for the tunic, 'Cape' for the cape).")]
    [SerializeField] private string colliderGroup = "auto";

    [Tooltip("Add colliders along the spine so the cloth can't sink into the back (needed for capes).")]
    [SerializeField] private bool buildBackColliders = false;

    [Tooltip("Radius of the back colliders (metres).")]
    [SerializeField] private float backRadius = 0.15f;

    private string ColliderRootName { get { return "ClothColliders (" + colliderGroup + ")"; } }

    private Cloth cloth;
    private PlayerController playerController;
    private Vector3 lastRootPosition;
    private bool wasDodging;

    // Height of every cloth particle above the feet, measured in the editor.
    [SerializeField, HideInInspector] private float[] storedHeights;



    // -----------------------------------------------------------------
    // LIFECYCLE
    // -----------------------------------------------------------------

    private void Awake()
    {
        if (!Application.isPlaying)
            return;

        FindReferences();

        if (cloth == null || characterAnimator == null)
            return;

        // Colliders are built in the editor (Rebuild Cloth); at runtime only
        // re-apply the Inspector values. Build colliders only if missing.
        ApplyPhysicsSettings();
        ApplyCoefficients();

        if (buildBodyColliders && (cloth.sphereColliders == null || cloth.sphereColliders.Length == 0))
            BuildColliders();
    }

    private void OnEnable()
    {
        FindReferences();

        if (characterAnimator != null)
            lastRootPosition = characterAnimator.transform.position;
    }

    private void Reset()
    {
        FindReferences();
    }

    private void OnValidate()
    {
        // While playing, Inspector tweaks apply instantly.
        if (Application.isPlaying && cloth != null)
        {
            ApplyPhysicsSettings();
            ApplyCoefficients();
        }
    }

    private void LateUpdate()
    {
        if (!Application.isPlaying || cloth == null || characterAnimator == null)
            return;

        Vector3 rootPosition = characterAnimator.transform.position;

        // Teleport (respawn / player switch): reset instead of stretching across the map.
        if ((rootPosition - lastRootPosition).sqrMagnitude > teleportDistance * teleportDistance)
            cloth.ClearTransformMotion();

        lastRootPosition = rootPosition;

        // Calm the drag while dodging, restore afterwards.
        bool dodging = playerController != null && playerController.isDodging;

        if (dodging != wasDodging)
        {
            float m = dodging ? dodgeDragMultiplier : 1f;
            cloth.worldVelocityScale = worldVelocityScale * m;
            cloth.worldAccelerationScale = worldAccelerationScale * m;
            wasDodging = dodging;
        }
    }


    // -----------------------------------------------------------------
    // BUILD
    // -----------------------------------------------------------------

    [ContextMenu("Rebuild Cloth")]
    public void Rebuild()
    {
        FindReferences();

        if (characterAnimator == null)
        {
            Debug.LogWarning("PlayerClothSetup: no Animator found on the character.", this);
            return;
        }

        cloth = GetComponent<Cloth>();

        if (cloth == null)
            cloth = gameObject.AddComponent<Cloth>();

        ApplyPhysicsSettings();
        ApplyCoefficients();

        if (buildBodyColliders)
            BuildColliders();
    }

    private void FindReferences()
    {
        if (characterAnimator == null)
            characterAnimator = GetComponentInParent<Animator>();

        if (playerController == null && characterAnimator != null)
            playerController = characterAnimator.GetComponent<PlayerController>();

        if (cloth == null)
            cloth = GetComponent<Cloth>();
    }

    private void ApplyPhysicsSettings()
    {
        cloth.stretchingStiffness = stretchingStiffness;
        cloth.bendingStiffness = bendingStiffness;
        cloth.damping = damping;
        cloth.worldVelocityScale = worldVelocityScale;
        cloth.worldAccelerationScale = worldAccelerationScale;
        cloth.useGravity = useGravity;
        cloth.externalAcceleration = windAcceleration + Vector3.up * antiSagLift;
        cloth.randomAcceleration = new Vector3(randomGusts, randomGusts * 0.3f, randomGusts);
        cloth.clothSolverFrequency = solverFrequency;
        cloth.useTethers = true;
        cloth.friction = 0.4f;
        cloth.collisionMassScale = 0f;
        cloth.sleepThreshold = 0.05f;
        cloth.enableContinuousCollision = true;
        cloth.useVirtualParticles = 1f;
    }

    // Pins the top, frees the bottom.
    private void ApplyCoefficients()
    {
        Vector3[] vertices = cloth.vertices;
        ClothSkinningCoefficient[] coefficients = cloth.coefficients;

        if (vertices == null || coefficients == null || vertices.Length != coefficients.Length || vertices.Length == 0)
            return;

        // Heights are measured in the editor and stored, so runtime rebuilds
        // are exact even when the character is mid-animation.
        if (!Application.isPlaying || storedHeights == null || storedHeights.Length != vertices.Length)
            storedHeights = ComputeHeights(vertices);

        float range = Mathf.Max(0.01f, pinHeight - fullSwingHeight);

        for (int i = 0; i < vertices.Length; i++)
        {
            float t = Mathf.Clamp01((pinHeight - storedHeights[i]) / range);
            float swing = swingFalloff.Evaluate(t);

            coefficients[i].maxDistance = swing * maxSwingDistance;
            coefficients[i].collisionSphereDistance = swing > 0f ? collisionSphereDistance : 0f;
        }

        cloth.coefficients = coefficients;
    }

    // Heights are captured in the editor (bind pose) so runtime rebuilds are exact
    // even when the character is mid-animation.
    // Height of each cloth particle above the character's feet.
    // Cloth particles live in the raw (unskinned) mesh space, so each one is
    // matched to its mesh vertex, and that vertex's posed position is used.
    // Height of each cloth particle above the character's feet.
    // Cloth particles can be stored in a rotated copy of the mesh space
    // (Z-up FBX files), so the right orientation is detected first, then each
    // particle is matched to its mesh vertex and that vertex's posed height used.
    // Height of each cloth particle above the character's feet.
    // Cloth particles are the posed mesh, possibly stored rotated (Z-up FBX
    // files). The orientation that lines the particles up with the posed mesh
    // best is detected, then each particle uses its matching vertex's height.
    private float[] ComputeHeights(Vector3[] clothVertices)
    {
        SkinnedMeshRenderer smr = GetComponent<SkinnedMeshRenderer>();

        Mesh baked = new Mesh();
        smr.BakeMesh(baked, true);
        Vector3[] posed = baked.vertices;

        var lookup = new System.Collections.Generic.Dictionary<Vector3Int, int>();

        for (int i = 0; i < posed.Length; i++)
        {
            Vector3Int key = Key(posed[i]);

            if (!lookup.ContainsKey(key))
                lookup.Add(key, i);
        }

        // Pick the orientation with the smallest average distance to the posed mesh.
        int bestMode = 0;
        float bestError = float.MaxValue;
        int step = Mathf.Max(1, clothVertices.Length / 40);

        for (int mode = 0; mode < 3; mode++)
        {
            float error = 0f;

            for (int i = 0; i < clothVertices.Length; i += step)
            {
                Vector3 p = ToMeshSpace(clothVertices[i], mode);
                error += (posed[Closest(posed, p)] - p).sqrMagnitude;
            }

            if (error < bestError)
            {
                bestError = error;
                bestMode = mode;
            }
        }

        Transform root = characterAnimator.transform;
        float[] heights = new float[clothVertices.Length];

        for (int i = 0; i < clothVertices.Length; i++)
        {
            Vector3 p = ToMeshSpace(clothVertices[i], bestMode);
            int index;

            if (!lookup.TryGetValue(Key(p), out index))
                index = Closest(posed, p);

            Vector3 world = transform.TransformPoint(posed[index]);
            heights[i] = root.InverseTransformPoint(world).y;
        }

        if (Application.isPlaying)
            Destroy(baked);
        else
            DestroyImmediate(baked);

        return heights;
    }

    private static Vector3 ToMeshSpace(Vector3 c, int mode)
    {
        switch (mode)
        {
            case 1: return new Vector3(c.x, c.z, -c.y);   // cloth is Z-up
            case 2: return new Vector3(c.x, -c.z, c.y);   // cloth is Z-down
            default: return c;                            // same space
        }
    }

    // Millimetre grid key, so tiny float differences still match.
    private static Vector3Int Key(Vector3 v)
    {
        return new Vector3Int(
            Mathf.RoundToInt(v.x * 1000f),
            Mathf.RoundToInt(v.y * 1000f),
            Mathf.RoundToInt(v.z * 1000f));
    }

    private static int Closest(Vector3[] points, Vector3 p)
    {
        int best = 0;
        float bestDistance = float.MaxValue;

        for (int i = 0; i < points.Length; i++)
        {
            float d = (points[i] - p).sqrMagnitude;

            if (d < bestDistance)
            {
                bestDistance = d;
                best = i;
            }
        }

        return best;
    }



    private void BuildColliders()
    {
        Transform hips = characterAnimator.GetBoneTransform(HumanBodyBones.Hips);
        Transform lThigh = characterAnimator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
        Transform rThigh = characterAnimator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
        Transform lCalf = characterAnimator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
        Transform rCalf = characterAnimator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
        Transform lFoot = characterAnimator.GetBoneTransform(HumanBodyBones.LeftFoot);
        Transform rFoot = characterAnimator.GetBoneTransform(HumanBodyBones.RightFoot);

        if (hips == null || lThigh == null || rThigh == null || lCalf == null || rCalf == null)
        {
            Debug.LogWarning("PlayerClothSetup: character is not Humanoid, skipping body colliders.", this);
            return;
        }

        // Remove the old auto colliders, then build fresh ones.
        Transform spine1 = characterAnimator.GetBoneTransform(HumanBodyBones.Spine);
        Transform chest = characterAnimator.GetBoneTransform(HumanBodyBones.UpperChest);

        if (chest == null)
            chest = characterAnimator.GetBoneTransform(HumanBodyBones.Chest);

        foreach (Transform bone in new[] { hips, lThigh, rThigh, lCalf, rCalf, spine1, chest })
        {
            if (bone != null)
            {
                Transform old = bone.Find(ColliderRootName);

                if (old != null)
                    DestroyImmediate(old.gameObject);
            }
        }

        int layer = LayerMask.NameToLayer(colliderLayerName);

        float pad = colliderPadding;

        SphereCollider hipL = MakeSphere(hips, lThigh.position, hipRadius + pad, layer);
        SphereCollider hipR = MakeSphere(hips, rThigh.position, hipRadius + pad, layer);
        SphereCollider kneeL = MakeSphere(lThigh, lCalf.position, kneeRadius + pad, layer);
        SphereCollider kneeR = MakeSphere(rThigh, rCalf.position, kneeRadius + pad, layer);
        SphereCollider thighL = MakeSphere(lThigh, lThigh.position, thighRadius + pad, layer);
        SphereCollider thighR = MakeSphere(rThigh, rThigh.position, thighRadius + pad, layer);

        Vector3 lShinPos = lFoot != null ? Vector3.Lerp(lCalf.position, lFoot.position, 0.6f) : lCalf.position;
        Vector3 rShinPos = rFoot != null ? Vector3.Lerp(rCalf.position, rFoot.position, 0.6f) : rCalf.position;

        SphereCollider kneeL2 = MakeSphere(lCalf, lCalf.position, kneeRadius + pad, layer);
        SphereCollider kneeR2 = MakeSphere(rCalf, rCalf.position, kneeRadius + pad, layer);
        SphereCollider shinL = MakeSphere(lCalf, lShinPos, shinRadius + pad, layer);
        SphereCollider shinR = MakeSphere(rCalf, rShinPos, shinRadius + pad, layer);

        var pairs = new System.Collections.Generic.List<ClothSphereColliderPair>
        {
            new ClothSphereColliderPair(hipL, hipR),     // pelvis
            new ClothSphereColliderPair(thighL, kneeL),  // left thigh
            new ClothSphereColliderPair(thighR, kneeR),  // right thigh
            new ClothSphereColliderPair(kneeL2, shinL),  // left shin
            new ClothSphereColliderPair(kneeR2, shinR),  // right shin
        };

        if (buildBackColliders && spine1 != null && chest != null)
        {
            SphereCollider lowBack = MakeSphere(spine1, spine1.position, backRadius + pad, layer);
            SphereCollider upperBack = MakeSphere(chest, chest.position, backRadius + pad, layer);
            SphereCollider pelvis = MakeSphere(hips, hips.position, backRadius + pad, layer);

            pairs.Add(new ClothSphereColliderPair(pelvis, lowBack));   // lower back
            pairs.Add(new ClothSphereColliderPair(lowBack, upperBack)); // upper back
        }

        cloth.sphereColliders = pairs.ToArray();

        cloth.capsuleColliders = new CapsuleCollider[0];
    }

    private SphereCollider MakeSphere(Transform bone, Vector3 worldPosition, float radius, int layer)
    {
        Transform holder = bone.Find(ColliderRootName);

        if (holder == null)
        {
            holder = new GameObject(ColliderRootName).transform;
            holder.SetParent(bone, false);
        }

        GameObject go = new GameObject("ClothSphere");
        go.transform.SetParent(holder, false);
        go.transform.position = worldPosition;

        if (layer >= 0)
        {
            holder.gameObject.layer = layer;
            go.layer = layer;
        }

        SphereCollider sphere = go.AddComponent<SphereCollider>();

        // Radius is in world metres; undo any bone scale.
        float scale = Mathf.Max(0.0001f, go.transform.lossyScale.x);
        sphere.radius = radius / scale;

        return sphere;
    }
}
