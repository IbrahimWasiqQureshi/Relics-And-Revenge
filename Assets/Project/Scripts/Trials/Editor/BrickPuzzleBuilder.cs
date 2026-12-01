using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// =====================================================================
// BrickPuzzleBuilder  =  Tools > Time Sanctuary > Build Trial of Mind
//
// Builds the Trial of Mind inside the Red Dungeon scene (Demo Red):
//
//   "Trial of Mind Wall"  the MEMORY WALL in the courtyard: 5 big symbols that glow to show the order
//                         (and light up again for every correct push). It holds the puzzle script.
//   "Trial of Mind Stations"  5 symbol bricks, each on a DIFFERENT wall of the dungeon:
//                         north, east, south and west wall of the courtyard, and a wall in the arrival room.
//                         Walk up to a brick, "Press G to push".
//
// The stations find the exact wall surface and floor by shooting rays, so each brick sits flush on its wall.
// Running it again rebuilds everything (the Memory Wall keeps the position you moved it to).
// Only the Demo Red scene is saved.
// =====================================================================

public static class BrickPuzzleBuilder
{
    private const string Folder = "Assets/Project/Trials";
    private const string ScenePath = "Assets/TIme sanctuary/Red Dungeon/Demo Red.unity";
    private const string MemoryRootName = "Trial of Mind Wall";
    private const string StationsRootName = "Trial of Mind Stations";

    private static readonly string[] SymbolNames = new string[] { "Sun", "Moon", "Hourglass", "Eye", "Flame" };

    private static readonly Vector3 DefaultPosition = new Vector3(0f, 0f, 16.5f);
    private static readonly Vector3 DefaultRotation = new Vector3(0f, 180f, 0f);

    // where the player stands and which way he looks at the wall (the wall surface is found by a ray)
    private struct StationSpec
    {
        public string label;
        public Vector3 stand;
        public Vector3 look;

        public StationSpec(string label, Vector3 stand, Vector3 look)
        {
            this.label = label;
            this.stand = stand;
            this.look = look;
        }
    }

    private static readonly StationSpec[] Stations = new StationSpec[]
    {
        new StationSpec("north wall", new Vector3(-6.5f, 0f, 25f), Vector3.forward),
        new StationSpec("east wall", new Vector3(6f, 0f, 24f), Vector3.right),
        new StationSpec("south wall", new Vector3(5f, 0f, 6f), Vector3.back),
        new StationSpec("west wall", new Vector3(-6f, 0f, 22f), Vector3.left),
        new StationSpec("arrival room wall", new Vector3(-24f, -5.5f, -14f), Vector3.left)
    };


    [MenuItem("Tools/Time Sanctuary/Build Trial of Mind")]
    public static void Build()
    {
        if (EditorApplication.isPlaying || EditorApplication.isCompiling)
        {
            Debug.LogError("BrickPuzzleBuilder: stop Play mode and wait for compiling first.");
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
        MeshRenderer wallSource = null;

        foreach (GameObject root in demo.GetRootGameObjects())
        {
            if (root.name != "red_dungeon")
                continue;

            foreach (MeshRenderer r in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.name.StartsWith("wall_03") && r.GetComponent<MeshFilter>() != null && r.GetComponent<MeshFilter>().sharedMesh != null)
                {
                    wallSource = r;
                    break;
                }
            }
        }

        if (wallSource == null)
        {
            Debug.LogError("BrickPuzzleBuilder: no 'wall_03' piece found in red_dungeon.");
            return;
        }

        Mesh wallMesh = wallSource.GetComponent<MeshFilter>().sharedMesh;
        Material wallMaterial = wallSource.sharedMaterial;

        Physics.SyncTransforms();

        // ---- remember where the Memory Wall was ----
        Vector3 position = DefaultPosition;
        Vector3 rotation = DefaultRotation;

        GameObject oldMemory = FindRoot(demo, MemoryRootName);

        if (oldMemory != null)
        {
            position = oldMemory.transform.position;
            rotation = oldMemory.transform.eulerAngles;

            Object.DestroyImmediate(oldMemory);
        }

        GameObject oldStations = FindRoot(demo, StationsRootName);

        if (oldStations != null)
            Object.DestroyImmediate(oldStations);

        EnsureFolder(Folder);
        EnsureFolder(Folder + "/Textures");
        EnsureFolder(Folder + "/Materials");
        EnsureFolder(Folder + "/Meshes");

        Vector3 faceNormal;
        Vector2 uv0, gradA, gradB;

        AnalyzeWallFace(wallMesh, wallSource.transform.lossyScale, out faceNormal, out uv0, out gradA, out gradB);

        Material[] symbolMaterials = new Material[SymbolNames.Length];

        for (int i = 0; i < SymbolNames.Length; i++)
        {
            Texture2D texture = MakeSymbolTexture(i, Folder + "/Textures/Symbol_" + SymbolNames[i] + ".png");

            symbolMaterials[i] = MakeAdditiveMaterial(Folder + "/Materials/Symbol_" + SymbolNames[i] + ".mat", texture);
        }

        Material brickMaterial = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/Materials/TrialBrick.mat");

        if (brickMaterial == null)
        {
            brickMaterial = new Material(wallMaterial);

            AssetDatabase.CreateAsset(brickMaterial, Folder + "/Materials/TrialBrick.mat");
        }

        brickMaterial.shader = wallMaterial.shader;
        brickMaterial.CopyPropertiesFromMaterial(wallMaterial);

        if (brickMaterial.HasProperty("_Color"))
            brickMaterial.SetColor("_Color", new Color(0.62f, 0.60f, 0.58f, 1f));

        EditorUtility.SetDirty(brickMaterial);

        Mesh quad = SaveMesh(MakeUnitQuad(), Folder + "/Meshes/SymbolQuad.asset");

        Vector3 brickSize = new Vector3(1.15f, 0.8f, 0.5f);

        Mesh brickMesh = SaveMesh(MakeBox("TrialBrick", brickSize, uv0, gradA, gradB), Folder + "/Meshes/TrialBrick.asset");

        // =============================================================
        // 1) THE MEMORY WALL (shows the order; no bricks on it)
        // =============================================================
        GameObject memory = new GameObject(MemoryRootName);

        memory.transform.position = position;
        memory.transform.eulerAngles = rotation;

        float pieceWidth = 0f;

        for (int side = 0; side < 2; side++)
        {
            GameObject piece = new GameObject("Wall piece " + (side + 1));

            piece.transform.SetParent(memory.transform, false);

            piece.AddComponent<MeshFilter>().sharedMesh = wallMesh;
            piece.AddComponent<MeshRenderer>().sharedMaterial = wallMaterial;

            piece.transform.localScale = wallSource.transform.lossyScale;
            piece.transform.localRotation = Quaternion.Inverse(Quaternion.LookRotation(faceNormal, Vector3.up));

            Bounds b = RootSpaceBounds(piece.GetComponent<MeshRenderer>(), memory.transform);

            pieceWidth = b.size.x;

            float x = (side == 0 ? 1f : -1f) * pieceWidth * 0.5f;

            piece.transform.localPosition += new Vector3(x - b.center.x, -b.min.y, -b.max.z);

            BoxCollider col = piece.AddComponent<BoxCollider>();

            col.center = wallMesh.bounds.center;
            col.size = wallMesh.bounds.size;
        }

        Renderer[] masterGlyphs = new Renderer[5];

        for (int i = 0; i < 5; i++)
        {
            GameObject glyph = new GameObject("Memory symbol " + (i + 1) + " (" + SymbolNames[i] + ")");

            glyph.transform.SetParent(memory.transform, false);
            glyph.transform.localPosition = new Vector3((2 - i) * 1.8f, 1.95f, 0.02f);
            glyph.transform.localScale = new Vector3(1.4f, 1.4f, 1f);

            glyph.AddComponent<MeshFilter>().sharedMesh = quad;

            MeshRenderer glyphRenderer = glyph.AddComponent<MeshRenderer>();

            ConfigureEffectRenderer(glyphRenderer, symbolMaterials[i]);

            masterGlyphs[i] = glyphRenderer;
        }

        // =============================================================
        // 2) THE 5 BRICK STATIONS, each on its own wall
        // =============================================================
        GameObject stationsRoot = new GameObject(StationsRootName);

        PuzzleBrick[] bricks = new PuzzleBrick[5];

        List<string> report = new List<string>();

        for (int i = 0; i < 5; i++)
        {
            StationSpec spec = Stations[i];

            // floor under the standing point
            float floorY = spec.stand.y;

            RaycastHit floorHit;

            if (Physics.Raycast(new Vector3(spec.stand.x, spec.stand.y + 6f, spec.stand.z), Vector3.down, out floorHit, 30f, ~0, QueryTriggerInteraction.Ignore))
                floorY = floorHit.point.y;

            // the wall surface straight ahead
            RaycastHit wallHit;

            Vector3 eye = new Vector3(spec.stand.x, floorY + 1.3f, spec.stand.z);

            if (!Physics.Raycast(eye, spec.look, out wallHit, 40f, ~0, QueryTriggerInteraction.Ignore))
            {
                Debug.LogError("BrickPuzzleBuilder: no wall found for the " + spec.label + ".");
                continue;
            }

            Vector3 normal = wallHit.normal;

            normal.y = 0f;
            normal.Normalize();

            GameObject station = new GameObject("Symbol Station " + (i + 1) + " (" + SymbolNames[i] + ", " + spec.label + ")");

            station.transform.SetParent(stationsRoot.transform, false);
            station.transform.position = new Vector3(wallHit.point.x, floorY, wallHit.point.z);
            station.transform.rotation = Quaternion.LookRotation(normal, Vector3.up);

            report.Add(spec.label + ": wall '" + wallHit.collider.name + "' at " + wallHit.point.ToString("F1") + ", floor y " + floorY.ToString("F1"));

            // the brick
            GameObject brickObject = new GameObject("Brick (" + SymbolNames[i] + ")");

            brickObject.transform.SetParent(station.transform, false);
            brickObject.transform.localPosition = new Vector3(0f, 1.25f, 0.10f);

            brickObject.AddComponent<MeshFilter>().sharedMesh = brickMesh;
            brickObject.AddComponent<MeshRenderer>().sharedMaterial = brickMaterial;

            BoxCollider brickCollider = brickObject.AddComponent<BoxCollider>();

            brickCollider.size = brickSize;

            GameObject symbolObject = new GameObject("Symbol");

            symbolObject.transform.SetParent(brickObject.transform, false);
            symbolObject.transform.localPosition = new Vector3(0f, 0f, brickSize.z * 0.5f + 0.006f);
            symbolObject.transform.localScale = new Vector3(0.62f, 0.62f, 1f);

            symbolObject.AddComponent<MeshFilter>().sharedMesh = quad;

            MeshRenderer symbolRenderer = symbolObject.AddComponent<MeshRenderer>();

            ConfigureEffectRenderer(symbolRenderer, symbolMaterials[i]);

            // big matching symbol on the wall above the brick
            GameObject glyphObject = new GameObject("Wall symbol (" + SymbolNames[i] + ")");

            glyphObject.transform.SetParent(station.transform, false);
            glyphObject.transform.localPosition = new Vector3(0f, 2.6f, 0.02f);
            glyphObject.transform.localScale = new Vector3(1.15f, 1.15f, 1f);

            glyphObject.AddComponent<MeshFilter>().sharedMesh = quad;

            MeshRenderer glyphRenderer = glyphObject.AddComponent<MeshRenderer>();

            ConfigureEffectRenderer(glyphRenderer, symbolMaterials[i]);

            // light
            GameObject lightObject = new GameObject("Glow light");

            lightObject.transform.SetParent(brickObject.transform, false);
            lightObject.transform.localPosition = new Vector3(0f, 0.15f, 0.9f);

            Light light = lightObject.AddComponent<Light>();

            light.type = LightType.Point;
            light.color = new Color(1f, 0.78f, 0.35f);
            light.range = 3.6f;
            light.intensity = 0f;
            light.shadows = LightShadows.None;
            light.renderMode = LightRenderMode.ForcePixel;
            light.enabled = false;

            PuzzleBrick brick = brickObject.AddComponent<PuzzleBrick>();

            SerializedObject so = new SerializedObject(brick);

            so.FindProperty("symbol").objectReferenceValue = symbolRenderer;
            so.FindProperty("wallGlyph").objectReferenceValue = glyphRenderer;
            so.FindProperty("glowLight").objectReferenceValue = light;

            SerializedProperty extras = so.FindProperty("extraGlyphs");

            extras.arraySize = 1;
            extras.GetArrayElementAtIndex(0).objectReferenceValue = masterGlyphs[i];

            so.ApplyModifiedPropertiesWithoutUndo();

            bricks[i] = brick;
        }

        // =============================================================
        // 3) THE CONTROLLER (on the Memory Wall)
        // =============================================================
        BrickSymbolPuzzle puzzle = memory.AddComponent<BrickSymbolPuzzle>();

        SerializedObject puzzleSo = new SerializedObject(puzzle);

        SerializedProperty array = puzzleSo.FindProperty("bricks");

        array.arraySize = bricks.Length;

        for (int i = 0; i < bricks.Length; i++)
            array.GetArrayElementAtIndex(i).objectReferenceValue = bricks[i];

        puzzleSo.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.MarkSceneDirty(demo);
        EditorSceneManager.SaveScene(demo);

        AssetDatabase.SaveAssets();

        Debug.Log("BrickPuzzleBuilder: DONE. Memory Wall at " + position + ". Stations: " + string.Join(" | ", report.ToArray()) + ". Demo Red saved.");
    }


    // ---------------------------------------------------------------
    // READING THE DUNGEON WALL'S BRICK FACE
    // ---------------------------------------------------------------

    internal static void AnalyzeWallFace(Mesh mesh, Vector3 scale, out Vector3 normal, out Vector2 uv0, out Vector2 gradA, out Vector2 gradB)
    {
        Vector3[] vertices = mesh.vertices;
        Vector2[] uvs = mesh.uv;
        int[] triangles = mesh.triangles;

        Vector3[] directions = new Vector3[] { Vector3.forward, Vector3.back, Vector3.right, Vector3.left };

        float[] area = new float[4];

        for (int i = 0; i < triangles.Length; i += 3)
        {
            Vector3 a = Vector3.Scale(vertices[triangles[i]], scale);
            Vector3 b = Vector3.Scale(vertices[triangles[i + 1]], scale);
            Vector3 c = Vector3.Scale(vertices[triangles[i + 2]], scale);

            Vector3 n = Vector3.Cross(b - a, c - a);

            float a2 = n.magnitude * 0.5f;

            if (a2 < 1e-6f)
                continue;

            n.Normalize();

            for (int d = 0; d < 4; d++)
            {
                if (Vector3.Dot(n, directions[d]) > 0.95f)
                    area[d] += a2;
            }
        }

        int best = 0;

        for (int d = 1; d < 4; d++)
        {
            if (area[d] > area[best])
                best = d;
        }

        normal = directions[best];

        Vector3 horizontal = Vector3.Cross(Vector3.up, normal).normalized;

        float aMin = float.MaxValue, aMax = float.MinValue, bMin = float.MaxValue, bMax = float.MinValue;

        List<int> faceVertices = new List<int>();

        for (int i = 0; i < triangles.Length; i += 3)
        {
            Vector3 a = Vector3.Scale(vertices[triangles[i]], scale);
            Vector3 b = Vector3.Scale(vertices[triangles[i + 1]], scale);
            Vector3 c = Vector3.Scale(vertices[triangles[i + 2]], scale);

            Vector3 n = Vector3.Cross(b - a, c - a);

            if (n.magnitude < 1e-9f || Vector3.Dot(n.normalized, normal) <= 0.95f)
                continue;

            for (int k = 0; k < 3; k++)
            {
                int index = triangles[i + k];

                faceVertices.Add(index);

                Vector3 v = Vector3.Scale(vertices[index], scale);

                float pa = Vector3.Dot(v, horizontal);
                float pb = v.y;

                aMin = Mathf.Min(aMin, pa);
                aMax = Mathf.Max(aMax, pa);
                bMin = Mathf.Min(bMin, pb);
                bMax = Mathf.Max(bMax, pb);
            }
        }

        int cornerOrigin = -1, cornerA = -1, cornerB = -1;
        float dOrigin = float.MaxValue, dA = float.MaxValue, dB = float.MaxValue;

        foreach (int index in faceVertices)
        {
            Vector3 v = Vector3.Scale(vertices[index], scale);

            float pa = Vector3.Dot(v, horizontal);
            float pb = v.y;

            float d0 = Mathf.Abs(pa - aMin) + Mathf.Abs(pb - bMin);
            float d1 = Mathf.Abs(pa - aMax) + Mathf.Abs(pb - bMin);
            float d2 = Mathf.Abs(pa - aMin) + Mathf.Abs(pb - bMax);

            if (d0 < dOrigin) { dOrigin = d0; cornerOrigin = index; }
            if (d1 < dA) { dA = d1; cornerA = index; }
            if (d2 < dB) { dB = d2; cornerB = index; }
        }

        uv0 = uvs[cornerOrigin];

        gradA = (uvs[cornerA] - uvs[cornerOrigin]) / Mathf.Max(0.01f, aMax - aMin);
        gradB = (uvs[cornerB] - uvs[cornerOrigin]) / Mathf.Max(0.01f, bMax - bMin);
    }

    internal static Bounds RootSpaceBounds(MeshRenderer renderer, Transform root)
    {
        Bounds local = renderer.GetComponent<MeshFilter>().sharedMesh.bounds;

        Bounds result = new Bounds(root.InverseTransformPoint(renderer.transform.TransformPoint(local.center)), Vector3.zero);

        for (int i = 0; i < 8; i++)
        {
            Vector3 corner = local.center + Vector3.Scale(local.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));

            result.Encapsulate(root.InverseTransformPoint(renderer.transform.TransformPoint(corner)));
        }

        return result;
    }


    // ---------------------------------------------------------------
    // MESHES
    // ---------------------------------------------------------------

    internal static Mesh MakeUnitQuad()
    {
        Mesh mesh = new Mesh();

        mesh.name = "SymbolQuad";

        mesh.vertices = new Vector3[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f) };
        mesh.uv = new Vector2[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
        mesh.colors = new Color[] { Color.white, Color.white, Color.white, Color.white };
        mesh.triangles = new int[] { 0, 2, 1, 1, 2, 3, 0, 1, 2, 1, 3, 2 };

        mesh.RecalculateBounds();

        return mesh;
    }

    internal static Mesh MakeBox(string meshName, Vector3 size, Vector2 uv0, Vector2 gradA, Vector2 gradB)
    {
        Vector3 h = size * 0.5f;

        List<Vector3> vertices = new List<Vector3>();
        List<Vector3> normals = new List<Vector3>();
        List<Vector2> uvs = new List<Vector2>();
        List<int> triangles = new List<int>();

        AddFace(vertices, normals, uvs, triangles, new Vector3(-h.x, -h.y, h.z), new Vector3(size.x, 0f, 0f), new Vector3(0f, size.y, 0f), Vector3.forward, uv0, gradA, gradB);
        AddFace(vertices, normals, uvs, triangles, new Vector3(h.x, -h.y, -h.z), new Vector3(-size.x, 0f, 0f), new Vector3(0f, size.y, 0f), Vector3.back, uv0, gradA, gradB);
        AddFace(vertices, normals, uvs, triangles, new Vector3(h.x, -h.y, h.z), new Vector3(0f, 0f, -size.z), new Vector3(0f, size.y, 0f), Vector3.right, uv0, gradA, gradB);
        AddFace(vertices, normals, uvs, triangles, new Vector3(-h.x, -h.y, -h.z), new Vector3(0f, 0f, size.z), new Vector3(0f, size.y, 0f), Vector3.left, uv0, gradA, gradB);
        AddFace(vertices, normals, uvs, triangles, new Vector3(-h.x, h.y, h.z), new Vector3(size.x, 0f, 0f), new Vector3(0f, 0f, -size.z), Vector3.up, uv0, gradA, gradB);
        AddFace(vertices, normals, uvs, triangles, new Vector3(-h.x, -h.y, -h.z), new Vector3(size.x, 0f, 0f), new Vector3(0f, 0f, size.z), Vector3.down, uv0, gradA, gradB);

        Mesh mesh = new Mesh();

        mesh.name = meshName;
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();

        return mesh;
    }

    private static void AddFace(List<Vector3> vertices, List<Vector3> normals, List<Vector2> uvs, List<int> triangles, Vector3 origin, Vector3 stepA, Vector3 stepB, Vector3 normal, Vector2 uv0, Vector2 gradA, Vector2 gradB)
    {
        int start = vertices.Count;

        Vector3[] corners = new Vector3[] { origin, origin + stepA, origin + stepA + stepB, origin + stepB };

        float[] aValues = new float[] { 0f, stepA.magnitude, stepA.magnitude, 0f };
        float[] bValues = new float[] { 0f, 0f, stepB.magnitude, stepB.magnitude };

        for (int i = 0; i < 4; i++)
        {
            vertices.Add(corners[i]);
            normals.Add(normal);
            uvs.Add(uv0 + gradA * aValues[i] + gradB * bValues[i]);
        }

        Vector3 cross = Vector3.Cross(corners[1] - corners[0], corners[2] - corners[0]);

        if (Vector3.Dot(cross, normal) > 0f)
            triangles.AddRange(new int[] { start, start + 1, start + 2, start, start + 2, start + 3 });
        else
            triangles.AddRange(new int[] { start, start + 2, start + 1, start, start + 3, start + 2 });
    }

    internal static Mesh SaveMesh(Mesh mesh, string path)
    {
        AssetDatabase.DeleteAsset(path);

        AssetDatabase.CreateAsset(mesh, path);

        return AssetDatabase.LoadAssetAtPath<Mesh>(path);
    }


    // ---------------------------------------------------------------
    // THE 5 SYMBOLS (drawn here, 128 x 128, white with transparency)
    // ---------------------------------------------------------------

    private static Texture2D MakeSymbolTexture(int symbol, string path)
    {
        const int size = 128;

        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                Vector2 p = new Vector2((x + 0.5f) / size * 2f - 1f, (y + 0.5f) / size * 2f - 1f);

                float d = SymbolDistance(symbol, p);

                float ring = Mathf.Abs(p.magnitude - 0.93f) - 0.03f;

                d = Mathf.Min(d, ring);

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

    private static float SymbolDistance(int symbol, Vector2 p)
    {
        switch (symbol)
        {
            case 0: return Sun(p);
            case 1: return Moon(p);
            case 2: return Hourglass(p);
            case 3: return Eye(p);
            default: return Flame(p);
        }
    }

    private static float Circle(Vector2 p, Vector2 c, float r)
    {
        return (p - c).magnitude - r;
    }

    private static float Segment(Vector2 p, Vector2 a, Vector2 b, float width)
    {
        Vector2 pa = p - a;
        Vector2 ba = b - a;

        float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Vector2.Dot(ba, ba));

        return (pa - ba * h).magnitude - width;
    }

    private static float Box(Vector2 p, Vector2 c, Vector2 half)
    {
        Vector2 d = new Vector2(Mathf.Abs(p.x - c.x) - half.x, Mathf.Abs(p.y - c.y) - half.y);

        return Vector2.Max(d, Vector2.zero).magnitude + Mathf.Min(Mathf.Max(d.x, d.y), 0f);
    }

    private static float Sun(Vector2 p)
    {
        float d = Circle(p, Vector2.zero, 0.30f);

        for (int k = 0; k < 12; k++)
        {
            float angle = k * 30f * Mathf.Deg2Rad;

            Vector2 dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));

            d = Mathf.Min(d, Segment(p, dir * 0.46f, dir * 0.76f, 0.055f));
        }

        return d;
    }

    private static float Moon(Vector2 p)
    {
        return Mathf.Max(Circle(p, new Vector2(-0.05f, 0f), 0.58f), -Circle(p, new Vector2(0.24f, 0.08f), 0.50f));
    }

    private static float Hourglass(Vector2 p)
    {
        float slope = 0.8f;

        float bowtie = Mathf.Max(Mathf.Abs(p.y) - 0.62f, (Mathf.Abs(p.x) - slope * Mathf.Abs(p.y)) / Mathf.Sqrt(1f + slope * slope));

        float top = Box(p, new Vector2(0f, 0.68f), new Vector2(0.52f, 0.045f));
        float bottom = Box(p, new Vector2(0f, -0.68f), new Vector2(0.52f, 0.045f));

        return Mathf.Min(bowtie, Mathf.Min(top, bottom));
    }

    private static float Eye(Vector2 p)
    {
        float lens = Mathf.Max(Circle(p, new Vector2(0f, -0.55f), 0.9f), Circle(p, new Vector2(0f, 0.55f), 0.9f));

        float outline = Mathf.Abs(lens) - 0.04f;
        float iris = Mathf.Abs(Circle(p, Vector2.zero, 0.2f)) - 0.035f;
        float pupil = Circle(p, Vector2.zero, 0.08f);

        return Mathf.Min(outline, Mathf.Min(iris, pupil));
    }

    private static float Flame(Vector2 p)
    {
        float outer = FlameShape(p, -0.8f, 1.6f, 0.42f, 0.10f);
        float inner = FlameShape(p, -0.55f, 1.0f, 0.20f, 0.06f);

        return Mathf.Max(outer, -inner);
    }

    private static float FlameShape(Vector2 p, float bottomY, float height, float halfWidth, float sway)
    {
        float t = (p.y - bottomY) / height;

        if (t < 0f || t > 1f)
            return 0.5f;

        float swayX = sway * Mathf.Sin(t * Mathf.PI * 2f) * t;

        float width = halfWidth * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Pow(t, 0.8f)), 1.1f) * (1f - 0.25f * t);

        return (Mathf.Abs(p.x - swayX) - width) * 0.8f;
    }


    // ---------------------------------------------------------------
    // MATERIALS AND HELPERS
    // ---------------------------------------------------------------

    internal static Material MakeAdditiveMaterial(string path, Texture2D texture)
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

        material.SetTexture("_MainTex", texture);

        material.SetColor("_TintColor", new Color(0.5f, 0.39f, 0.18f, 0.056f));

        EditorUtility.SetDirty(material);

        return material;
    }

    internal static void ConfigureEffectRenderer(MeshRenderer renderer, Material material)
    {
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
    }

    internal static GameObject FindRoot(Scene scene, string objectName)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name == objectName)
                return root;
        }

        return null;
    }

    internal static void EnsureFolder(string folder)
    {
        if (AssetDatabase.IsValidFolder(folder))
            return;

        string parent = Path.GetDirectoryName(folder).Replace('\\', '/');

        EnsureFolder(parent);

        AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
    }
}
