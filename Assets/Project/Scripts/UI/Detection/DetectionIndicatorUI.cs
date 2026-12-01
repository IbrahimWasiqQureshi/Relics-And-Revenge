using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Put ONE of these in a scene (an empty GameObject is enough - it builds its own canvas).
/// For every enemy with EnemyDetectionIndicator it draws an arc around the player
/// that points toward that enemy and changes color: gray (noticed) -> white (suspicious) -> red (detected).
/// </summary>
public class DetectionIndicatorUI : MonoBehaviour
{
    [Header("Placement")]
    [Tooltip("Arcs circle the player on screen. If off, they circle the screen center.")]
    [SerializeField] private bool centerOnPlayer = true;
    [Tooltip("ON: put this component on your player (Player, Player 2...). The ring follows THAT player. OFF: it finds the object tagged Player.")]
    [SerializeField] private bool followOwner = true;
    [SerializeField] private string playerTag = "Player";
    [SerializeField] private float playerScreenHeight = 1.0f;
    [SerializeField] private float radius = 140f;
    [SerializeField] private Vector2 arcSize = new Vector2(150f, 56f);

    [Header("Colors")]
    [SerializeField] private Color lowColor = new Color(0.55f, 0.55f, 0.55f, 0.85f);
    [SerializeField] private Color highColor = new Color(1f, 1f, 1f, 1f);
    [SerializeField] private Color alertColor = new Color(0.95f, 0.1f, 0.25f, 1f);

    [Header("Behaviour")]
    [Tooltip("Meter must be above this to show the arc.")]
    [SerializeField] private float showThreshold = 0.02f;
    [SerializeField] private float fadeSpeed = 6f;
    [SerializeField] private float pulseSpeed = 8f;

    // All enemies and all player UIs in the scene. Only the UI on the player the camera is closest to draws.
    private static readonly List<EnemyDetectionIndicator> registry = new List<EnemyDetectionIndicator>();
    private static readonly List<DetectionIndicatorUI> uis = new List<DetectionIndicatorUI>();

    private class Indicator
    {
        public EnemyDetectionIndicator enemy;
        public RectTransform pivot;
        public Image arc;
        public float alpha;
        public bool wasAlerted;
        public float punch;
    }

    private readonly Dictionary<EnemyDetectionIndicator, Indicator> indicators = new Dictionary<EnemyDetectionIndicator, Indicator>();
    private RectTransform root;
    private Canvas canvas;
    private Sprite arcSprite;
    private Transform player;
    private Camera cam;

    // ---------- registration ----------
    public static void Register(EnemyDetectionIndicator e)
    {
        if (e != null && !registry.Contains(e)) registry.Add(e);
    }

    public static void Unregister(EnemyDetectionIndicator e)
    {
        registry.Remove(e);
    }

    private void Awake()
    {
        BuildCanvas();
        arcSprite = CreateArcSprite();
    }

    private void OnEnable()
    {
        if (!uis.Contains(this)) uis.Add(this);
    }

    private void OnDisable()
    {
        uis.Remove(this);
        if (canvas) canvas.enabled = false;
    }

    /// <summary>The UI on the player nearest the camera is the one that draws (works with any number of players).</summary>
    private static DetectionIndicatorUI ActiveUI(Camera c)
    {
        DetectionIndicatorUI best = null;
        float bestDist = float.MaxValue;
        foreach (var ui in uis)
        {
            if (ui == null || ui.player == null || !ui.player.gameObject.activeInHierarchy) continue;
            float d = (ui.player.position - c.transform.position).sqrMagnitude;
            if (d < bestDist) { bestDist = d; best = ui; }
        }
        return best;
    }

    private void OnDestroy()
    {
        uis.Remove(this);
    }

    private void Start()
    {
        if (followOwner) player = transform;
        else
        {
            GameObject p = GameObject.FindGameObjectWithTag(playerTag);
            if (p) player = p.transform;
        }
    }

    // ---------- per-frame ----------
    private void LateUpdate()
    {
        if (cam == null) cam = Camera.main;
        if (cam == null) return;

        // Only one player's ring is shown: the player the camera is following (closest to it).
        bool active = ActiveUI(cam) == this;
        canvas.enabled = active;
        if (!active) return;

        // Keep our arcs in sync with the enemies currently in the scene
        foreach (var e in registry) if (e != null && !indicators.ContainsKey(e)) Add(e);
        var gone = new List<EnemyDetectionIndicator>();
        foreach (var key in indicators.Keys) if (key == null || !registry.Contains(key)) gone.Add(key);
        foreach (var key in gone) Remove(key);


        // Where the ring is centered on screen
        Vector2 center = new Vector2(Screen.width, Screen.height) * 0.5f;
        if (centerOnPlayer && player != null)
        {
            Vector3 sp = cam.WorldToScreenPoint(player.position + Vector3.up * playerScreenHeight);
            if (sp.z > 0f) center = sp;
        }
        root.position = center;

        Vector3 camForward = cam.transform.forward; camForward.y = 0f;
        if (camForward.sqrMagnitude < 0.0001f) camForward = cam.transform.up;
        camForward.Normalize();

        Vector3 origin = player != null ? player.position : cam.transform.position;

        foreach (var ind in indicators.Values)
        {
            var e = ind.enemy;
            bool visible = e != null && e.isActiveAndEnabled && !e.IsDeadOrDisabled && e.Detection01 > showThreshold;

            float targetAlpha = visible ? 1f : 0f;
            ind.alpha = Mathf.MoveTowards(ind.alpha, targetAlpha, fadeSpeed * Time.unscaledDeltaTime);
            ind.pivot.gameObject.SetActive(ind.alpha > 0.001f);
            if (e == null || ind.alpha <= 0.001f) { ind.wasAlerted = false; continue; }

            // Direction: enemy relative to where the camera looks (top of ring = in front of you)
            Vector3 dir = e.transform.position - origin; dir.y = 0f;
            float angle = Vector3.SignedAngle(camForward, dir, Vector3.up);
            ind.pivot.localRotation = Quaternion.Euler(0f, 0f, -angle);

            // Color: gray -> white while suspicious, red when alerted
            Color c;
            if (e.IsAlerted)
            {
                if (!ind.wasAlerted) ind.punch = 1f;     // small "pop" the moment you are spotted
                float pulse = 0.85f + 0.15f * Mathf.Sin(Time.unscaledTime * pulseSpeed);
                c = alertColor; c.a *= pulse;
            }
            else
            {
                c = Color.Lerp(lowColor, highColor, Mathf.InverseLerp(0f, 0.95f, e.Detection01));
            }
            ind.wasAlerted = e.IsAlerted;

            ind.punch = Mathf.MoveTowards(ind.punch, 0f, 3f * Time.unscaledDeltaTime);
            float scale = Mathf.Lerp(0.8f, 1f, e.Detection01) + ind.punch * 0.35f;
            ind.arc.rectTransform.localScale = new Vector3(scale, scale, 1f);

            c.a *= ind.alpha;
            ind.arc.color = c;
        }
    }

    // ---------- building ----------
    private void Add(EnemyDetectionIndicator e)
    {
        if (e == null || indicators.ContainsKey(e)) return;

        var pivotGO = new GameObject("Detection_" + e.name, typeof(RectTransform));
        var pivot = (RectTransform)pivotGO.transform;
        pivot.SetParent(root, false);
        pivot.sizeDelta = Vector2.zero;

        var arcGO = new GameObject("Arc", typeof(RectTransform), typeof(Image));
        var arcRT = (RectTransform)arcGO.transform;
        arcRT.SetParent(pivot, false);
        arcRT.sizeDelta = arcSize;
        arcRT.anchoredPosition = new Vector2(0f, radius);

        var img = arcGO.GetComponent<Image>();
        img.sprite = arcSprite;
        img.raycastTarget = false;
        img.color = lowColor;

        pivotGO.SetActive(false);
        indicators[e] = new Indicator { enemy = e, pivot = pivot, arc = img };
    }

    private void Remove(EnemyDetectionIndicator e)
    {
        Indicator ind;
        if (indicators.TryGetValue(e, out ind))
        {
            if (ind.pivot) Destroy(ind.pivot.gameObject);
            indicators.Remove(e);
        }
    }

    private void BuildCanvas()
    {
        var canvasGO = new GameObject("DetectionCanvas", typeof(Canvas), typeof(CanvasScaler));
        canvasGO.transform.SetParent(transform, false);
        canvas = canvasGO.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 50;

        var rootGO = new GameObject("Ring", typeof(RectTransform));
        root = (RectTransform)rootGO.transform;
        root.SetParent(canvasGO.transform, false);
        root.anchorMin = root.anchorMax = Vector2.zero;
        root.pivot = new Vector2(0.5f, 0.5f);
        root.sizeDelta = Vector2.zero;
    }

    /// <summary>Draws the curved "eyebrow" arc with a small pointed tip, like the reference widget.</summary>
    private static Sprite CreateArcSprite()
    {
        const int W = 256, H = 96;
        var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        var px = new Color32[W * H];
        const float spanY = 0.375f;     // world height of the texture (x spans -1..1)
        const float aa = 0.008f;        // edge softness

        for (int y = 0; y < H; y++)
        {
            for (int x = 0; x < W; x++)
            {
                float u = (x + 0.5f) / W * 2f - 1f;
                float v = (y + 0.5f) / H * spanY;

                // Curved band: thick in the middle, tapering to sharp ends
                float centerY = 0.20f - 0.17f * u * u;
                float halfT = 0.5f * 0.075f * Mathf.Pow(Mathf.Max(0f, 1f - u * u), 1.3f);
                float band = Mathf.Clamp01((halfT - Mathf.Abs(v - centerY)) / aa + 0.5f);

                // Small pointed tip in the middle (shows the exact direction)
                float tipW = 0.07f;
                float tipTop = centerY + 0.11f * Mathf.Max(0f, 1f - Mathf.Abs(u) / tipW);
                float tip = (Mathf.Abs(u) < tipW && v > centerY && v < tipTop)
                    ? Mathf.Clamp01((tipTop - v) / aa + 0.5f) : 0f;

                float a = Mathf.Max(band, tip);
                px[y * W + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        }

        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), 100f);
    }
}
