using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// =====================================================================
// LightPortalBuilder  =  Tools > Level 1
//
//   Build temple rays + door portal   builds everything inside the Level 1 scene
//   Preview ... ON / OFF               shows the effects in the editor without playing
//
// What it builds (all inside Level 1, saved with the scene):
//   "Temple Rays"  rays out of EVERY hole of the lattice cage + lights inside the library.
//                  They appear when the boss dies (TempleRaysController).
//   "Door Portal"  a portal of light in the doorway with rays fanning into the hall.
//                  It appears when DoorLock opens the door; walking into it loads Demo Red
//                  and puts the Player on the Cube there (DoorPortal + SceneTransition).
//
// The holes are found from the panel meshes themselves: each panel is drawn into a grid and
// every closed empty area (a diamond) becomes one ray.
// It only touches the Level 1 scene. Other open scenes (like Demo Red) are never saved.
// =====================================================================

public static class LightPortalBuilder
{
    private const string Level1Path = "Assets/Project/Scenes/Level 1.unity";
    private const string DemoRedPath = "Assets/TIme sanctuary/Red Dungeon/Demo Red.unity";
    private const string OutFolder = "Assets/Project/VFX/LightRays";

    private const string RaysRootName = "Temple Rays";
    private const string PortalRootName = "Door Portal";

    private const int MaxHoleBeams = 2600;


    // ---------------------------------------------------------------
    // MENU
    // ---------------------------------------------------------------

    [MenuItem("Tools/Level 1/Build temple rays + door portal")]
    public static void Build()
    {
        if (EditorApplication.isPlaying || EditorApplication.isCompiling)
        {
            Debug.LogError("LightPortalBuilder: stop Play mode and wait for compiling first.");
            return;
        }

        EnsureFolder(OutFolder);

        Scene level1 = SceneManager.GetSceneByPath(Level1Path);

        if (!level1.isLoaded)
            level1 = EditorSceneManager.OpenScene(Level1Path, OpenSceneMode.Additive);

        Scene previousActive = SceneManager.GetActiveScene();

        // new objects go into the ACTIVE scene, so make Level 1 active while building
        SceneManager.SetActiveScene(level1);

        try
        {
            BuildInto(level1);
        }
        finally
        {
            if (previousActive.isLoaded)
                SceneManager.SetActiveScene(previousActive);
        }
    }

    [MenuItem("Tools/Level 1/Preview boss-dead rays ON")]
    public static void PreviewRaysOn()
    {
        PreviewRays(1f);
    }

    [MenuItem("Tools/Level 1/Preview boss-dead rays OFF")]
    public static void PreviewRaysOff()
    {
        PreviewRays(0f);
    }

    [MenuItem("Tools/Level 1/Preview door portal ON")]
    public static void PreviewPortalOn()
    {
        PreviewPortal(1f);
    }

    [MenuItem("Tools/Level 1/Preview door portal OFF")]
    public static void PreviewPortalOff()
    {
        PreviewPortal(0f);
    }

    private static void PreviewRays(float value)
    {
        TempleRaysController controller = Object.FindFirstObjectByType<TempleRaysController>();

        if (controller == null)
        {
            Debug.LogError("LightPortalBuilder: no TempleRaysController found. Build first.");
            return;
        }

        controller.SetPreview(value);

        EditorSceneManager.MarkSceneDirty(controller.gameObject.scene);
    }

    private static void PreviewPortal(float value)
    {
        DoorPortal portal = Object.FindFirstObjectByType<DoorPortal>();

        if (portal == null)
        {
            Debug.LogError("LightPortalBuilder: no DoorPortal found. Build first.");
            return;
        }

        portal.SetPreview(value);

        EditorSceneManager.MarkSceneDirty(portal.gameObject.scene);
    }


    // ---------------------------------------------------------------
    // BUILD
    // ---------------------------------------------------------------

    private static void BuildInto(Scene level1)
    {
        // ---- things we need from the scene ----
        GameObject bossObject = FindObject(level1, "Boss 1");
        GameObject doorObject = FindObject(level1, "Door locked");
        GameObject cubeObject = FindRoot(level1, "Cube");

        if (bossObject == null || doorObject == null)
        {
            Debug.LogError("LightPortalBuilder: 'Boss 1' or 'Door locked' not found in Level 1.");
            return;
        }

        BossHealth bossHealth = bossObject.GetComponent<BossHealth>();
        DoorLock doorLock = doorObject.GetComponent<DoorLock>();

        if (bossHealth == null || doorLock == null)
        {
            Debug.LogError("LightPortalBuilder: Boss 1 has no BossHealth or the door has no DoorLock.");
            return;
        }

        // ---- the doorway (the white Cube is the placeholder of the portal) ----
        Bounds doorway;

        if (cubeObject != null && cubeObject.GetComponent<Renderer>() != null)
            doorway = cubeObject.GetComponent<Renderer>().bounds;
        else
            doorway = doorObject.GetComponent<Renderer>().bounds;

        Vector3 doorCenter = doorway.center;

        Vector3 hallSide = bossObject.transform.position;

        Vector3 inward = new Vector3(doorCenter.x - hallSide.x, 0f, doorCenter.z - hallSide.z);

        if (inward.sqrMagnitude < 0.01f)
            inward = Vector3.right;

        inward.Normalize();

        Vector3 west = -inward;

        Vector3 lateral = Vector3.Cross(Vector3.up, inward);

        // the library behind the lattice
        Vector3 interior = doorCenter + inward * 5.5f + Vector3.up * 0.6f;

        // ---- remove an older build ----
        DestroyRoot(level1, RaysRootName);
        DestroyRoot(level1, PortalRootName);

        // ---- textures and materials ----
        Texture2D rayTexture = MakeRayTexture(OutFolder + "/ray_soft.png");
        Texture2D glowTexture = MakeGlowTexture(OutFolder + "/glow_radial.png");

        Material holeRayMaterial = MakeAdditiveMaterial(OutFolder + "/TempleHoleRays.mat", rayTexture);
        Material doorRayMaterial = MakeAdditiveMaterial(OutFolder + "/DoorPortalRays.mat", rayTexture);
        Material doorGlowMaterial = MakeAdditiveMaterial(OutFolder + "/DoorPortalGlow.mat", glowTexture);
        Material doorCoreMaterial = MakeAdditiveMaterial(OutFolder + "/DoorPortalCore.mat", null);

        // =============================================================
        // 1) RAYS OUT OF EVERY LATTICE HOLE
        // =============================================================
        List<MeshRenderer> panels = FindPanels(level1);

        List<Hole> holes = new List<Hole>();

        foreach (MeshRenderer panel in panels)
        {
            int before = holes.Count;

            holes.AddRange(FindHoles(panel, interior));

            Debug.Log("LightPortalBuilder: " + panel.name + " -> " + (holes.Count - before) + " holes");
        }

        System.Random random = new System.Random(20261116);

        BeamMesh holeBeams = new BeamMesh();

        float keep = holes.Count > MaxHoleBeams ? (float)MaxHoleBeams / holes.Count : 1f;

        int beamCount = 0;

        foreach (Hole hole in holes)
        {
            if (random.NextDouble() > keep)
                continue;

            float sizeNorm = Mathf.Clamp01(Mathf.Max(hole.w, hole.h) / 0.15f);

            float length = Mathf.Lerp(1.0f, 4.2f, Mathf.Pow((float)random.NextDouble(), 1.4f)) * Mathf.Lerp(0.8f, 1.2f, sizeNorm);

            float yaw = ((float)random.NextDouble() * 2f - 1f) * 7f;

            float pitch = ((float)random.NextDouble() * 2f - 1f) * 4f - 2f;

            Vector3 horizontal = Vector3.Cross(Vector3.up, hole.normal).normalized;

            Vector3 direction = (Quaternion.AngleAxis(yaw, Vector3.up) * Quaternion.AngleAxis(pitch, horizontal) * hole.normal).normalized;

            float alpha = Mathf.Lerp(0.30f, 0.70f, sizeNorm);

            Color color = Color.Lerp(new Color(1f, 0.72f, 0.36f, alpha), new Color(1f, 0.9f, 0.62f, alpha), (float)random.NextDouble());

            holeBeams.AddBeam(
                hole.pos + hole.normal * 0.01f,
                direction,
                hole.right,
                hole.up,
                Mathf.Max(0.04f, hole.w * 0.9f),
                Mathf.Max(0.04f, hole.h * 0.7f),
                length,
                1.5f,
                color);

            beamCount++;
        }

        Mesh holeMesh = SaveMesh(holeBeams.ToMesh("TempleHoleRays"), OutFolder + "/TempleHoleRays.asset");

        GameObject raysRoot = new GameObject(RaysRootName);

        GameObject holeRaysObject = new GameObject("Hole Rays (every hole of the lattice)");
        holeRaysObject.transform.SetParent(raysRoot.transform, false);
        holeRaysObject.AddComponent<MeshFilter>().sharedMesh = holeMesh;
        MeshRenderer holeRaysRenderer = holeRaysObject.AddComponent<MeshRenderer>();
        ConfigureEffectRenderer(holeRaysRenderer, holeRayMaterial);

        // lights inside the library: they shine through the holes onto the hall
        List<Light> libraryLights = new List<Light>();
        List<float> libraryIntensity = new List<float>();

        AddLight(raysRoot.transform, "Library Light 1 (main, casts lattice shadows)", interior, 3.4f, 13f, new Color(1f, 0.82f, 0.5f), true, libraryLights, libraryIntensity);
        AddLight(raysRoot.transform, "Library Light 2 (upper floor)", interior + Vector3.up * 3.8f - inward * 1.5f, 2.2f, 12f, new Color(1f, 0.85f, 0.55f), false, libraryLights, libraryIntensity);
        AddLight(raysRoot.transform, "Library Light 3 (side)", interior + lateral * 3.8f - inward * 2f - Vector3.up * 0.3f, 2.2f, 12f, new Color(1f, 0.82f, 0.5f), false, libraryLights, libraryIntensity);
        AddLight(raysRoot.transform, "Library Light 4 (side)", interior - lateral * 3.8f - inward * 2f - Vector3.up * 0.3f, 2.2f, 12f, new Color(1f, 0.82f, 0.5f), false, libraryLights, libraryIntensity);

        TempleRaysController raysController = raysRoot.AddComponent<TempleRaysController>();

        SerializedObject raysSo = new SerializedObject(raysController);
        raysSo.FindProperty("boss").objectReferenceValue = bossHealth;
        raysSo.FindProperty("rayStrength").floatValue = 0.9f;
        SetObjectArray(raysSo.FindProperty("rayRenderers"), new Object[] { holeRaysRenderer });
        SetObjectArray(raysSo.FindProperty("lights"), libraryLights.ToArray());
        SetFloatArray(raysSo.FindProperty("lightTargetIntensity"), libraryIntensity.ToArray());
        raysSo.ApplyModifiedPropertiesWithoutUndo();

        // =============================================================
        // 2) THE PORTAL IN THE DOORWAY
        // =============================================================
        GameObject portalRoot = new GameObject(PortalRootName);

        float doorWidth = Mathf.Max(doorway.size.z, doorway.size.x) > 0.5f ? Mathf.Max(doorway.size.x, doorway.size.z) : 1.2f;
        float doorHeight = doorway.size.y;

        // a) the white doorway itself
        Mesh coreMesh = SaveMesh(MakeQuad("PortalCore", doorCenter + west * 0.04f, lateral, Vector3.up, doorWidth, doorHeight), OutFolder + "/PortalCore.asset");

        GameObject core = new GameObject("Portal Core (white doorway)");
        core.transform.SetParent(portalRoot.transform, false);
        core.AddComponent<MeshFilter>().sharedMesh = coreMesh;
        MeshRenderer coreRenderer = core.AddComponent<MeshRenderer>();
        ConfigureEffectRenderer(coreRenderer, doorCoreMaterial);

        // b) the halo around it
        Mesh haloMesh = SaveMesh(MakeQuad("PortalHalo", doorCenter + west * 0.5f, lateral, Vector3.up, doorWidth * 5.5f, doorHeight * 2.3f), OutFolder + "/PortalHalo.asset");

        GameObject halo = new GameObject("Portal Halo");
        halo.transform.SetParent(portalRoot.transform, false);
        halo.AddComponent<MeshFilter>().sharedMesh = haloMesh;
        MeshRenderer haloRenderer = halo.AddComponent<MeshRenderer>();
        ConfigureEffectRenderer(haloRenderer, doorGlowMaterial);

        // c) rays fanning out of the doorway into the hall
        BeamMesh fan = new BeamMesh();

        Vector3 westHorizontal = Vector3.Cross(Vector3.up, west).normalized;

        for (int i = 0; i < 84; i++)
        {
            bool soft = i >= 70;

            float yawRoll = ((float)random.NextDouble() + (float)random.NextDouble() - 1f);

            float pitchRoll = ((float)random.NextDouble() + (float)random.NextDouble() - 1f);

            float yaw = yawRoll * 55f;

            float pitch = pitchRoll * 24f;

            Vector3 direction = (Quaternion.AngleAxis(yaw, Vector3.up) * Quaternion.AngleAxis(pitch, westHorizontal) * west).normalized;

            Vector3 origin = doorCenter + west * 0.06f
                + Vector3.up * (((float)random.NextDouble() * 2f - 1f) * doorHeight * 0.45f)
                + lateral * (((float)random.NextDouble() * 2f - 1f) * doorWidth * 0.42f);

            float centerBonus = 1f - Mathf.Abs(yawRoll);

            float length = soft
                ? Mathf.Lerp(6f, 11f, (float)random.NextDouble())
                : Mathf.Lerp(3f, 12f, Mathf.Clamp01((float)random.NextDouble() * 0.6f + centerBonus * 0.5f));

            float width = soft
                ? Mathf.Lerp(0.5f, 1.2f, (float)random.NextDouble())
                : Mathf.Lerp(0.06f, 0.32f, (float)random.NextDouble());

            float alpha = soft ? Mathf.Lerp(0.25f, 0.45f, (float)random.NextDouble()) : Mathf.Lerp(0.55f, 1f, (float)random.NextDouble());

            Color color = Color.Lerp(new Color(1f, 0.9f, 0.62f, alpha), new Color(1f, 0.98f, 0.88f, alpha), (float)random.NextDouble());

            Vector3 sideA = Vector3.Cross(Vector3.up, direction).normalized;

            Vector3 sideB = Vector3.Cross(direction, sideA).normalized;

            fan.AddBeam(origin, direction, sideA, sideB, width, width * 0.8f, length, soft ? 2.2f : 1.6f, color);
        }

        Mesh fanMesh = SaveMesh(fan.ToMesh("PortalRays"), OutFolder + "/PortalRays.asset");

        GameObject rays = new GameObject("Portal Rays");
        rays.transform.SetParent(portalRoot.transform, false);
        rays.AddComponent<MeshFilter>().sharedMesh = fanMesh;
        MeshRenderer raysRenderer = rays.AddComponent<MeshRenderer>();
        ConfigureEffectRenderer(raysRenderer, doorRayMaterial);

        // d) light that spills into the hall
        List<Light> portalLights = new List<Light>();
        List<float> portalIntensity = new List<float>();

        AddLight(portalRoot.transform, "Portal Light", doorCenter + west * 0.8f, 7f, 18f, new Color(1f, 0.93f, 0.78f), false, portalLights, portalIntensity);

        // e) the trigger: walk into the light
        GameObject triggerObject = new GameObject("Portal Trigger (walk into the light)");
        triggerObject.transform.SetParent(portalRoot.transform, false);
        triggerObject.transform.position = doorCenter + west * 0.05f;

        BoxCollider box = triggerObject.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.size = new Vector3(Mathf.Abs(inward.x) > 0.5f ? 0.9f : doorWidth, doorHeight, Mathf.Abs(inward.x) > 0.5f ? doorWidth : 0.9f);

        DoorPortal portal = triggerObject.AddComponent<DoorPortal>();

        SerializedObject portalSo = new SerializedObject(portal);
        portalSo.FindProperty("door").objectReferenceValue = doorLock;
        portalSo.FindProperty("coreRenderer").objectReferenceValue = coreRenderer;
        SetObjectArray(portalSo.FindProperty("glowRenderers"), new Object[] { haloRenderer, raysRenderer });
        SetObjectArray(portalSo.FindProperty("lights"), portalLights.ToArray());
        SetFloatArray(portalSo.FindProperty("lightTargetIntensity"), portalIntensity.ToArray());
        portalSo.FindProperty("targetScene").stringValue = "Demo Red";
        portalSo.FindProperty("spawnObjectName").stringValue = "Cube";
        portalSo.ApplyModifiedPropertiesWithoutUndo();

        // everything starts hidden
        raysController.SetPreview(0f);
        portal.SetPreview(0f);

        // ---- the old white placeholder cube is replaced by the portal ----
        if (cubeObject != null)
            cubeObject.SetActive(false);

        // ---- Demo Red must be in Build Settings or the game cannot load it ----
        bool addedToBuild = AddToBuildSettings(DemoRedPath);

        // ---- save Level 1 only ----
        EditorSceneManager.MarkSceneDirty(level1);
        EditorSceneManager.SaveScene(level1);

        AssetDatabase.SaveAssets();

        Debug.Log("LightPortalBuilder: DONE. Panels: " + panels.Count + " | holes found: " + holes.Count + " | rays built: " + beamCount +
                  " | Demo Red " + (addedToBuild ? "added to Build Settings" : "was already in Build Settings") + " | Level 1 saved.");
    }


    // ---------------------------------------------------------------
    // FINDING THE LATTICE PANELS AND THEIR HOLES
    // ---------------------------------------------------------------

    private struct Hole
    {
        public Vector3 pos;
        public Vector3 normal;
        public Vector3 right;
        public Vector3 up;
        public float w;
        public float h;
    }

    private static List<MeshRenderer> FindPanels(Scene scene)
    {
        List<MeshRenderer> result = new List<MeshRenderer>();

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (MeshRenderer renderer in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!renderer.name.Contains("DecoPanel"))
                    continue;

                Vector3 c = renderer.bounds.center;

                // the lattice cage around the door
                if (c.x < 222f || c.x > 240f || c.z < -163f || c.z > -140f || c.y < 39f || c.y > 52f)
                    continue;

                result.Add(renderer);
            }
        }

        return result;
    }

    // Draws the panel mesh into a grid (1 cm cells). Every closed empty area = one hole.
    private static List<Hole> FindHoles(MeshRenderer panel, Vector3 interior)
    {
        List<Hole> result = new List<Hole>();

        MeshFilter filter = panel.GetComponent<MeshFilter>();

        if (filter == null || filter.sharedMesh == null)
            return result;

        Mesh mesh = filter.sharedMesh;

        Transform t = panel.transform;

        Bounds b = mesh.bounds;

        // the thin axis of these panels is local Z. The outward side is the one facing away from the library.
        float side = Vector3.Dot(t.forward, panel.bounds.center - interior) >= 0f ? 1f : -1f;

        Vector3 normal = (t.forward * side).normalized;

        const float cell = 0.01f;

        int gw = Mathf.CeilToInt(b.size.x / cell) + 2;
        int gh = Mathf.CeilToInt(b.size.y / cell) + 2;

        bool[] covered = new bool[gw * gh];

        Vector3[] vertices = mesh.vertices;
        int[] triangles = mesh.triangles;

        float ox = b.min.x;
        float oy = b.min.y;

        for (int i = 0; i < triangles.Length; i += 3)
        {
            Vector3 va = vertices[triangles[i]];
            Vector3 vb = vertices[triangles[i + 1]];
            Vector3 vc = vertices[triangles[i + 2]];

            Vector2 a = new Vector2((va.x - ox) / cell, (va.y - oy) / cell);
            Vector2 bb = new Vector2((vb.x - ox) / cell, (vb.y - oy) / cell);
            Vector2 c = new Vector2((vc.x - ox) / cell, (vc.y - oy) / cell);

            float area = (bb.x - a.x) * (c.y - a.y) - (c.x - a.x) * (bb.y - a.y);

            // edge-on triangles (the sides of the bars) have no area when seen from the front
            if (Mathf.Abs(area) < 1e-4f)
                continue;

            int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(bb.x, c.x))));
            int x1 = Mathf.Min(gw - 1, Mathf.CeilToInt(Mathf.Max(a.x, Mathf.Max(bb.x, c.x))));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, Mathf.Min(bb.y, c.y))));
            int y1 = Mathf.Min(gh - 1, Mathf.CeilToInt(Mathf.Max(a.y, Mathf.Max(bb.y, c.y))));

            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    if (PointInTriangle(new Vector2(x + 0.5f, y + 0.5f), a, bb, c))
                        covered[y * gw + x] = true;
                }
            }
        }

        // flood fill the empty cells
        bool[] visited = new bool[gw * gh];

        Stack<int> stack = new Stack<int>();

        Vector3 scale = t.lossyScale;

        for (int start = 0; start < covered.Length; start++)
        {
            if (covered[start] || visited[start])
                continue;

            int count = 0;
            int minX = gw, maxX = -1, minY = gh, maxY = -1;
            long sumX = 0, sumY = 0;
            bool touchesBorder = false;

            stack.Push(start);
            visited[start] = true;

            while (stack.Count > 0)
            {
                int index = stack.Pop();

                int x = index % gw;
                int y = index / gw;

                count++;
                sumX += x;
                sumY += y;

                if (x < minX) minX = x;
                if (x > maxX) maxX = x;
                if (y < minY) minY = y;
                if (y > maxY) maxY = y;

                if (x <= 1 || y <= 1 || x >= gw - 2 || y >= gh - 2)
                    touchesBorder = true;

                TryPush(stack, covered, visited, gw, gh, x - 1, y);
                TryPush(stack, covered, visited, gw, gh, x + 1, y);
                TryPush(stack, covered, visited, gw, gh, x, y - 1);
                TryPush(stack, covered, visited, gw, gh, x, y + 1);
            }

            // the outside of the panel and tiny gaps are not holes
            if (touchesBorder || count < 9)
                continue;

            float widthLocal = (maxX - minX + 1) * cell;
            float heightLocal = (maxY - minY + 1) * cell;

            if (widthLocal > 0.6f || heightLocal > 0.6f)
                continue;

            float cx = (sumX / (float)count + 0.5f) * cell + ox;
            float cy = (sumY / (float)count + 0.5f) * cell + oy;

            Vector3 local = new Vector3(cx, cy, b.center.z + b.extents.z * side);

            Hole hole = new Hole();

            hole.pos = t.TransformPoint(local);
            hole.normal = normal;
            hole.right = t.right.normalized;
            hole.up = t.up.normalized;
            hole.w = widthLocal * Mathf.Abs(scale.x);
            hole.h = heightLocal * Mathf.Abs(scale.y);

            result.Add(hole);
        }

        return result;
    }

    private static void TryPush(Stack<int> stack, bool[] covered, bool[] visited, int gw, int gh, int x, int y)
    {
        if (x < 0 || y < 0 || x >= gw || y >= gh)
            return;

        int index = y * gw + x;

        if (covered[index] || visited[index])
            return;

        visited[index] = true;

        stack.Push(index);
    }

    private static bool PointInTriangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
    {
        float d1 = Cross(p, a, b);
        float d2 = Cross(p, b, c);
        float d3 = Cross(p, c, a);

        bool hasNegative = d1 < 0f || d2 < 0f || d3 < 0f;
        bool hasPositive = d1 > 0f || d2 > 0f || d3 > 0f;

        return !(hasNegative && hasPositive);
    }

    private static float Cross(Vector2 p, Vector2 a, Vector2 b)
    {
        return (p.x - b.x) * (a.y - b.y) - (a.x - b.x) * (p.y - b.y);
    }


    // ---------------------------------------------------------------
    // MESH HELPERS
    // ---------------------------------------------------------------

    private class BeamMesh
    {
        public readonly List<Vector3> vertices = new List<Vector3>();
        public readonly List<Color> colors = new List<Color>();
        public readonly List<Vector2> uvs = new List<Vector2>();
        public readonly List<int> triangles = new List<int>();

        // two crossed quads, so the beam looks like a shaft from every side
        public void AddBeam(Vector3 origin, Vector3 direction, Vector3 sideA, Vector3 sideB, float widthA, float widthB, float length, float spread, Color color)
        {
            AddQuad(origin, direction, sideA, widthA, length, spread, color);
            AddQuad(origin, direction, sideB, widthB, length, spread, color);
        }

        private void AddQuad(Vector3 origin, Vector3 direction, Vector3 side, float width, float length, float spread, Color color)
        {
            int i = vertices.Count;

            Vector3 tip = origin + direction * length;

            float half = width * 0.5f;

            vertices.Add(origin - side * half);
            vertices.Add(origin + side * half);
            vertices.Add(tip - side * half * spread);
            vertices.Add(tip + side * half * spread);

            Color end = color;
            end.a = 0f;

            colors.Add(color);
            colors.Add(color);
            colors.Add(end);
            colors.Add(end);

            uvs.Add(new Vector2(0f, 0f));
            uvs.Add(new Vector2(1f, 0f));
            uvs.Add(new Vector2(0f, 1f));
            uvs.Add(new Vector2(1f, 1f));

            triangles.Add(i);
            triangles.Add(i + 2);
            triangles.Add(i + 1);
            triangles.Add(i + 1);
            triangles.Add(i + 2);
            triangles.Add(i + 3);
        }

        public Mesh ToMesh(string meshName)
        {
            Mesh mesh = new Mesh();

            mesh.name = meshName;
            mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();

            return mesh;
        }
    }

    // a quad that can be seen from both sides, in world coordinates
    private static Mesh MakeQuad(string meshName, Vector3 center, Vector3 right, Vector3 up, float width, float height)
    {
        Vector3 r = right.normalized * width * 0.5f;
        Vector3 u = up.normalized * height * 0.5f;

        Mesh mesh = new Mesh();

        mesh.name = meshName;

        mesh.vertices = new Vector3[] { center - r - u, center + r - u, center - r + u, center + r + u };

        mesh.uv = new Vector2[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };

        mesh.colors = new Color[] { Color.white, Color.white, Color.white, Color.white };

        mesh.triangles = new int[] { 0, 2, 1, 1, 2, 3, 0, 1, 2, 1, 3, 2 };

        mesh.RecalculateBounds();

        return mesh;
    }

    private static Mesh SaveMesh(Mesh mesh, string path)
    {
        AssetDatabase.DeleteAsset(path);

        AssetDatabase.CreateAsset(mesh, path);

        return AssetDatabase.LoadAssetAtPath<Mesh>(path);
    }


    // ---------------------------------------------------------------
    // TEXTURES AND MATERIALS
    // ---------------------------------------------------------------

    // soft edges left and right: bright in the middle, transparent at the sides
    private static Texture2D MakeRayTexture(string path)
    {
        int w = 64;
        int h = 8;

        Texture2D texture = new Texture2D(w, h, TextureFormat.RGBA32, false);

        for (int x = 0; x < w; x++)
        {
            float u = (x + 0.5f) / w;

            float a = Mathf.Pow(Mathf.Sin(Mathf.PI * u), 1.6f);

            for (int y = 0; y < h; y++)
                texture.SetPixel(x, y, new Color(1f, 1f, 1f, a));
        }

        texture.Apply();

        return SaveTexture(texture, path);
    }

    // round soft glow
    private static Texture2D MakeGlowTexture(string path)
    {
        int size = 128;

        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f;
                float dy = (y + 0.5f) / size * 2f - 1f;

                float r = Mathf.Sqrt(dx * dx + dy * dy);

                float a = Mathf.Pow(Mathf.Clamp01(1f - r), 2.2f);

                texture.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }

        texture.Apply();

        return SaveTexture(texture, path);
    }

    private static Texture2D SaveTexture(Texture2D texture, string path)
    {
        File.WriteAllBytes(path, texture.EncodeToPNG());

        Object.DestroyImmediate(texture);

        AssetDatabase.ImportAsset(path);

        TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);

        importer.wrapMode = TextureWrapMode.Clamp;
        importer.alphaIsTransparency = true;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.SaveAndReimport();

        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    private static Material MakeAdditiveMaterial(string path, Texture2D texture)
    {
        Shader shader = Shader.Find("Legacy Shaders/Particles/Additive");

        if (shader == null)
            shader = Shader.Find("Mobile/Particles/Additive");

        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);

        if (material == null)
        {
            material = new Material(shader);

            AssetDatabase.CreateAsset(material, path);
        }
        else
        {
            material.shader = shader;
        }

        if (texture != null)
            material.SetTexture("_MainTex", texture);

        material.SetColor("_TintColor", new Color(0.5f, 0.5f, 0.5f, 0.5f));

        EditorUtility.SetDirty(material);

        return material;
    }


    // ---------------------------------------------------------------
    // SCENE HELPERS
    // ---------------------------------------------------------------

    private static void ConfigureEffectRenderer(MeshRenderer renderer, Material material)
    {
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
    }

    private static void AddLight(Transform parent, string lightName, Vector3 position, float intensity, float range, Color color, bool shadows, List<Light> lights, List<float> intensities)
    {
        GameObject lightObject = new GameObject(lightName);

        lightObject.transform.SetParent(parent, false);
        lightObject.transform.position = position;

        Light light = lightObject.AddComponent<Light>();

        light.type = LightType.Point;
        light.color = color;
        light.range = range;
        light.intensity = 0f;
        light.shadows = shadows ? LightShadows.Soft : LightShadows.None;
        light.enabled = false;

        lights.Add(light);
        intensities.Add(intensity);
    }

    private static void SetObjectArray(SerializedProperty property, Object[] values)
    {
        property.arraySize = values.Length;

        for (int i = 0; i < values.Length; i++)
            property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
    }

    private static void SetFloatArray(SerializedProperty property, float[] values)
    {
        property.arraySize = values.Length;

        for (int i = 0; i < values.Length; i++)
            property.GetArrayElementAtIndex(i).floatValue = values[i];
    }

    private static GameObject FindRoot(Scene scene, string objectName)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name == objectName)
                return root;
        }

        return null;
    }

    private static GameObject FindObject(Scene scene, string objectName)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name == objectName)
                return root;

            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == objectName)
                    return t.gameObject;
            }
        }

        return null;
    }

    private static void DestroyRoot(Scene scene, string objectName)
    {
        GameObject root = FindRoot(scene, objectName);

        while (root != null)
        {
            Object.DestroyImmediate(root);

            root = FindRoot(scene, objectName);
        }
    }

    private static bool AddToBuildSettings(string scenePath)
    {
        EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;

        for (int i = 0; i < scenes.Length; i++)
        {
            if (scenes[i].path == scenePath)
            {
                if (!scenes[i].enabled)
                {
                    scenes[i].enabled = true;

                    EditorBuildSettings.scenes = scenes;
                }

                return false;
            }
        }

        List<EditorBuildSettingsScene> list = new List<EditorBuildSettingsScene>(scenes);

        list.Add(new EditorBuildSettingsScene(scenePath, true));

        EditorBuildSettings.scenes = list.ToArray();

        return true;
    }

    private static void EnsureFolder(string folder)
    {
        if (AssetDatabase.IsValidFolder(folder))
            return;

        string parent = Path.GetDirectoryName(folder).Replace('\\', '/');

        EnsureFolder(parent);

        AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
    }
}
