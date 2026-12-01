using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// =====================================================================
// SanctumBuilder  =  Tools > Time Sanctuary > Build hidden Time Gate area
//
// Builds, east of the courtyard of the Red Dungeon (Demo Red):
//   - the doorway: the east wall piece (and its railing) in the middle of the east wall SINK into the floor
//     when the trials are done (HiddenAreaReveal)
//   - a BRIDGE (stone slabs with railings) leading east into the void
//   - a PLATFORM with the TIME GATE (columns, lintel, dormant clock-face disc) and 4 floating RELIC CRYSTALS
//     on pedestals
// Everything is made from the dungeon's own pieces. The whole area is switched OFF in the scene (invisible)
// and switched on by the reveal. The Trial of Mind is linked to it (On Solved -> Complete Trial).
// Running it again rebuilds the area. Only the Demo Red scene is saved.
// =====================================================================

public static class SanctumBuilder
{
    private const string Folder = "Assets/Project/Trials";
    private const string ScenePath = "Assets/TIme sanctuary/Red Dungeon/Demo Red.unity";
    private const string SanctumName = "Time Gate Sanctum";
    private const string ControllerName = "Hidden Area Controller";

    // the middle of the east wall of the courtyard: where the way opens
    private static readonly Vector3 Doorway = new Vector3(12.0f, 0f, 13.2f);

    private const float GroundTop = 0.05f;
    private const float Tile = 4.8f;

    private static readonly string[] RelicNames = new string[] { "Relic of Life", "Relic of Illusion", "Relic of Death", "Relic of Elements" };

    private static readonly Color[] RelicColors = new Color[]
    {
        new Color(0.35f, 1.00f, 0.45f),
        new Color(0.72f, 0.45f, 1.00f),
        new Color(0.55f, 0.85f, 1.00f),
        new Color(1.00f, 0.62f, 0.25f)
    };


    [MenuItem("Tools/Time Sanctuary/Build hidden Time Gate area")]
    public static void Build()
    {
        if (EditorApplication.isPlaying || EditorApplication.isCompiling)
        {
            Debug.LogError("SanctumBuilder: stop Play mode and wait for compiling first.");
            return;
        }

        Scene demo = SceneManager.GetSceneByPath(ScenePath);

        if (!demo.isLoaded)
            demo = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);

        Scene previous = SceneManager.GetActiveScene();

        SceneManager.SetActiveScene(demo);

        try
        {
            BuildInto(demo);
        }
        finally
        {
            if (previous.isLoaded)
                SceneManager.SetActiveScene(previous);
        }
    }

    // ---------------------------------------------------------------
    // BUILD
    // ---------------------------------------------------------------

    private static void BuildInto(Scene demo)
    {
        Transform dungeon = null;

        foreach (GameObject root in demo.GetRootGameObjects())
        {
            if (root.name == "red_dungeon")
                dungeon = root.transform;
        }

        if (dungeon == null)
        {
            Debug.LogError("SanctumBuilder: 'red_dungeon' not found.");
            return;
        }

        MeshRenderer slabSource = FindByMesh(dungeon, "ground_01_001");
        MeshRenderer railingSource = FindByMesh(dungeon, "railing");
        MeshRenderer columnSource = FindByMesh(dungeon, "colon2");
        MeshRenderer wallSource = FindByMesh(dungeon, "wall_03");

        if (slabSource == null || railingSource == null || columnSource == null || wallSource == null)
        {
            Debug.LogError("SanctumBuilder: a dungeon piece was not found (slab=" + (slabSource != null) + " railing=" + (railingSource != null) + " column=" + (columnSource != null) + " wall=" + (wallSource != null) + ").");
            return;
        }

        Material brickMaterial = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/Materials/TrialBrick.mat");

        if (brickMaterial == null)
        {
            Debug.LogError("SanctumBuilder: run 'Build Trial of Mind' first (it creates the brick material).");
            return;
        }

        Physics.SyncTransforms();

        // ---- remove an older build ----
        GameObject oldSanctum = BrickPuzzleBuilder.FindRoot(demo, SanctumName);

        if (oldSanctum != null)
            Object.DestroyImmediate(oldSanctum);

        GameObject oldController = BrickPuzzleBuilder.FindRoot(demo, ControllerName);

        if (oldController != null)
            Object.DestroyImmediate(oldController);

        BrickPuzzleBuilder.EnsureFolder(Folder);
        BrickPuzzleBuilder.EnsureFolder(Folder + "/Textures");
        BrickPuzzleBuilder.EnsureFolder(Folder + "/Materials");
        BrickPuzzleBuilder.EnsureFolder(Folder + "/Meshes");

        // brick-face mapping so the boxes get the dungeon's brick texture
        Vector3 faceNormal;
        Vector2 uv0, gradA, gradB;

        BrickPuzzleBuilder.AnalyzeWallFace(wallSource.GetComponent<MeshFilter>().sharedMesh, wallSource.transform.lossyScale, out faceNormal, out uv0, out gradA, out gradB);

        // darker stone for the gate
        Material gateStone = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/Materials/TimeGateStone.mat");

        if (gateStone == null)
        {
            gateStone = new Material(brickMaterial);

            AssetDatabase.CreateAsset(gateStone, Folder + "/Materials/TimeGateStone.mat");
        }

        gateStone.CopyPropertiesFromMaterial(brickMaterial);

        if (gateStone.HasProperty("_Color"))
            gateStone.SetColor("_Color", new Color(0.34f, 0.33f, 0.34f, 1f));

        EditorUtility.SetDirty(gateStone);

        // ---- the root of the hidden area ----
        GameObject sanctum = new GameObject(SanctumName);

        // =============================================================
        // THE BRIDGE AND THE PLATFORM (slabs)
        // =============================================================
        float z0 = Doorway.z;

        int bridgeTiles = 4;

        for (int i = 0; i < bridgeTiles; i++)
        {
            GameObject slab = Clone(slabSource, "Bridge slab " + (i + 1), sanctum.transform, Quaternion.identity);

            Place(slab, Doorway.x + Tile * 0.5f + Tile * i, z0, GroundTop, true);
        }

        float platformStartX = Doorway.x + Tile * bridgeTiles;

        for (int ax = 0; ax < 3; ax++)
        {
            for (int bz = 0; bz < 3; bz++)
            {
                GameObject slab = Clone(slabSource, "Platform slab " + (ax * 3 + bz + 1), sanctum.transform, Quaternion.identity);

                Place(slab, platformStartX + Tile * 0.5f + Tile * ax, z0 + Tile * (bz - 1), GroundTop, true);
            }
        }

        float platformEndX = platformStartX + Tile * 3f;

        // ---- railings: both sides of the bridge, the long sides of the platform, the west edge beside the bridge ----
        for (int i = 0; i < bridgeTiles; i++)
        {
            float x = Doorway.x + Tile * 0.5f + Tile * i;

            for (int side = -1; side <= 1; side += 2)
            {
                GameObject rail = Clone(railingSource, "Bridge railing", sanctum.transform, Quaternion.identity);

                Place(rail, x, z0 + side * 2.2f, GroundTop, false);
            }
        }

        for (int ax = 0; ax < 3; ax++)
        {
            float x = platformStartX + Tile * 0.5f + Tile * ax;

            for (int side = -1; side <= 1; side += 2)
            {
                GameObject rail = Clone(railingSource, "Platform railing", sanctum.transform, Quaternion.identity);

                Place(rail, x, z0 + side * (Tile * 1.5f - 0.5f), GroundTop, false);
            }
        }

        for (int side = -1; side <= 1; side += 2)
        {
            GameObject rail = Clone(railingSource, "Platform railing (west)", sanctum.transform, Quaternion.Euler(0f, 90f, 0f));

            Place(rail, platformStartX + 0.5f, z0 + side * Tile, GroundTop, false);
        }

        // =============================================================
        // THE TIME GATE (at the far end of the platform)
        // =============================================================
        float gateX = platformEndX - 1.4f;

        GameObject gate = new GameObject("Time Gate");

        gate.transform.SetParent(sanctum.transform, false);

        for (int side = -1; side <= 1; side += 2)
        {
            GameObject column = Clone(columnSource, "Gate column", gate.transform, Quaternion.identity);

            Place(column, gateX, z0 + side * 2.9f, GroundTop, false);
        }

        Mesh lintelMesh = BrickPuzzleBuilder.SaveMesh(BrickPuzzleBuilder.MakeBox("GateLintel", new Vector3(1.9f, 1.0f, 6.6f), uv0, gradA, gradB), Folder + "/Meshes/GateLintel.asset");

        GameObject lintel = new GameObject("Gate lintel");

        lintel.transform.SetParent(gate.transform, false);
        lintel.transform.position = new Vector3(gateX, GroundTop + 3.6f + 0.5f, z0);

        lintel.AddComponent<MeshFilter>().sharedMesh = lintelMesh;
        lintel.AddComponent<MeshRenderer>().sharedMaterial = gateStone;
        lintel.AddComponent<BoxCollider>().size = new Vector3(1.9f, 1.0f, 6.6f);

        Mesh slabMesh = BrickPuzzleBuilder.SaveMesh(BrickPuzzleBuilder.MakeBox("GateStone", new Vector3(0.45f, 3.7f, 3.9f), uv0, gradA, gradB), Folder + "/Meshes/GateStone.asset");

        GameObject backing = new GameObject("Gate stone (behind the disc)");

        backing.transform.SetParent(gate.transform, false);
        backing.transform.position = new Vector3(gateX + 0.5f, GroundTop + 1.85f, z0);

        backing.AddComponent<MeshFilter>().sharedMesh = slabMesh;
        backing.AddComponent<MeshRenderer>().sharedMaterial = gateStone;
        backing.AddComponent<BoxCollider>().size = new Vector3(0.45f, 3.7f, 3.9f);

        // the dormant clock-face disc
        Texture2D clock = MakeClockTexture(Folder + "/Textures/TimeGateClock.png");

        Material discMaterial = BrickPuzzleBuilder.MakeAdditiveMaterial(Folder + "/Materials/TimeGateDisc.mat", clock);

        discMaterial.SetColor("_TintColor", new Color(0.35f, 0.5f, 0.6f, 0.30f));

        Mesh quad = BrickPuzzleBuilder.SaveMesh(BrickPuzzleBuilder.MakeUnitQuad(), Folder + "/Meshes/SymbolQuad.asset");

        GameObject disc = new GameObject("Time Gate disc (dormant)");

        disc.transform.SetParent(gate.transform, false);
        disc.transform.position = new Vector3(gateX + 0.25f, GroundTop + 1.85f, z0);
        disc.transform.rotation = Quaternion.Euler(0f, -90f, 0f);
        disc.transform.localScale = new Vector3(3.5f, 3.5f, 1f);

        disc.AddComponent<MeshFilter>().sharedMesh = quad;

        MeshRenderer discRenderer = disc.AddComponent<MeshRenderer>();

        BrickPuzzleBuilder.ConfigureEffectRenderer(discRenderer, discMaterial);

        GameObject gateLightObject = new GameObject("Gate light");

        gateLightObject.transform.SetParent(gate.transform, false);
        gateLightObject.transform.position = new Vector3(gateX - 1.6f, GroundTop + 2.2f, z0);

        Light gateLight = gateLightObject.AddComponent<Light>();

        gateLight.type = LightType.Point;
        gateLight.color = new Color(0.55f, 0.8f, 1f);
        gateLight.range = 10f;
        gateLight.intensity = 1.3f;
        gateLight.shadows = LightShadows.None;

        // =============================================================
        // THE 4 RELICS (pedestal + floating crystal + halo + light)
        // =============================================================
        Mesh pedestalMesh = BrickPuzzleBuilder.SaveMesh(BrickPuzzleBuilder.MakeBox("RelicPedestal", new Vector3(1.1f, 1.0f, 1.1f), uv0, gradA, gradB), Folder + "/Meshes/RelicPedestal.asset");
        Mesh crystalMesh = BrickPuzzleBuilder.SaveMesh(MakeCrystal(), Folder + "/Meshes/RelicCrystal.asset");

        Texture2D glowTexture = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Project/VFX/LightRays/glow_radial.png");

        GameObject relics = new GameObject("Relics");

        relics.transform.SetParent(sanctum.transform, false);

        float relicX = gateX - 5.2f;

        for (int i = 0; i < 4; i++)
        {
            float z = z0 + (i - 1.5f) * 3.4f;

            Color c = RelicColors[i];

            GameObject relic = new GameObject(RelicNames[i]);

            relic.transform.SetParent(relics.transform, false);
            relic.transform.position = new Vector3(relicX, GroundTop, z);

            GameObject pedestal = new GameObject("Pedestal");

            pedestal.transform.SetParent(relic.transform, false);
            pedestal.transform.localPosition = new Vector3(0f, 0.5f, 0f);

            pedestal.AddComponent<MeshFilter>().sharedMesh = pedestalMesh;
            pedestal.AddComponent<MeshRenderer>().sharedMaterial = gateStone;
            pedestal.AddComponent<BoxCollider>().size = new Vector3(1.1f, 1.0f, 1.1f);

            // the glowing crystal
            Material crystalMaterial = BrickPuzzleBuilder.MakeAdditiveMaterial(Folder + "/Materials/Relic_" + i + ".mat", null);

            crystalMaterial.SetColor("_TintColor", new Color(c.r * 0.5f, c.g * 0.5f, c.b * 0.5f, 0.55f));

            GameObject crystal = new GameObject("Crystal");

            crystal.transform.SetParent(relic.transform, false);
            crystal.transform.localPosition = new Vector3(0f, 2.15f, 0f);

            crystal.AddComponent<MeshFilter>().sharedMesh = crystalMesh;

            MeshRenderer crystalRenderer = crystal.AddComponent<MeshRenderer>();

            BrickPuzzleBuilder.ConfigureEffectRenderer(crystalRenderer, crystalMaterial);

            // soft halo behind it
            Material haloMaterial = BrickPuzzleBuilder.MakeAdditiveMaterial(Folder + "/Materials/RelicHalo_" + i + ".mat", glowTexture);

            haloMaterial.SetColor("_TintColor", new Color(c.r * 0.5f, c.g * 0.5f, c.b * 0.5f, 0.30f));

            GameObject halo = new GameObject("Halo");

            halo.transform.SetParent(relic.transform, false);
            halo.transform.localPosition = new Vector3(0.05f, 2.15f, 0f);
            halo.transform.rotation = Quaternion.Euler(0f, -90f, 0f);
            halo.transform.localScale = new Vector3(2.6f, 2.6f, 1f);

            halo.AddComponent<MeshFilter>().sharedMesh = quad;

            BrickPuzzleBuilder.ConfigureEffectRenderer(halo.AddComponent<MeshRenderer>(), haloMaterial);

            GameObject lightObject = new GameObject("Relic light");

            lightObject.transform.SetParent(relic.transform, false);
            lightObject.transform.localPosition = new Vector3(-0.6f, 2.2f, 0f);

            Light light = lightObject.AddComponent<Light>();

            light.type = LightType.Point;
            light.color = c;
            light.range = 7f;
            light.intensity = 1.6f;
            light.shadows = LightShadows.None;

            RelicCrystal floating = crystal.AddComponent<RelicCrystal>();

            SerializedObject so = new SerializedObject(floating);

            so.FindProperty("glowLight").objectReferenceValue = light;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // =============================================================
        // THE DOORWAY: the pieces that sink into the floor
        // =============================================================
        List<Transform> sinking = new List<Transform>();

        Collider[] hits = Physics.OverlapBox(new Vector3(Doorway.x - 0.1f, 1.8f, Doorway.z), new Vector3(1.0f, 1.7f, 2.3f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);

        foreach (Collider c in hits)
        {
            string n = c.transform.name;

            if (!(n.StartsWith("wall") || n.StartsWith("railing")))
                continue;

            if (!c.transform.IsChildOf(dungeon))
                continue;

            if (Mathf.Abs(c.bounds.center.z - Doorway.z) > 1.2f)
                continue;

            if (!sinking.Contains(c.transform))
                sinking.Add(c.transform);
        }

        // =============================================================
        // THE CONTROLLER (reveal) and the link from the Trial of Mind
        // =============================================================
        GameObject controllerObject = new GameObject(ControllerName);

        controllerObject.transform.position = Doorway;

        HiddenAreaReveal reveal = controllerObject.AddComponent<HiddenAreaReveal>();

        SerializedObject revealSo = new SerializedObject(reveal);

        revealSo.FindProperty("hiddenArea").objectReferenceValue = sanctum;

        SerializedProperty pieces = revealSo.FindProperty("sinkingPieces");

        pieces.arraySize = sinking.Count;

        for (int i = 0; i < sinking.Count; i++)
            pieces.GetArrayElementAtIndex(i).objectReferenceValue = sinking[i];

        revealSo.ApplyModifiedPropertiesWithoutUndo();

        string linked = "no BrickSymbolPuzzle found (run 'Build Trial of Mind' first)";

        BrickSymbolPuzzle puzzle = Object.FindFirstObjectByType<BrickSymbolPuzzle>();

        if (puzzle != null)
        {
            FieldInfo field = typeof(BrickSymbolPuzzle).GetField("onSolved", BindingFlags.Instance | BindingFlags.NonPublic);

            UnityEvent solved = (UnityEvent)field.GetValue(puzzle);

            for (int i = solved.GetPersistentEventCount() - 1; i >= 0; i--)
                UnityEventTools.RemovePersistentListener(solved, i);

            UnityEventTools.AddPersistentListener(solved, reveal.CompleteTrial);

            EditorUtility.SetDirty(puzzle);

            linked = "Trial of Mind linked (On Solved -> Complete Trial)";
        }

        // the whole hidden area stays invisible until the reveal
        sanctum.SetActive(false);

        EditorSceneManager.MarkSceneDirty(demo);
        EditorSceneManager.SaveScene(demo);

        AssetDatabase.SaveAssets();

        string names = "";

        foreach (Transform t in sinking)
            names += t.name + " ";

        Debug.Log("SanctumBuilder: DONE. Bridge x " + Doorway.x + ".." + platformStartX + ", platform x " + platformStartX + ".." + platformEndX + ", gate at x " + gateX + ". Sinking pieces: " + names + "| " + linked + ". The area is switched OFF (invisible). Demo Red saved.");
    }


    // ---------------------------------------------------------------
    // HELPERS
    // ---------------------------------------------------------------

    private static MeshRenderer FindByMesh(Transform root, string meshName)
    {
        foreach (MeshRenderer r in root.GetComponentsInChildren<MeshRenderer>(true))
        {
            MeshFilter f = r.GetComponent<MeshFilter>();

            if (f != null && f.sharedMesh != null && f.sharedMesh.name == meshName)
                return r;
        }

        return null;
    }

    // a copy of a dungeon piece (same mesh, same material, same size) with a simple box collider
    private static GameObject Clone(MeshRenderer source, string objectName, Transform parent, Quaternion rotation)
    {
        Mesh mesh = source.GetComponent<MeshFilter>().sharedMesh;

        GameObject go = new GameObject(objectName);

        go.transform.SetParent(parent, false);
        go.transform.rotation = rotation;
        go.transform.localScale = source.transform.lossyScale;

        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterials = source.sharedMaterials;

        BoxCollider box = go.AddComponent<BoxCollider>();

        box.center = mesh.bounds.center;
        box.size = mesh.bounds.size;

        return go;
    }

    private static Bounds WorldBounds(GameObject go)
    {
        Bounds local = go.GetComponent<MeshFilter>().sharedMesh.bounds;

        Bounds result = new Bounds(go.transform.TransformPoint(local.center), Vector3.zero);

        for (int i = 0; i < 8; i++)
        {
            Vector3 corner = local.center + Vector3.Scale(local.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));

            result.Encapsulate(go.transform.TransformPoint(corner));
        }

        return result;
    }

    // centre the piece on (x, z) and put its top (alignTop) or its bottom on height y
    private static void Place(GameObject go, float x, float z, float y, bool alignTop)
    {
        Bounds b = WorldBounds(go);

        float dy = alignTop ? y - b.max.y : y - b.min.y;

        go.transform.position += new Vector3(x - b.center.x, dy, z - b.center.z);
    }

    // a glowing double pyramid
    private static Mesh MakeCrystal()
    {
        float top = 0.62f;
        float bottom = -0.5f;
        float r = 0.34f;

        Vector3 apexTop = new Vector3(0f, top, 0f);
        Vector3 apexBottom = new Vector3(0f, bottom, 0f);

        Vector3[] ring = new Vector3[] { new Vector3(r, 0f, 0f), new Vector3(0f, 0f, r), new Vector3(-r, 0f, 0f), new Vector3(0f, 0f, -r) };

        List<Vector3> vertices = new List<Vector3>();
        List<Color> colors = new List<Color>();
        List<int> triangles = new List<int>();

        for (int k = 0; k < 4; k++)
        {
            Vector3 a = ring[k];
            Vector3 b = ring[(k + 1) % 4];

            // upper face
            int s = vertices.Count;

            vertices.Add(apexTop);
            vertices.Add(a);
            vertices.Add(b);

            colors.Add(new Color(1f, 1f, 1f, 1f));
            colors.Add(new Color(0.75f, 0.75f, 0.75f, 1f));
            colors.Add(new Color(0.75f, 0.75f, 0.75f, 1f));

            triangles.AddRange(new int[] { s, s + 1, s + 2 });

            // lower face
            s = vertices.Count;

            vertices.Add(apexBottom);
            vertices.Add(b);
            vertices.Add(a);

            colors.Add(new Color(0.55f, 0.55f, 0.55f, 1f));
            colors.Add(new Color(0.75f, 0.75f, 0.75f, 1f));
            colors.Add(new Color(0.75f, 0.75f, 0.75f, 1f));

            triangles.AddRange(new int[] { s, s + 1, s + 2 });
        }

        Mesh mesh = new Mesh();

        mesh.name = "RelicCrystal";
        mesh.SetVertices(vertices);
        mesh.SetColors(colors);
        mesh.SetTriangles(triangles, 0);

        Vector2[] uvs = new Vector2[vertices.Count];

        mesh.uv = uvs;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        return mesh;
    }

    // a clock face: rings, 12 ticks and two hands (the Time Gate is dormant until the story opens it)
    private static Texture2D MakeClockTexture(string path)
    {
        const int size = 256;

        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                Vector2 p = new Vector2((x + 0.5f) / size * 2f - 1f, (y + 0.5f) / size * 2f - 1f);

                float r = p.magnitude;

                float d = Mathf.Abs(r - 0.93f) - 0.03f;

                d = Mathf.Min(d, Mathf.Abs(r - 0.80f) - 0.012f);

                for (int k = 0; k < 12; k++)
                {
                    float angle = k * 30f * Mathf.Deg2Rad;

                    Vector2 dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));

                    bool cardinal = k % 3 == 0;

                    d = Mathf.Min(d, Segment(p, dir * (cardinal ? 0.56f : 0.68f), dir * 0.78f, cardinal ? 0.03f : 0.016f));
                }

                d = Mathf.Min(d, (p).magnitude - 0.05f);
                d = Mathf.Min(d, Segment(p, Vector2.zero, new Vector2(0f, 0.52f), 0.022f));
                d = Mathf.Min(d, Segment(p, Vector2.zero, new Vector2(0.34f, -0.14f), 0.022f));

                float alpha = Mathf.Clamp01(0.5f - d * (size * 0.5f));

                texture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }

        texture.Apply();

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

    private static float Segment(Vector2 p, Vector2 a, Vector2 b, float width)
    {
        Vector2 pa = p - a;
        Vector2 ba = b - a;

        float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Vector2.Dot(ba, ba));

        return (pa - ba * h).magnitude - width;
    }
}
