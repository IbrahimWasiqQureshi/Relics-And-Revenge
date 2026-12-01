using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.UI;

// =====================================================================
// PauseMenuBuilder  =  builds the "Pause Menu" prefab from the design
// (Tools > Relics > Build Pause Menu). Run it again to rebuild from scratch.
// After building you can also edit the prefab by hand like any prefab.
// =====================================================================

public static class PauseMenuBuilder
{
    public const string PrefabPath = "Assets/Project/UI/Pause Menu/Pause Menu.prefab";
    private const string FontDir = "Assets/Project/UI/Fonts/";

    // design palette
    private static readonly Color Overlay = new Color(0f, 0f, 0f, 0.72f);
    private static readonly Color PanelFill = new Color(0.105f, 0.092f, 0.078f, 0.96f);
    private static readonly Color PanelBorder = new Color(0.55f, 0.45f, 0.28f, 0.55f);
    private static readonly Color Gold = new Color(0.86f, 0.74f, 0.52f, 1f);
    private static readonly Color GoldDeep = new Color(0.76f, 0.60f, 0.34f, 1f);
    private static readonly Color Parchment = new Color(0.80f, 0.77f, 0.71f, 1f);
    private static readonly Color Muted = new Color(0.72f, 0.69f, 0.63f, 1f);
    private static readonly Color Divider = new Color(0.40f, 0.36f, 0.30f, 0.9f);

    private static TMP_FontAsset cinzel;
    private static TMP_FontAsset cormorant;

    [MenuItem("Tools/Relics/Build Pause Menu")]
    public static void Build()
    {
        cinzel = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontDir + "Cinzel SDF.asset");
        cormorant = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontDir + "CormorantGaramond SDF.asset");

        // ---- root + canvas
        GameObject root = new GameObject("Pause Menu", typeof(RectTransform));
        PauseMenu menu = root.AddComponent<PauseMenu>();

        GameObject canvasGO = New("Canvas", root.transform);
        Canvas canvas = canvasGO.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        CanvasScaler scaler = canvasGO.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        canvasGO.AddComponent<GraphicRaycaster>();
        Stretch(canvasGO);

        // everything that fades in / out
        GameObject menuGO = New("Menu", canvasGO.transform);
        Stretch(menuGO);
        CanvasGroup group = menuGO.AddComponent<CanvasGroup>();

        Img("Dim", menuGO.transform, Overlay, Vector2.zero, Vector2.zero, true);

        TMP_Text title = Text("Game Title", menuGO.transform, "RELICS BEYOND KINGDOMS", cinzel, 24, Parchment, new Vector2(0, 400), new Vector2(900, 40));
        title.characterSpacing = 6f;

        // ---- panel
        GameObject panel = New("Panel", menuGO.transform);
        Rect(panel, new Vector2(0, 3), new Vector2(620, 718));
        Frame(panel.transform, new Vector2(620, 718));

        // ---- main page
        GameObject mainGO = New("Page - Main", panel.transform);
        Stretch(mainGO);
        PauseMenuPage mainPage = mainGO.AddComponent<PauseMenuPage>();

        DiamondOutline("Diamond", mainGO.transform, new Vector2(0, 301), 13f);
        Text("Paused", mainGO.transform, "Paused", cinzel, 54, Gold, new Vector2(0, 250), new Vector2(560, 70));
        TMP_Text chapter = Text("Chapter", mainGO.transform, "CHAPTER I: Kingdom of life", cormorant, 30, Parchment, new Vector2(0, 198), new Vector2(560, 40));
        Img("Divider", mainGO.transform, Divider, new Vector2(0, 160), new Vector2(524, 1), false);

        GameObject list = New("Buttons", mainGO.transform);
        Stretch(list);

        string[] labels = { "Resume", "Inventory", "Quests", "Settings", "Main Menu" };
        float[] ys = { 104, 28, -48, -124, -200 };
        PauseMenuButton[] mainButtons = new PauseMenuButton[labels.Length];

        for (int i = 0; i < labels.Length; i++)
            mainButtons[i] = MenuButton(list.transform, labels[i], new Vector2(0, ys[i]));

        TMP_Text footer = Text("Footer", mainGO.transform, "Your journey is saved at the last shrine.", cormorant, 24, Muted, new Vector2(0, -268), new Vector2(560, 36));

        Set(mainPage, "firstSelected", mainButtons[0].GetComponent<Button>());

        // ---- sub pages (fill these in later)
        PauseMenuPage inventory = SubPage(panel.transform, "Inventory", "Your relics and items will appear here.");
        PauseMenuPage quests = SubPage(panel.transform, "Quests", "Your quests and trials will appear here.");
        PauseMenuPage settings = SubPage(panel.transform, "Settings", "Game settings will appear here.");

        SetAction(mainButtons[0], PauseMenuButton.ButtonAction.Resume, null);
        SetAction(mainButtons[1], PauseMenuButton.ButtonAction.OpenPage, inventory);
        SetAction(mainButtons[2], PauseMenuButton.ButtonAction.OpenPage, quests);
        SetAction(mainButtons[3], PauseMenuButton.ButtonAction.OpenPage, settings);
        SetAction(mainButtons[4], PauseMenuButton.ButtonAction.MainMenu, null);

        // ---- wire the menu
        SerializedObject so = new SerializedObject(menu);
        so.FindProperty("menuGroup").objectReferenceValue = group;
        so.FindProperty("titleLabel").objectReferenceValue = title;
        so.FindProperty("chapterLabel").objectReferenceValue = chapter;
        so.FindProperty("footerLabel").objectReferenceValue = footer;
        so.FindProperty("mainPage").objectReferenceValue = mainPage;
        SerializedProperty pages = so.FindProperty("pages");
        pages.arraySize = 4;
        pages.GetArrayElementAtIndex(0).objectReferenceValue = mainPage;
        pages.GetArrayElementAtIndex(1).objectReferenceValue = inventory;
        pages.GetArrayElementAtIndex(2).objectReferenceValue = quests;
        pages.GetArrayElementAtIndex(3).objectReferenceValue = settings;
        so.ApplyModifiedPropertiesWithoutUndo();

        inventory.gameObject.SetActive(false);
        quests.gameObject.SetActive(false);
        settings.gameObject.SetActive(false);

        // ---- save
        System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(PrefabPath));
        PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);

        AssetDatabase.SaveAssets();
        Debug.Log("Pause Menu prefab built: " + PrefabPath);
    }

    // -----------------------------------------------------------------
    // PIECES
    // -----------------------------------------------------------------

    private static PauseMenuButton MenuButton(Transform parent, string label, Vector2 pos)
    {
        GameObject go = New("Button - " + label, parent);
        Rect(go, pos, new Vector2(524, 62));

        // border = full rect, fill = inset by 1 px
        Image border = go.AddComponent<Image>();
        border.color = new Color(0.33f, 0.30f, 0.25f, 1f);

        GameObject fillGO = New("Fill", go.transform);
        RectTransform fr = (RectTransform)fillGO.transform;
        fr.anchorMin = Vector2.zero; fr.anchorMax = Vector2.one;
        fr.offsetMin = new Vector2(1, 1); fr.offsetMax = new Vector2(-1, -1);
        Image fill = fillGO.AddComponent<Image>();
        fill.color = new Color(0.085f, 0.078f, 0.068f, 1f);
        fill.raycastTarget = false;

        TMP_Text text = Text("Label", go.transform, label, cinzel, 30, new Color(0.84f, 0.80f, 0.72f), Vector2.zero, new Vector2(480, 50));
        text.characterSpacing = 3f;

        GameObject marker = DiamondFilled("Selected Marker", go.transform, Vector2.zero, 7f);
        marker.SetActive(false);

        Button button = go.AddComponent<Button>();
        button.targetGraphic = border;
        button.transition = Selectable.Transition.None;

        PauseMenuButton pmb = go.AddComponent<PauseMenuButton>();
        Set(pmb, "label", label);
        Set(pmb, "border", border);
        Set(pmb, "fill", fill);
        Set(pmb, "labelText", text);
        Set(pmb, "selectedMarker", marker);

        return pmb;
    }

    private static void SetAction(PauseMenuButton b, PauseMenuButton.ButtonAction action, PauseMenuPage page)
    {
        SerializedObject so = new SerializedObject(b);
        so.FindProperty("action").enumValueIndex = (int)action;
        so.FindProperty("page").objectReferenceValue = page;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static PauseMenuPage SubPage(Transform panel, string title, string body)
    {
        GameObject page = New("Page - " + title, panel);
        Stretch(page);
        PauseMenuPage p = page.AddComponent<PauseMenuPage>();

        DiamondOutline("Diamond", page.transform, new Vector2(0, 301), 13f);
        Text("Title", page.transform, title, cinzel, 54, Gold, new Vector2(0, 250), new Vector2(560, 70));
        Img("Divider", page.transform, Divider, new Vector2(0, 198), new Vector2(524, 1), false);

        GameObject content = New("Content (build the page here)", page.transform);
        Rect(content, new Vector2(0, -20), new Vector2(524, 380));
        Text("Placeholder", content.transform, body, cormorant, 28, Muted, Vector2.zero, new Vector2(500, 120));

        PauseMenuButton back = MenuButton(page.transform, "Back", new Vector2(0, -268));
        SetAction(back, PauseMenuButton.ButtonAction.Back, null);

        Set(p, "firstSelected", back.GetComponent<Button>());
        return p;
    }

    // panel fill + 1 px gold border + corner brackets
    private static void Frame(Transform panel, Vector2 size)
    {
        Img("Border", panel, PanelBorder, Vector2.zero, size, false);
        Image fill = Img("Fill", panel, PanelFill, Vector2.zero, size - new Vector2(2, 2), false);
        fill.raycastTarget = true;   // clicks on the panel don't fall through

        float hx = size.x * 0.5f + 2f, hy = size.y * 0.5f + 2f, len = 14f, th = 2f;
        Color c = GoldDeep;

        foreach (int sx in new[] { -1, 1 })
        foreach (int sy in new[] { -1, 1 })
        {
            Img("Corner H", panel, c, new Vector2(sx * (hx - len * 0.5f), sy * hy), new Vector2(len, th), false);
            Img("Corner V", panel, c, new Vector2(sx * hx, sy * (hy - len * 0.5f)), new Vector2(th, len), false);
        }
    }

    private static GameObject DiamondOutline(string name, Transform parent, Vector2 pos, float side)
    {
        GameObject outer = New(name, parent);
        Rect(outer, pos, new Vector2(side, side));
        outer.transform.localRotation = Quaternion.Euler(0, 0, 45);
        outer.AddComponent<Image>().color = GoldDeep;

        GameObject inner = New("Inner", outer.transform);
        Rect(inner, Vector2.zero, new Vector2(side - 3f, side - 3f));
        inner.AddComponent<Image>().color = PanelFill;

        foreach (Image i in outer.GetComponentsInChildren<Image>()) i.raycastTarget = false;
        return outer;
    }

    private static GameObject DiamondFilled(string name, Transform parent, Vector2 pos, float side)
    {
        GameObject d = New(name, parent);
        Rect(d, pos, new Vector2(side, side));
        d.transform.localRotation = Quaternion.Euler(0, 0, 45);
        Image img = d.AddComponent<Image>();
        img.color = GoldDeep;
        img.raycastTarget = false;
        return d;
    }

    // -----------------------------------------------------------------
    // HELPERS
    // -----------------------------------------------------------------

    private static GameObject New(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        go.layer = LayerMask.NameToLayer("UI");
        return go;
    }

    private static void Rect(GameObject go, Vector2 pos, Vector2 size)
    {
        RectTransform r = (RectTransform)go.transform;
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
        r.anchoredPosition = pos;
        r.sizeDelta = size;
    }

    private static void Stretch(GameObject go)
    {
        RectTransform r = (RectTransform)go.transform;
        r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
        r.offsetMin = Vector2.zero; r.offsetMax = Vector2.zero;
    }

    private static Image Img(string name, Transform parent, Color color, Vector2 pos, Vector2 size, bool stretch)
    {
        GameObject go = New(name, parent);

        if (stretch) Stretch(go);
        else Rect(go, pos, size);

        Image img = go.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = stretch;   // the dim layer blocks clicks to the game
        return img;
    }

    private static TMP_Text Text(string name, Transform parent, string value, TMP_FontAsset font, float size, Color color, Vector2 pos, Vector2 box)
    {
        GameObject go = New(name, parent);
        Rect(go, pos, box);

        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
        t.text = value;
        if (font != null) t.font = font;
        t.fontSize = size;
        t.color = color;
        t.alignment = TextAlignmentOptions.Center;
        t.textWrappingMode = TextWrappingModes.Normal;
        t.raycastTarget = false;
        return t;
    }

    private static void Set(Object target, string field, object value)
    {
        SerializedObject so = new SerializedObject(target);
        SerializedProperty p = so.FindProperty(field);

        if (value is string) p.stringValue = (string)value;
        else p.objectReferenceValue = value as Object;

        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
