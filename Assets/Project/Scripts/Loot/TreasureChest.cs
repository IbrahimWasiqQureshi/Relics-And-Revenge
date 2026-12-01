using System.Collections;
using UnityEngine;

// =====================================================================
// TreasureChest  =  a chest with Chronis and healing vials inside
//
// Prefab: Assets/Project/Prefabs/Interactables/Treasure Chest.prefab
// Drop it anywhere in a level and set what's inside in the Inspector.
//
// Closed:  golden motes rise out of it, a soft pulsing glow, a faint
//          shaft of light and a quiet shimmer sound when you're near,
//          so you know "here is a chest".
// Press E: the lid swings open (sound + flash + burst of sparkles) and
//          the contents appear on the ground in front of it - pick them
//          up as usual (E).
// =====================================================================

[RequireComponent(typeof(AudioSource))]
public class TreasureChest : MonoBehaviour
{
    [Header("Inside")]
    [SerializeField] private int chronisMin = 40;
    [SerializeField] private int chronisMax = 80;
    [Tooltip("How many coins the Chronis are split into.")]
    [SerializeField] private int coinPieces = 3;
    [SerializeField] private int healingVials = 1;

    [Header("Opening")]
    [SerializeField] private KeyCode openKey = KeyCode.E;
    [SerializeField] private float openRange = 2.2f;
    [Tooltip("The lid (pivot on the hinge). Found automatically (child called 'Top').")]
    [SerializeField] private Transform lid;
    [Tooltip("Lid angle when open (negative = swings back).")]
    [SerializeField] private float openAngle = -70f;
    [SerializeField] private float openTime = 0.9f;
    // loot appears inside the chest, on the gold

    [Header("Sound")]
    [SerializeField] private AudioClip openSound;
    [Tooltip("Quiet looping shimmer while the chest is closed (only heard nearby).")]
    [SerializeField] private AudioClip shimmerLoop;
    [Range(0f, 1f)] [SerializeField] private float shimmerVolume = 0.3f;

    [Header("Effects")]
    [SerializeField] private Color glowColor = new Color(1f, 0.78f, 0.35f);
    [Tooltip("Additive particle material (Chest Sparkle.mat).")]
    [SerializeField] private Material sparkleMaterial;
    [Tooltip("Height of the faint light shaft above the closed chest.")]
    [SerializeField] private float shaftHeight = 1.6f;

    [Header("Loot prefabs (empty = Resources/Loot defaults)")]
    [SerializeField] private GameObject coinPrefab;
    [SerializeField] private GameObject vialPrefab;

    public bool IsOpen { get; private set; }

    private AudioSource audioSource;
    private Light glowLight;
    private ParticleSystem motes;
    private ParticleSystem burst;
    private Transform shaft;
    private Quaternion lidClosed;
    private float phase;

    // =================================================================

    private void Awake()
    {
        audioSource = GetComponent<AudioSource>();
        if (lid == null) lid = FindDeep(transform, "Top");
        if (coinPrefab == null) coinPrefab = Resources.Load<GameObject>("Loot/Chronis Pickup");
        if (vialPrefab == null) vialPrefab = Resources.Load<GameObject>("Loot/Healing Vial Pickup");

        // the model's default pose has the lid half open: close it
        if (lid != null)
        {
            lid.localRotation = Quaternion.identity;
            lidClosed = lid.localRotation;
        }

        phase = Random.value * 10f;
        BuildEffects();

        if (shimmerLoop != null)
        {
            audioSource.clip = shimmerLoop;
            audioSource.loop = true;
            audioSource.volume = shimmerVolume;
            audioSource.Play();
        }
    }

    private void Update()
    {
        // pulsing glow + shaft while closed
        if (!IsOpen)
        {
            float pulse = 0.75f + Mathf.Sin(Time.time * 2.2f + phase) * 0.25f;
            if (glowLight != null) glowLight.intensity = 1.3f * pulse;
            if (shaft != null) shaft.localScale = new Vector3(1f, 0.9f + pulse * 0.15f, 1f);
        }

        if (IsOpen || PauseMenu.IsPaused) return;

        GameObject p = GameObject.FindGameObjectWithTag("Player");
        if (p == null) return;
        Vector3 offset = p.transform.position - transform.position;
        float vertical = Mathf.Abs(offset.y);
        offset.y = 0f;
        if (offset.magnitude > openRange || vertical > 2f) return;

        GamePrompt.Show("Press " + openKey + " to open the chest");
        if (GameInput.Down(openKey, Act.Interact)) Open();
    }

    private void LateUpdate()
    {
        // the light shaft always turns to face the camera
        if (shaft == null || !shaft.gameObject.activeSelf) return;
        Camera cam = Camera.main;
        if (cam == null) return;
        Vector3 toCam = cam.transform.position - shaft.position;
        toCam.y = 0f;
        if (toCam.sqrMagnitude > 0.001f) shaft.rotation = Quaternion.LookRotation(-toCam.normalized, Vector3.up);
    }

    // =================================================================

    public void Open()
    {
        if (IsOpen) return;
        IsOpen = true;
        StartCoroutine(OpenRoutine());
    }

    private IEnumerator OpenRoutine()
    {
        // sound: the shimmer stops, the lid creaks open
        audioSource.Stop();
        audioSource.loop = false;
        if (openSound != null) audioSource.PlayOneShot(openSound, 0.9f);

        // lid swings open with a small overshoot
        Quaternion open = lidClosed * Quaternion.Euler(openAngle, 0f, 0f);
        float t = 0f;
        bool burstDone = false;
        while (t < 1f)
        {
            t += Time.deltaTime / Mathf.Max(0.05f, openTime);
            float e = EaseOutBack(Mathf.Clamp01(t));
            if (lid != null) lid.localRotation = Quaternion.SlerpUnclamped(lidClosed, open, e);

            if (!burstDone && t > 0.25f)
            {
                burstDone = true;
                if (burst != null) burst.Play();
                if (motes != null) { var em = motes.emission; em.rateOverTime = 0f; }
                if (shaft != null) shaft.gameObject.SetActive(false);
                StartCoroutine(Flash());
                SpawnLoot();
            }
            yield return null;
        }
    }

    private IEnumerator Flash()
    {
        if (glowLight == null) yield break;
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / 1.2f;
            glowLight.intensity = Mathf.Lerp(4f, 0f, t);
            glowLight.range = Mathf.Lerp(5f, 2f, t);
            yield return null;
        }
        glowLight.enabled = false;
    }

    private static float EaseOutBack(float x)
    {
        const float c1 = 1.4f, c3 = c1 + 1f;
        return 1f + c3 * Mathf.Pow(x - 1f, 3f) + c1 * Mathf.Pow(x - 1f, 2f);
    }

    // =================================================================

    private void SpawnLoot()
    {
        int total = Random.Range(chronisMin, chronisMax + 1);
        int pieces = Mathf.Clamp(coinPieces, 1, Mathf.Max(1, total));
        int items = pieces + Mathf.Max(0, healingVials);
        int index = 0;

        int left = total;
        for (int i = 0; i < pieces && coinPrefab != null && total > 0; i++, index++)
        {
            int value = i == pieces - 1 ? left : Mathf.Max(1, total / pieces);
            left -= value;
            PlaceInside(coinPrefab, index, items, value);
        }

        for (int i = 0; i < healingVials && vialPrefab != null; i++, index++)
            PlaceInside(vialPrefab, index, items, 1);
    }

    /// Items in a short row in front of the chest, resting on the ground.
    /// Items stand in a row on top of the gold inside the chest. Press E next to the chest to take them.
    private void PlaceInside(GameObject prefab, int index, int count, int amount)
    {
        // the gold layer inside the model (child called 'Gold'), or a sensible default
        float floorY = transform.position.y + 0.34f;
        float innerWidth = 0.6f;
        Transform gold = FindDeep(transform, "Gold");
        Renderer goldRenderer = gold != null ? gold.GetComponent<Renderer>() : null;
        if (goldRenderer != null)
        {
            floorY = goldRenderer.bounds.max.y;
            innerWidth = goldRenderer.bounds.size.x * 0.75f;
        }

        float spacing = count > 1 ? Mathf.Min(0.2f, innerWidth / (count - 1)) : 0f;
        float x = (index - (count - 1) * 0.5f) * spacing;
        Vector3 pos = new Vector3(transform.position.x, floorY, transform.position.z) + transform.right * x;

        GameObject go = Instantiate(prefab, pos, transform.rotation);
        var pickup = go.GetComponent<LootPickup>();
        if (pickup == null) return;
        pickup.amount = amount;

        // stand on the gold: lift by half the item's height
        float half = 0f;
        foreach (var r in go.GetComponentsInChildren<Renderer>())
            if (r is MeshRenderer && r.GetComponent<MeshFilter>() != null && r.transform.parent != null && r.transform.parent.name != "Flare")
                half = Mathf.Max(half, r.bounds.extents.y);
        pickup.PlaceAt(pos + Vector3.up * (half + 0.01f));
    }

    // =================================================================
    // effects (built in code, so the chest prefab stays simple)
    // =================================================================

    private void BuildEffects()
    {
        // pulsing glow
        var lightGO = new GameObject("Chest Glow");
        lightGO.transform.SetParent(transform, false);
        lightGO.transform.localPosition = new Vector3(0f, 0.9f, 0.2f);
        glowLight = lightGO.AddComponent<Light>();
        glowLight.type = LightType.Point;
        glowLight.color = glowColor;
        glowLight.range = 3.5f;
        glowLight.intensity = 1.3f;
        glowLight.shadows = LightShadows.None;

        if (sparkleMaterial == null) return;

        // golden motes drifting up while closed
        motes = MakeParticles("Motes", new Vector3(0f, 0.55f, 0f));
        var m = motes.main;
        m.loop = true;
        m.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 2.6f);
        m.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.45f);
        m.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.1f);
        m.maxParticles = 60;
        var em = motes.emission; em.rateOverTime = 16f;
        var sh = motes.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(0.8f, 0.1f, 0.5f);
        sh.rotation = new Vector3(-90f, 0f, 0f);
        var vel = motes.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.Local;
        vel.x = new ParticleSystem.MinMaxCurve(-0.05f, 0.05f); vel.y = new ParticleSystem.MinMaxCurve(0f, 0f); vel.z = new ParticleSystem.MinMaxCurve(-0.05f, 0.05f);
        motes.Play();

        // burst of sparkles when it opens
        burst = MakeParticles("Open Burst", new Vector3(0f, 0.6f, 0f));
        var b = burst.main;
        b.loop = false;
        b.playOnAwake = false;
        b.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.3f);
        b.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 3.2f);
        b.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.11f);
        b.gravityModifier = 0.4f;
        b.maxParticles = 80;
        var bem = burst.emission; bem.rateOverTime = 0f; bem.SetBursts(new[] { new ParticleSystem.Burst(0f, 60) });
        var bsh = burst.shape; bsh.shapeType = ParticleSystemShapeType.Cone; bsh.angle = 35f; bsh.radius = 0.3f;
        bsh.rotation = new Vector3(-90f, 0f, 0f);

        // faint shaft of light above the closed chest (billboard, fades upward)
        var shaftGO = new GameObject("Light Shaft");
        shaft = shaftGO.transform;
        shaft.SetParent(transform, false);
        shaft.localPosition = new Vector3(0f, 0.45f, 0f);
        var mesh = new Mesh { name = "Shaft" };
        float w = 0.45f, h = shaftHeight;
        mesh.vertices = new[] { new Vector3(-w, 0, 0), new Vector3(w, 0, 0), new Vector3(-w * 0.6f, h, 0), new Vector3(w * 0.6f, h, 0) };
        mesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
        Color bottom = new Color(glowColor.r, glowColor.g, glowColor.b, 0.35f), top = new Color(glowColor.r, glowColor.g, glowColor.b, 0f);
        mesh.colors = new[] { bottom, bottom, top, top };
        mesh.triangles = new[] { 0, 2, 1, 1, 2, 3 };
        mesh.RecalculateBounds();
        shaftGO.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = shaftGO.AddComponent<MeshRenderer>();
        var shaftMat = new Material(sparkleMaterial) { name = "Chest Shaft" };
        shaftMat.mainTexture = ShaftTexture();
        shaftMat.SetColor("_TintColor", new Color(0.5f, 0.5f, 0.5f, 0.5f));
        r.sharedMaterial = shaftMat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
    }

    private ParticleSystem MakeParticles(string name, Vector3 localPos)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = localPos;
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.startColor = new ParticleSystem.MinMaxGradient(glowColor, new Color(1f, 0.95f, 0.75f));
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var col = ps.colorOverLifetime;
        col.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                     new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
        col.color = grad;

        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = sparkleMaterial;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return ps;
    }

    private static Texture2D shaftTex;

    private static Texture2D ShaftTexture()
    {
        if (shaftTex != null) return shaftTex;
        const int W = 32, H = 64;
        shaftTex = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
        var px = new Color[W * H];
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                float dx = Mathf.Abs((x + 0.5f) / W - 0.5f) * 2f;
                float a = Mathf.Exp(-dx * dx * 4f) * (1f - (y + 0.5f) / H);
                px[y * W + x] = new Color(1f, 1f, 1f, a);
            }
        shaftTex.SetPixels(px);
        shaftTex.Apply();
        return shaftTex;
    }

    private static Transform FindDeep(Transform root, string name)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == name) return t;
        return null;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.8f, 0.3f, 0.7f);
        Gizmos.DrawWireSphere(transform.position, openRange);
        // (loot appears inside the chest)
    }
}
