using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// =====================================================================
// MapView  =  the Map tab of the inventory
//
// Shows a top-down picture of the level with a gold arrow for you.
//   Move the map:   W A S D / arrow keys, or drag with the mouse
//   Zoom:           mouse wheel or + / -
//   Back to you:    C (or middle mouse)
// The picture is taken around what you're looking at, and a new one is
// taken automatically when you move the map past its edge, so every part
// of the level can be reached. Works in any scene, nothing to set up.
// =====================================================================

public class MapView : MonoBehaviour
{
    [SerializeField] private RawImage mapImage;
    [Tooltip("The 'you are here' arrow (a child of the map image).")]
    [SerializeField] private RectTransform playerMarker;
    [SerializeField] private TMP_Text regionText;
    [Tooltip("Parchment tint over the picture.")]
    [SerializeField] private Color tint = new Color(0.9f, 0.86f, 0.78f, 1f);
    [Tooltip("Extra border around the walkable area (fraction).")]
    [SerializeField] private float padding = 0.08f;
    [SerializeField] private int resolution = 4096;
    [Tooltip("Size (metres) of each photographed area. Smaller = sharper.")]
    [SerializeField] private float captureSize = 600f;

    [Header("Zoom")]
    [Tooltip("How many metres across the map shows when opened.")]
    [SerializeField] private float startViewWidth = 260f;
    [SerializeField] private float minViewWidth = 80f;
    [SerializeField] private float zoomStep = 1.25f;

    [Header("Moving the map")]
    [Tooltip("Keys move the map by this much of the view per second.")]
    [SerializeField] private float panSpeed = 0.8f;
    [SerializeField] private KeyCode recenterKey = KeyCode.C;

    private class MapData
    {
        public RenderTexture texture;
        public Rect world;   // x/z area the picture covers
    }

    // the latest picture per scene
    private static readonly Dictionary<string, MapData> cache = new Dictionary<string, MapData>();
    private MapData current;

    private Rect level;            // x/z bounds of the whole walkable level
    private bool haveLevel;
    private float viewWidth = -1f;
    private Vector2 pan;           // how far the view is moved away from the player (metres)
    private Vector3 lastMouse;
    private bool dragging;
    private float lastCapture = -10f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatic() { cache.Clear(); }

    private void OnEnable()
    {
        if (!Application.isPlaying) return;

        if (!haveLevel) haveLevel = FindLevelBounds(out level);
        pan = Vector2.zero; // always open on yourself

        string scene = SceneManager.GetActiveScene().name;
        cache.TryGetValue(scene, out current);

        if (mapImage != null)
        {
            var oldFitter = mapImage.GetComponent<AspectRatioFitter>();
            if (oldFitter != null) Destroy(oldFitter);
            // fill the whole map frame again
            RectTransform rt = mapImage.rectTransform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(6f, 6f); rt.offsetMax = new Vector2(-6f, -6f);
            mapImage.color = tint;
        }

        if (viewWidth < 0f) viewWidth = startViewWidth;
        if (regionText != null) regionText.text = scene;
        UpdateView();
    }

    private void Update()
    {
        if (!haveLevel) return;
        float dt = Time.unscaledDeltaTime;

        // ---- zoom: mouse wheel or + / -
        float wheel = Input.mouseScrollDelta.y;
        if (Input.GetKeyDown(KeyCode.Equals) || Input.GetKeyDown(KeyCode.KeypadPlus) || GameInput.PadDown(Act.ZoomIn)) wheel = 1f;
        if (Input.GetKeyDown(KeyCode.Minus) || Input.GetKeyDown(KeyCode.KeypadMinus) || GameInput.PadDown(Act.ZoomOut)) wheel = -1f;
        if (wheel > 0f) viewWidth /= zoomStep;
        if (wheel < 0f) viewWidth *= zoomStep;
        viewWidth = Mathf.Clamp(viewWidth, minViewWidth, Mathf.Min(captureSize, Mathf.Max(level.width, level.height)));

        // ---- move: WASD / arrows
        Vector2 move = Vector2.zero;
        if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) move.y += 1f;
        if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) move.y -= 1f;
        if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) move.x += 1f;
        if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) move.x -= 1f;
        move += GameInput.PadStick();   // controller: left stick pans
        if (move != Vector2.zero) pan += move.normalized * viewWidth * panSpeed * dt;

        // ---- move: drag with the mouse
        if (Input.GetMouseButtonDown(0) && mapImage != null &&
            RectTransformUtility.RectangleContainsScreenPoint(mapImage.rectTransform, Input.mousePosition, null))
        {
            dragging = true;
            lastMouse = Input.mousePosition;
        }
        if (!Input.GetMouseButton(0)) dragging = false;
        if (dragging && mapImage != null)
        {
            Vector3 delta = Input.mousePosition - lastMouse;
            lastMouse = Input.mousePosition;
            Canvas canvas = mapImage.canvas;
            float scale = canvas != null ? canvas.scaleFactor : 1f;
            float metresPerPixel = viewWidth / Mathf.Max(1f, mapImage.rectTransform.rect.width * scale);
            pan -= new Vector2(delta.x, delta.y) * metresPerPixel;
        }

        // ---- back to the player
        if (GameInput.Down(recenterKey, Act.Recenter) || Input.GetMouseButtonDown(2)) pan = Vector2.zero;

        UpdateView();
    }

    // =================================================================

    /// Shows a window of the map (panel-shaped) and places the arrow.
    private void UpdateView()
    {
        if (mapImage == null || !haveLevel) return;

        Rect area = mapImage.rectTransform.rect;
        float aspect = area.height > 1f ? area.width / area.height : 1f;

        float w = Mathf.Min(viewWidth, captureSize);
        float h = w / aspect;
        if (h > captureSize) { h = captureSize; w = h * aspect; }

        GameObject p = GameObject.FindGameObjectWithTag("Player");
        Vector3 pos = p != null ? p.transform.position : new Vector3(level.center.x, 0f, level.center.y);

        // where we look: the player + how far you moved the map, kept inside the level
        Vector2 centre = new Vector2(pos.x, pos.z) + pan;
        centre.x = Mathf.Clamp(centre.x, level.xMin + w * 0.5f, Mathf.Max(level.xMin + w * 0.5f, level.xMax - w * 0.5f));
        centre.y = Mathf.Clamp(centre.y, level.yMin + h * 0.5f, Mathf.Max(level.yMin + h * 0.5f, level.yMax - h * 0.5f));
        pan = centre - new Vector2(pos.x, pos.z); // don't let the pan run past the level's edge

        Rect view = new Rect(centre.x - w * 0.5f, centre.y - h * 0.5f, w, h);

        // need a (new) picture? the view must lie inside the photographed area
        bool inside = current != null && current.texture != null &&
                      view.xMin >= current.world.xMin - 0.01f && view.xMax <= current.world.xMax + 0.01f &&
                      view.yMin >= current.world.yMin - 0.01f && view.yMax <= current.world.yMax + 0.01f;
        if (!inside && Time.unscaledTime - lastCapture > 0.15f)
        {
            if (current != null && current.texture != null) current.texture.Release();
            current = Capture(centre);
            lastCapture = Time.unscaledTime;
            if (current != null) cache[SceneManager.GetActiveScene().name] = current;
        }
        if (current == null) return;

        mapImage.texture = current.texture;
        Rect world = current.world;
        mapImage.uvRect = new Rect((view.xMin - world.xMin) / world.width, (view.yMin - world.yMin) / world.height,
                                   w / world.width, h / world.height);

        if (playerMarker == null) return;
        bool onMap = p != null && view.Contains(new Vector2(pos.x, pos.z));
        playerMarker.gameObject.SetActive(onMap);
        if (!onMap) return;

        playerMarker.anchorMin = playerMarker.anchorMax = new Vector2(0.5f, 0.5f);
        playerMarker.anchoredPosition = new Vector2((pos.x - centre.x) / w * area.width, (pos.z - centre.y) / h * area.height);
        playerMarker.localRotation = Quaternion.Euler(0f, 0f, -p.transform.eulerAngles.y); // map up = world forward (+Z)
    }

    private bool FindLevelBounds(out Rect bounds)
    {
        bounds = new Rect();
        NavMeshTriangulation tri = NavMesh.CalculateTriangulation();
        if (tri.vertices == null || tri.vertices.Length == 0) return false;

        Bounds b = new Bounds(tri.vertices[0], Vector3.zero);
        foreach (Vector3 v in tri.vertices) b.Encapsulate(v);
        float px = b.size.x * padding, pz = b.size.z * padding;
        bounds = new Rect(b.min.x - px, b.min.z - pz, b.size.x + px * 2f, b.size.z + pz * 2f);
        levelMinY = b.min.y;
        levelMaxY = b.max.y;
        return true;
    }

    private float levelMinY, levelMaxY;

    // =================================================================
    // the top-down picture of a square area
    // =================================================================

    private MapData Capture(Vector2 around)
    {
        float size = captureSize;
        Rect world = new Rect(around.x - size * 0.5f, around.y - size * 0.5f, size, size);

        var rt = new RenderTexture(resolution, resolution, 24, RenderTextureFormat.ARGB32) { name = "Level Map", antiAliasing = 2 };
        rt.Create();

        var go = new GameObject("Map Camera");
        var cam = go.AddComponent<Camera>();
        cam.enabled = false;
        cam.orthographic = true;
        cam.orthographicSize = size * 0.5f;
        cam.aspect = 1f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.08f, 0.07f, 0.06f, 1f);
        cam.transform.position = new Vector3(world.center.x, levelMaxY + 200f, world.center.y);
        cam.transform.rotation = Quaternion.Euler(90f, 0f, 0f);   // looking straight down, +Z is up on the picture
        cam.nearClipPlane = 1f;
        cam.farClipPlane = (levelMaxY - levelMinY) + 600f;
        cam.targetTexture = rt;

        // no fog / shadows, a little extra light from above so the map isn't dark
        bool fog = RenderSettings.fog;
        float shadowDistance = QualitySettings.shadowDistance;
        float ambient = RenderSettings.ambientIntensity;
        Color ambientLight = RenderSettings.ambientLight;
        RenderSettings.fog = false;
        QualitySettings.shadowDistance = 0f;
        RenderSettings.ambientIntensity = Mathf.Max(ambient, 1.05f);
        RenderSettings.ambientLight = ambientLight * 1.15f;

        // full detail for the shot: terrain uses its real textures (not the far 'basemap'), no low LODs
        float lodBias = QualitySettings.lodBias;
        int maxLod = QualitySettings.maximumLODLevel;
        QualitySettings.lodBias = 100f;
        QualitySettings.maximumLODLevel = 0;
        var terrains = Terrain.activeTerrains;
        var basemap = new float[terrains.Length];
        var pixelError = new float[terrains.Length];
        for (int i = 0; i < terrains.Length; i++)
        {
            basemap[i] = terrains[i].basemapDistance;
            pixelError[i] = terrains[i].heightmapPixelError;
            terrains[i].basemapDistance = 100000f;
            terrains[i].heightmapPixelError = 1f;
        }

        var sunGO = new GameObject("Map Light");
        var sun = sunGO.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.color = new Color(1f, 0.95f, 0.86f);
        sun.intensity = 0.55f;
        sun.shadows = LightShadows.None;
        sunGO.transform.rotation = Quaternion.Euler(70f, 30f, 0f);

        cam.Render();

        DestroyImmediate(sunGO);
        QualitySettings.lodBias = lodBias;
        QualitySettings.maximumLODLevel = maxLod;
        for (int i = 0; i < terrains.Length; i++)
        {
            terrains[i].basemapDistance = basemap[i];
            terrains[i].heightmapPixelError = pixelError[i];
        }
        RenderSettings.fog = fog;
        QualitySettings.shadowDistance = shadowDistance;
        RenderSettings.ambientIntensity = ambient;
        RenderSettings.ambientLight = ambientLight;
        cam.targetTexture = null;
        Destroy(go);

        return new MapData { texture = rt, world = world };
    }
}
