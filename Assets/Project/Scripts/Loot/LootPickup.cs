using System.Collections.Generic;
using UnityEngine;

// =====================================================================
// LootPickup  =  a Chronis coin or a healing vial lying in the world
//
// Look: the item spins and bobs, with a small glowing flare on it
// (a short bright streak + a horizontal star) - gold for Chronis,
// green for healing vials - so you can spot it without it being huge.
//
// Pick up MANUALLY: walk close and press E.
//   Chronis      -> adds Chronis
//   HealingVial  -> +1 healing flask charge (can't be taken while your
//                   flasks are full - come back for it later)
//
// Prefabs: Assets/Project/Resources/Loot/  (Chronis Pickup, Healing Vial Pickup)
// =====================================================================

public enum LootType { Chronis, HealingVial }

public class LootPickup : MonoBehaviour
{
    [Header("What")]
    public LootType type = LootType.Chronis;
    public int amount = 10;

    [Header("Look")]
    [Tooltip("The model (child). It spins and bobs.")]
    [SerializeField] private Transform visual;
    [SerializeField] private Color glowColor = new Color(1f, 0.78f, 0.3f);
    [Tooltip("Additive material used for the flare (Loot Beam.mat).")]
    [SerializeField] private Material beamMaterial;
    [Tooltip("Height of the bright streak in metres.")]
    [SerializeField] private float flareHeight = 0.2f;
    [Tooltip("Width of the horizontal star in metres.")]
    [SerializeField] private float flareWidth = 0.3f;
    [SerializeField] private float hoverHeight = 0.15f;
    [SerializeField] private float spinSpeed = 90f;
    [SerializeField] private float bobAmount = 0.03f;

    [Header("Pick up")]
    [SerializeField] private KeyCode pickupKey = KeyCode.E;
    [SerializeField] private float pickupRange = 1.8f;
    [SerializeField] private AudioClip pickupSound;
    [Tooltip("Snap down to the ground at start (for items placed by hand).")]
    [SerializeField] private bool snapToGround = true;

    private Transform flareRoot, streak, star, glow;
    private Light glowLight;
    private Vector3 restPosition;
    private Vector3 velocity;
    private bool flying;        // just dropped, arcing through the air
    private float spawnTime;
    private float phase;
    private bool collected;
    private bool collecting;     // E was pressed: flying into the player
    private float collectSpeed;
    private Vector3 startScale;

    private const System.Reflection.BindingFlags Flags =
        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;

    // =================================================================

    private void Awake()
    {
        spawnTime = Time.time;
        phase = Random.value * 10f;
        BuildFlare();
    }

    private void Start()
    {
        if (!flying)
        {
            restPosition = snapToGround ? GroundPoint(transform.position) + Vector3.up * hoverHeight : transform.position;
            transform.position = restPosition;
        }
    }

    /// Rest exactly here (e.g. inside a chest) instead of dropping to the ground.
    public void PlaceAt(Vector3 position)
    {
        snapToGround = false;
        flying = false;
        hoverHeight = 0.02f;   // flare sits right under it
        bobAmount = 0.01f;
        restPosition = position;
        transform.position = position;
    }

    
/// Throw it out of a dead enemy (small arc), then it settles on the ground.
    public void Launch(Vector3 startVelocity)
    {
        flying = true;
        velocity = startVelocity;
        spawnTime = Time.time;
    }

    // =================================================================

    private void Update()
    {
        if (collected) return;

        if (visual != null) visual.Rotate(0f, spinSpeed * (collecting ? 4f : 1f) * Time.deltaTime, 0f, Space.World);

        if (collecting) { FlyToPlayer(); return; }
        if (flying) { Fly(); return; }

        transform.position = restPosition + Vector3.up * Mathf.Sin(Time.time * 2.5f + phase) * bobAmount;

        if (PauseMenu.IsPaused || Time.time - spawnTime < 0.3f) return;

        Transform player = FindPlayer();
        if (player == null) return;

        Vector3 offset = transform.position - player.position;
        float vertical = Mathf.Abs(offset.y);
        offset.y = 0f;
        if (offset.magnitude > pickupRange || vertical > 2.2f) return;

        if (!CanCollect())
        {
            GamePrompt.Show("Your healing flasks are full");
            return;
        }

        GamePrompt.Show("Press " + pickupKey + " to pick up " + Label());
        if (GameInput.Down(pickupKey, Act.Interact)) StartCollecting();
    }

    /// E pressed: the item lifts and flies into the player, then is collected.
    private void StartCollecting()
    {
        collecting = true;
        collectSpeed = 1.5f;
        startScale = transform.localScale;
        if (flareRoot != null) flareRoot.gameObject.SetActive(false); // the ground flare stays behind
        var trail = new GameObject("Light");
        trail.transform.SetParent(transform, false);
        var l = trail.AddComponent<Light>();
        l.type = LightType.Point; l.color = glowColor; l.range = 1f; l.intensity = 1.2f; l.shadows = LightShadows.None;
    }

    private void FlyToPlayer()
    {
        Transform player = FindPlayer();
        if (player == null) { Collect(); return; }

        Vector3 chest = player.position + Vector3.up * 1.1f;
        collectSpeed += 18f * Time.deltaTime;
        // small upward curve at the start so it reads as "flying to you"
        Vector3 target = chest + Vector3.up * Mathf.Clamp01(Vector3.Distance(transform.position, chest) - 0.5f) * 0.4f;
        transform.position = Vector3.MoveTowards(transform.position, target, collectSpeed * Time.deltaTime);

        float d = Vector3.Distance(transform.position, chest);
        transform.localScale = startScale * Mathf.Clamp(d / 0.8f, 0.25f, 1f);

        if (d <= 0.25f) Collect();
    }

    private void LateUpdate()
    {
        if (flareRoot == null) return;
        Camera cam = Camera.main;
        if (cam == null) return;

        // flare sits on the ground under the item, nudged towards the camera so the item never hides it
        Vector3 toCam = cam.transform.position - transform.position;
        toCam.y = 0f;
        Vector3 nudge = toCam.sqrMagnitude > 0.0001f ? toCam.normalized * 0.1f : Vector3.zero;
        flareRoot.position = (flying ? transform.position : restPosition) + Vector3.down * Mathf.Max(0f, hoverHeight - 0.02f) + nudge;

        // streak: stays upright, turns to face the camera
        if (toCam.sqrMagnitude > 0.0001f) streak.rotation = Quaternion.LookRotation(-toCam.normalized, Vector3.up);

        // star + glow: always face the camera
        Quaternion face = Quaternion.LookRotation(cam.transform.forward, cam.transform.up);
        star.rotation = face;
        glow.rotation = face;

        // gentle shimmer
        float t = Time.time * 3f + phase;
        float pulse = 1f + Mathf.Sin(t) * 0.12f + Mathf.Sin(t * 2.7f) * 0.05f;
        streak.localScale = new Vector3(1f, pulse, 1f);
        star.localScale = new Vector3(pulse * (1f + Mathf.Sin(t * 1.3f) * 0.1f), 1f, 1f);
        glow.localScale = Vector3.one * pulse;
        if (glowLight != null) glowLight.intensity = 0.8f * pulse;
    }

    private void Fly()
    {
        velocity += Physics.gravity * Time.deltaTime;
        Vector3 next = transform.position + velocity * Time.deltaTime;

        RaycastHit hit;
        if (velocity.y < 0f && Physics.Raycast(transform.position + Vector3.up * 0.2f, Vector3.down, out hit, 0.2f + hoverHeight + Mathf.Abs(velocity.y * Time.deltaTime), ~0, QueryTriggerInteraction.Ignore)
            && !IsPlayerOrEnemy(hit.transform))
        {
            flying = false;
            restPosition = hit.point + Vector3.up * hoverHeight;
            transform.position = restPosition;
            return;
        }

        transform.position = next;

        if (Time.time - spawnTime > 3f) // safety: never fall forever
        {
            flying = false;
            restPosition = GroundPoint(transform.position) + Vector3.up * hoverHeight;
        }
    }

    // =================================================================

    private string Label()
    {
        return type == LootType.Chronis ? amount + " " + Chronis.Name : "Healing Flask";
    }

    private bool CanCollect()
    {
        if (type != LootType.HealingVial) return true;
        var flask = PlayerFlask();
        if (flask == null) return false;
        if (!flask.HasFlask()) return true;
        return flask.GetCurrentFlasks() < MaxFlasks(flask);
    }

    private void Collect()
    {
        collected = true;

        if (type == LootType.Chronis)
        {
            Chronis.Add(amount);
        }
        else
        {
            var flask = PlayerFlask();
            if (flask != null)
            {
                var current = typeof(HealingFlaskSystem).GetField("currentFlasks", Flags);
                var updateUI = typeof(HealingFlaskSystem).GetMethod("UpdateFlaskUI", Flags);

                if (!flask.HasFlask())
                {
                    flask.PickUpFlask();                                // gives the bottle
                    if (current != null) current.SetValue(flask, 1);    // ...with one charge
                }
                else if (current != null)
                {
                    current.SetValue(flask, Mathf.Min(MaxFlasks(flask), flask.GetCurrentFlasks() + amount));
                }
                if (updateUI != null) updateUI.Invoke(flask, null);
                PickupNotice.Show("+" + amount + " Healing Flask");
            }
        }

        if (pickupSound != null) AudioSource.PlayClipAtPoint(pickupSound, transform.position, 0.8f);
        Destroy(gameObject);
    }

    // =================================================================

    private static Transform FindPlayer()
    {
        GameObject p = GameObject.FindGameObjectWithTag("Player");
        return p != null ? p.transform : null;
    }

    private static HealingFlaskSystem PlayerFlask()
    {
        Transform p = FindPlayer();
        return p != null ? p.GetComponent<HealingFlaskSystem>() : null;
    }

    private static int MaxFlasks(HealingFlaskSystem flask)
    {
        var f = typeof(HealingFlaskSystem).GetField("maxFlasks", Flags);
        return f != null ? (int)f.GetValue(flask) : 3;
    }

    private static bool IsPlayerOrEnemy(Transform t)
    {
        Transform root = t.root;
        return root.CompareTag("Player") || root.CompareTag("Enemy");
    }

    private static Vector3 GroundPoint(Vector3 from)
    {
        RaycastHit[] hits = Physics.RaycastAll(from + Vector3.up * 1.5f, Vector3.down, 30f, ~0, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        Vector3 point = from;
        foreach (var h in hits)
        {
            if (IsPlayerOrEnemy(h.transform)) continue;
            if (h.distance < best) { best = h.distance; point = h.point; }
        }
        return point;
    }

    // =================================================================
    // the flare: a short bright vertical streak, a thin horizontal star,
    // and a soft glow - additive, so it reads as light
    // =================================================================

    private static Texture2D streakTex, starTex, glowTex;
    private static readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();

    private void BuildFlare()
    {
        if (beamMaterial == null) return;
        MakeTextures();

        flareRoot = new GameObject("Flare").transform;
        flareRoot.SetParent(transform, false);
        // sits on the ground under the item (like a floor flare), the streak rises past it
        flareRoot.localPosition = Vector3.down * Mathf.Max(0f, hoverHeight - 0.02f);

        // streak: pivot at the bottom, rises flareHeight
        streak = MakeQuad("Streak", streakTex, flareHeight * 0.22f, flareHeight, 0f, 1f).transform;
        // star: thin, wide, centred
        star = MakeQuad("Star", starTex, flareWidth, flareWidth * 0.12f, 0.5f, 1f).transform;
        // soft round glow, centred
        glow = MakeQuad("Glow", glowTex, flareWidth * 0.45f, flareWidth * 0.45f, 0.5f, 0.6f).transform;

        var lightGO = new GameObject("Light");
        lightGO.transform.SetParent(flareRoot, false);
        glowLight = lightGO.AddComponent<Light>();
        glowLight.type = LightType.Point;
        glowLight.color = glowColor;
        glowLight.range = 1.2f;
        glowLight.intensity = 0.8f;
        glowLight.shadows = LightShadows.None;
    }

    /// pivotY: 0 = bottom, 0.5 = centre. alpha: brightness of this layer.
    private GameObject MakeQuad(string name, Texture2D tex, float width, float height, float pivotY, float alpha)
    {
        var go = new GameObject(name);
        go.transform.SetParent(flareRoot, false);

        float x = width * 0.5f, y0 = -height * pivotY, y1 = height * (1f - pivotY);
        var mesh = new Mesh { name = name };
        mesh.vertices = new[] { new Vector3(-x, y0, 0), new Vector3(x, y0, 0), new Vector3(-x, y1, 0), new Vector3(x, y1, 0) };
        mesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
        mesh.triangles = new[] { 0, 2, 1, 1, 2, 3 };
        mesh.RecalculateBounds();

        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = MaterialFor(tex, alpha);
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        return go;
    }

    private Material MaterialFor(Texture2D tex, float alpha)
    {
        string key = tex.name + ColorUtility.ToHtmlStringRGB(glowColor) + alpha;
        Material m;
        if (!materials.TryGetValue(key, out m) || m == null)
        {
            m = new Material(beamMaterial) { name = "Loot Flare " + key };
            m.mainTexture = tex;
            // additive particle shader: _TintColor 0.5 = normal brightness
            m.SetColor("_TintColor", new Color(glowColor.r, glowColor.g, glowColor.b, alpha)); // bright enough for daylight
            materials[key] = m;
        }
        return m;
    }

    private static void MakeTextures()
    {
        if (streakTex != null) return;

        // vertical streak: thin bright core, fades towards the top
        streakTex = NewTex("LootStreak", 32, 128, (u, v) =>
        {
            float dx = Mathf.Abs(u - 0.5f) * 2f;
            float core = Mathf.Exp(-dx * dx * 18f);
            float fade = Mathf.Pow(1f - v, 1.6f) * Mathf.Clamp01(v * 12f + 0.3f);
            return core * fade;
        });

        // horizontal star: very thin, bright in the middle, long soft tails
        starTex = NewTex("LootStar", 128, 16, (u, v) =>
        {
            float dx = Mathf.Abs(u - 0.5f) * 2f;
            float dy = Mathf.Abs(v - 0.5f) * 2f;
            return Mathf.Exp(-dy * dy * 12f) * Mathf.Pow(1f - dx, 2.2f);
        });

        // round glow
        glowTex = NewTex("LootGlow", 64, 64, (u, v) =>
        {
            float dx = (u - 0.5f) * 2f, dy = (v - 0.5f) * 2f;
            float d = Mathf.Sqrt(dx * dx + dy * dy);
            return Mathf.Clamp01(Mathf.Exp(-d * d * 5f) - 0.01f);
        });
    }

    private static Texture2D NewTex(string name, int w, int h, System.Func<float, float, float> f)
    {
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = name, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
        var px = new Color[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float a = Mathf.Clamp01(f((x + 0.5f) / w, (y + 0.5f) / h));
                px[y * w + x] = new Color(1f, 1f, 1f, a); // white, shape in alpha
            }
        t.SetPixels(px);
        t.Apply();
        return t;
    }
}
