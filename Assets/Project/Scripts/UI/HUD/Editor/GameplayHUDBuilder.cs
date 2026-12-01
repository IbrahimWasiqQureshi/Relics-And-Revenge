using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// =====================================================================
// GameplayHUDBuilder
//   Tools > Relics > Build Gameplay HUD        builds the prefab (design layout, 1920x1080)
//   Tools > Relics > Add Gameplay HUD To Open Scenes
//        puts the prefab in the open scenes, hides the old health / stamina /
//        flask UI and restyles the boss health bars to match.
//
// NOTE: "Build" rebuilds the prefab from scratch (hand edits are lost).
// =====================================================================

public static class GameplayHUDBuilder
{
    public const string Folder = "Assets/Project/UI/Gameplay HUD/";
    public const string PrefabPath = Folder + "Gameplay HUD.prefab";
    private const string VignettePath = Folder + "Vignette.png";

    private static readonly Color Parchment = new Color(0.86f, 0.83f, 0.78f, 1f);
    private static readonly Color Muted = new Color(0.66f, 0.62f, 0.56f, 1f);

    private static TMP_FontAsset cinzel, cormorant;

    private static void LoadFonts()
    {
        cinzel = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Project/UI/Fonts/Cinzel SDF.asset");
        cormorant = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Project/UI/Fonts/CormorantGaramond SDF.asset");
    }

    [MenuItem("Tools/Relics/Build Gameplay HUD")]
    public static void Build()
    {
        LoadFonts();
        System.IO.Directory.CreateDirectory(Folder);

        GameObject root = new GameObject("Gameplay HUD", typeof(RectTransform));
        Canvas canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;
        CanvasScaler scaler = root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        root.layer = LayerMask.NameToLayer("UI");

        // ---- top-left: health + stamina
        GameObject vitalsGO = New("Vitals", root.transform);
        Stretch(vitalsGO);
        PlayerVitalsHUD vitals = vitalsGO.AddComponent<PlayerVitalsHUD>();

        BarParts health = Bar("Health Bar", vitalsGO.transform, 60, 62, 510, 24, 3,
            new Color(0.42f, 0.22f, 0.17f, 1f), new Color(0.60f, 0.10f, 0.10f, 1f), new Color(0.86f, 0.66f, 0.42f, 0.9f));
        BarParts stamina = Bar("Stamina Bar", vitalsGO.transform, 60, 97, 410, 15, 2,
            new Color(0.44f, 0.36f, 0.22f, 1f), new Color(0.76f, 0.60f, 0.30f, 1f), new Color(0.98f, 0.90f, 0.66f, 0.85f));

        SerializedObject vs = new SerializedObject(vitals);
        WireBar(vs.FindProperty("healthBar"), health);
        WireBar(vs.FindProperty("staminaBar"), stamina);
        vs.ApplyModifiedPropertiesWithoutUndo();

        // ---- quick slots
        GameObject qsGO = New("Quick Slots", root.transform);
        Stretch(qsGO);
        QuickSlotHUD qs = qsGO.AddComponent<QuickSlotHUD>();
        SerializedObject qso = new SerializedObject(qs);
        SerializedProperty slots = qso.FindProperty("slots");
        slots.arraySize = 3;
        KeyCode[] keys = { KeyCode.Alpha3, KeyCode.Alpha4, KeyCode.Alpha5 };

        for (int i = 0; i < 3; i++)
        {
            float x = 60 + 100 * i;
            GameObject s = New("Slot " + (i + 1), qsGO.transform);
            TL(s, x, 170, 90, 90);
            Image border = s.AddComponent<Image>(); border.raycastTarget = false;
            GameObject f = New("Fill", s.transform); Inset(f, 1);
            Image fill = f.AddComponent<Image>(); fill.raycastTarget = false;
            GameObject ic = New("Icon", s.transform); Center(ic, 40, 40);
            Image icon = ic.AddComponent<Image>(); icon.raycastTarget = false; icon.preserveAspect = true; icon.enabled = false;

            GameObject c = New("Count", s.transform);
            RectTransform cr = (RectTransform)c.transform;
            cr.anchorMin = cr.anchorMax = cr.pivot = new Vector2(1, 0);
            cr.anchoredPosition = new Vector2(-8, 3); cr.sizeDelta = new Vector2(40, 26);
            TextMeshProUGUI count = c.AddComponent<TextMeshProUGUI>();
            count.font = cormorant; count.fontSize = 21; count.color = Parchment; count.alignment = TextAlignmentOptions.BottomRight; count.raycastTarget = false; count.text = "0";

            TMP_Text key = Text("Key " + (i + 1), qsGO.transform, "[ " + (i + 3) + " ]", cormorant, 23, Muted, x, 264, 90, 30, TextAlignmentOptions.Center);

            SerializedProperty sp = slots.GetArrayElementAtIndex(i);
            sp.FindPropertyRelative("border").objectReferenceValue = border;
            sp.FindPropertyRelative("fill").objectReferenceValue = fill;
            sp.FindPropertyRelative("icon").objectReferenceValue = icon;
            sp.FindPropertyRelative("count").objectReferenceValue = count;
            sp.FindPropertyRelative("keyLabel").objectReferenceValue = key;
            sp.FindPropertyRelative("selectKey").intValue = (int)keys[i];
        }

        TMP_Text hint = Text("Use Hint", qsGO.transform, "[ Q ]  Use selected consumable", cormorant, 23, Muted, 60, 302, 520, 32, TextAlignmentOptions.MidlineLeft);
        qso.FindProperty("useHint").objectReferenceValue = hint;
        qso.ApplyModifiedPropertiesWithoutUndo();

        PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();
        Debug.Log("Gameplay HUD built: " + PrefabPath);
    }

    // =================================================================
    // SCENES
    // =================================================================

    [MenuItem("Tools/Relics/Add Gameplay HUD To Open Scenes")]
    public static void AddToOpenScenes()
    {
        LoadFonts();
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);

        for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
            AddToScene(UnityEngine.SceneManagement.SceneManager.GetSceneAt(i), prefab);
    }

    public static string AddToScene(UnityEngine.SceneManagement.Scene scene, GameObject prefab)
    {
        string log = scene.name + ":";
        bool hasHud = false;

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.GetComponentInChildren<PlayerVitalsHUD>(true) != null)
                hasHud = true;
        }

        if (!hasHud && prefab != null)
        {
            PrefabUtility.InstantiatePrefab(prefab, scene);
            log += " HUD added;";
        }

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            // old player bars and flask box: hidden (kept so nothing loses its references)
            foreach (PlayerHealth ph in root.GetComponentsInChildren<PlayerHealth>(true))
            {
                HealthBarUI oldBar = new SerializedObject(ph).FindProperty("healthBar").objectReferenceValue as HealthBarUI;

                if (oldBar != null)
                {
                    oldBar.gameObject.SetActive(false);
                    Transform stam = oldBar.transform.parent.Find("PlayerStaminaBar");
                    if (stam != null) stam.gameObject.SetActive(false);
                    log += " old bars hidden;";
                }
            }

            foreach (HealingFlaskSystem flask in root.GetComponentsInChildren<HealingFlaskSystem>(true))
            {
                SerializedObject so = new SerializedObject(flask);
                GameObject oldUI = so.FindProperty("flaskUI").objectReferenceValue as GameObject;
                if (oldUI != null) oldUI.SetActive(false);
                so.FindProperty("flaskUI").objectReferenceValue = null;
                so.FindProperty("flaskCountText").objectReferenceValue = null;
                so.ApplyModifiedPropertiesWithoutUndo();
                log += " old flask box hidden;";
            }

            foreach (BossHealthBarUI boss in root.GetComponentsInChildren<BossHealthBarUI>(true))
            {
                StyleBossBar(boss);
                log += " boss bar styled (" + boss.transform.root.name + ");";
            }
        }

        EditorSceneManager.MarkSceneDirty(scene);
        return log;
    }

    /// Restyles an existing boss bar to the design: name above, thin dark bar, red fill, gold phase marks.
    public static void StyleBossBar(BossHealthBarUI boss)
    {
        if (cinzel == null) LoadFonts();

        RectTransform panel = (RectTransform)boss.transform;
        Image panelImg = panel.GetComponent<Image>();
        if (panelImg != null) panelImg.color = new Color(0, 0, 0, 0);
        panel.anchoredPosition = new Vector2(0, 135);

        Transform name = panel.Find("BossName");
        if (name != null)
        {
            RectTransform nr = (RectTransform)name;
            nr.anchoredPosition = new Vector2(0, 25);
            nr.sizeDelta = new Vector2(0, 56);
            TMP_Text t = name.GetComponent<TMP_Text>();
            t.font = cinzel; t.fontSize = 40; t.color = Parchment; t.characterSpacing = 2f;
            t.alignment = TextAlignmentOptions.Center;
            t.fontStyle = FontStyles.Normal;
        }

        Transform bg = panel.Find("HealthBarBackground");
        if (bg == null) return;

        RectTransform br = (RectTransform)bg;
        br.anchoredPosition = new Vector2(0, -23);
        br.sizeDelta = new Vector2(920, 22);
        Image bgImg = bg.GetComponent<Image>();
        bgImg.sprite = null; bgImg.type = Image.Type.Simple;
        bgImg.color = new Color(0.42f, 0.36f, 0.26f, 1f);

        Transform inner = bg.Find("Inner");
        if (inner == null)
        {
            GameObject go = New("Inner", bg);
            go.transform.SetSiblingIndex(0);
            Inset(go, 1);
            Image ii = go.AddComponent<Image>(); ii.raycastTarget = false;
            inner = go.transform;
        }
        inner.GetComponent<Image>().color = new Color(0.05f, 0.045f, 0.04f, 0.9f);

        foreach (string fillName in new[] { "DamageFill", "HealthFill" })
        {
            Transform f = bg.Find(fillName);
            if (f == null) continue;
            RectTransform fr = (RectTransform)f;
            fr.offsetMin = new Vector2(2, 2); fr.offsetMax = new Vector2(-2, -2);
            Image fi = f.GetComponent<Image>(); fi.sprite = null; fi.type = Image.Type.Simple;
        }

        var dividers = new System.Collections.Generic.List<Transform>();
        foreach (Transform child in bg)
            if (child.name.StartsWith("PhaseDivider")) dividers.Add(child);

        foreach (Transform child in dividers)
        {
            RectTransform dr = (RectTransform)child;
            dr.sizeDelta = new Vector2(2, 0);
            dr.anchoredPosition = new Vector2(0, 0);
            child.GetComponent<Image>().color = new Color(0.82f, 0.66f, 0.40f, 1f);
            child.SetAsLastSibling();
        }

        // the bosses are prefab instances: make Unity keep these changes as overrides
        foreach (Component c in panel.GetComponentsInChildren<Component>(true))
        {
            if (c is RectTransform || c is Graphic)
                PrefabUtility.RecordPrefabInstancePropertyModifications(c);
        }

        SerializedObject so = new SerializedObject(boss);
        Color red = new Color(0.60f, 0.10f, 0.10f, 1f);
        so.FindProperty("fullHealthColor").colorValue = red;
        so.FindProperty("mediumHealthColor").colorValue = red;
        so.FindProperty("lowHealthColor").colorValue = new Color(0.70f, 0.12f, 0.10f, 1f);
        so.FindProperty("damageColor").colorValue = new Color(0.82f, 0.62f, 0.40f, 0.9f);
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // =================================================================
    // PIECES
    // =================================================================

    private class BarParts
    {
        public RectTransform fill, trail;
        public Image fillImage, trailImage;
        public Color color, trailColor;
    }

    private static BarParts Bar(string name, Transform parent, float x, float y, float w, float h, float inset, Color border, Color fill, Color trail)
    {
        GameObject go = New(name, parent);
        TL(go, x, y, w, h);
        Image b = go.AddComponent<Image>(); b.color = border; b.raycastTarget = false;

        GameObject bg = New("Background", go.transform);
        Inset(bg, 1);
        Image bgi = bg.AddComponent<Image>(); bgi.color = new Color(0.05f, 0.042f, 0.036f, 0.85f); bgi.raycastTarget = false;

        GameObject area = New("Fill Area", go.transform);
        Inset(area, inset);

        BarParts p = new BarParts { color = fill, trailColor = trail };

        GameObject tr = New("Trail", area.transform);
        Stretch(tr);
        p.trail = (RectTransform)tr.transform;
        p.trailImage = tr.AddComponent<Image>(); p.trailImage.color = trail; p.trailImage.raycastTarget = false;

        GameObject fl = New("Fill", area.transform);
        Stretch(fl);
        p.fill = (RectTransform)fl.transform;
        p.fillImage = fl.AddComponent<Image>(); p.fillImage.color = fill; p.fillImage.raycastTarget = false;

        return p;
    }

    private static void WireBar(SerializedProperty prop, BarParts p)
    {
        prop.FindPropertyRelative("fill").objectReferenceValue = p.fill;
        prop.FindPropertyRelative("trail").objectReferenceValue = p.trail;
        prop.FindPropertyRelative("fillImage").objectReferenceValue = p.fillImage;
        prop.FindPropertyRelative("trailImage").objectReferenceValue = p.trailImage;
        prop.FindPropertyRelative("color").colorValue = p.color;
        prop.FindPropertyRelative("trailColor").colorValue = p.trailColor;
    }

    private static Sprite MakeVignette()
    {
        if (!System.IO.File.Exists(VignettePath))
        {
            const int size = 256;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);

            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f;
                float dy = (y + 0.5f) / size * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx * 0.85f + dy * dy * 1.15f);
                float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1.35f, d));
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }

            System.IO.File.WriteAllBytes(VignettePath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(VignettePath);

            TextureImporter ti = (TextureImporter)AssetImporter.GetAtPath(VignettePath);
            ti.textureType = TextureImporterType.Sprite;
            ti.alphaIsTransparency = true;
            ti.mipmapEnabled = false;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.SaveAndReimport();
        }

        return AssetDatabase.LoadAssetAtPath<Sprite>(VignettePath);
    }

    // =================================================================
    // HELPERS
    // =================================================================

    private static GameObject New(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        go.layer = LayerMask.NameToLayer("UI");
        return go;
    }

    private static void TL(GameObject go, float x, float y, float w, float h)
    {
        RectTransform r = (RectTransform)go.transform;
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1);
        r.anchoredPosition = new Vector2(x, -y);
        r.sizeDelta = new Vector2(w, h);
    }

    private static void Center(GameObject go, float w, float h)
    {
        RectTransform r = (RectTransform)go.transform;
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
        r.anchoredPosition = Vector2.zero;
        r.sizeDelta = new Vector2(w, h);
    }

    private static void Stretch(GameObject go)
    {
        RectTransform r = (RectTransform)go.transform;
        r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
        r.offsetMin = r.offsetMax = Vector2.zero;
    }

    private static void Inset(GameObject go, float px)
    {
        RectTransform r = (RectTransform)go.transform;
        r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
        r.offsetMin = new Vector2(px, px); r.offsetMax = new Vector2(-px, -px);
    }

    private static TMP_Text Text(string name, Transform parent, string value, TMP_FontAsset font, float size, Color color, float x, float y, float w, float h, TextAlignmentOptions align)
    {
        GameObject go = New(name, parent);
        TL(go, x, y, w, h);
        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
        if (font != null) t.font = font;
        t.text = value; t.fontSize = size; t.color = color; t.alignment = align;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.raycastTarget = false;
        return t;
    }
}
