using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// =====================================================================
// MAIN MENU  (scene "Main Menu", first scene of the build)
//
//   New Game   - starts Level 1 (asks first if a save would be lost)
//   Continue   - back to your last checkpoint (dim when there's no save)
//   Load Game  - your saved journey: chapter, level, when it was saved
//   Settings   - volume, fullscreen, graphics (kept between sessions)
//   Exit
//
// The background is the picture of the level you're in
// (Resources/MenuBackgrounds: element 0 = Level 1, 1 = Level 2 ...).
// The whole screen is built from code; [ ↑ ↓ ] / mouse to choose,
// [ Enter ] to select, [ Esc ] to go back.
// =====================================================================

public class MainMenu : MonoBehaviour
{
    public static bool IsOpen { get; private set; }

    [Header("Fonts")]
    public TMP_FontAsset titleFont;   // Cinzel SDF
    public TMP_FontAsset bodyFont;    // CormorantGaramond SDF

    [Header("Scenes")]
    public string newGameScene = "Level 1";

    // palette (same as the pause menu / journal)
    static readonly Color Gold = new Color(0.86f, 0.74f, 0.52f, 1f);
    static readonly Color GoldDim = new Color(0.55f, 0.45f, 0.29f, 1f);
    static readonly Color Cream = new Color(0.86f, 0.82f, 0.74f, 1f);
    static readonly Color Dim = new Color(0.60f, 0.57f, 0.51f, 1f);
    static readonly Color Fill = new Color(0.075f, 0.062f, 0.05f, 0.78f);
    static readonly Color FillSel = new Color(0.17f, 0.14f, 0.10f, 0.88f);
    static readonly Color Edge = new Color(0.42f, 0.35f, 0.22f, 0.9f);

    private enum Page { Main, Load, Settings, Confirm }

    private class Row
    {
        public RectTransform rect;
        public Image fill, diamond;
        public Image[] edges;
        public TextMeshProUGUI label, value;
        public bool enabled = true;
        public Action onSubmit;
        public Action<int> onChange;   // settings: -1 / +1
    }

    private RectTransform layout, panel;
    private RawImage background;
    private Image fader;
    private TextMeshProUGUI saveStatus, hintsLeft;
    private readonly List<Row> mainRows = new List<Row>();
    private readonly List<Row> panelRows = new List<Row>();
    private List<Row> rows;
    private int selected;
    private Page page = Page.Main;
    private bool busy;

    private bool hasSave;
    private string saveScene, savedAt;

    // ===============================================================

    private void Awake()
    {
        IsOpen = true;
        Time.timeScale = 1f;
        AudioListener.pause = false;
    }

    private void OnDestroy()
    {
        IsOpen = false;
    }

    private void Start()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        hasSave = CheckpointManager.TryGetSaveInfo(out saveScene, out savedAt);

        Build();
        ShowMain(1);
        StartCoroutine(Fade(1f, 0f, 1.2f));
    }

    private void Update()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        // slow drift on the picture
        if (background != null)
        {
            float k = 1.03f + 0.015f * Mathf.Sin(Time.unscaledTime * 0.12f);
            background.rectTransform.localScale = new Vector3(k, k, 1f);
        }

        if (busy || rows == null || rows.Count == 0) return;

        if ((Input.GetKeyDown(KeyCode.UpArrow) || GameInput.PadDown(Act.Up)) || Input.GetKeyDown(KeyCode.W)) Move(-1);
        if ((Input.GetKeyDown(KeyCode.DownArrow) || GameInput.PadDown(Act.Down)) || Input.GetKeyDown(KeyCode.S)) Move(1);
        if ((Input.GetKeyDown(KeyCode.LeftArrow) || GameInput.PadDown(Act.Left)) || Input.GetKeyDown(KeyCode.A)) Change(-1);
        if ((Input.GetKeyDown(KeyCode.RightArrow) || GameInput.PadDown(Act.Right)) || Input.GetKeyDown(KeyCode.D)) Change(1);
        if (Input.GetKeyDown(KeyCode.Return) || (Input.GetKeyDown(KeyCode.KeypadEnter) || GameInput.PadDown(Act.Submit)) || Input.GetKeyDown(KeyCode.Space)) Submit(selected);
        if ((Input.GetKeyDown(KeyCode.Escape) || (Input.GetKeyDown(KeyCode.Backspace) || GameInput.PadDown(Act.Cancel))) && page != Page.Main) ShowMain(page == Page.Load ? 2 : page == Page.Settings ? 3 : 0);
    }

    // ===============================================================
    // NAVIGATION
    // ===============================================================

    private void Move(int dir)
    {
        int n = rows.Count;
        for (int i = 1; i <= n; i++)
        {
            int k = ((selected + dir * i) % n + n) % n;
            if (rows[k].enabled) { Select(k); return; }
        }
    }

    private void Select(int index)
    {
        if (rows == null || index < 0 || index >= rows.Count || !rows[index].enabled) return;
        selected = index;
        for (int i = 0; i < rows.Count; i++) Style(rows[i], i == selected);
    }

    private void Change(int dir)
    {
        Row r = rows[selected];
        if (r.onChange != null) r.onChange(dir);
    }

    private void Submit(int index)
    {
        if (busy || index < 0 || index >= rows.Count) return;
        Row r = rows[index];
        if (!r.enabled) return;
        if (r.onChange != null && r.onSubmit == null) { r.onChange(1); return; }
        if (r.onSubmit != null) r.onSubmit();
    }

    private void Style(Row r, bool sel)
    {
        foreach (Image e in r.edges) e.color = sel ? Gold : Edge;
        r.fill.color = sel ? FillSel : Fill;
        Color text = !r.enabled ? new Color(Cream.r, Cream.g, Cream.b, 0.32f) : sel ? Gold : Cream;
        r.label.color = text;
        if (r.value != null) r.value.color = sel ? Gold : Dim;
        if (r.diamond != null) r.diamond.enabled = sel;
    }

    // ===============================================================
    // PAGES
    // ===============================================================

    private void ShowMain(int select)
    {
        page = Page.Main;
        panel.gameObject.SetActive(false);
        rows = mainRows;
        foreach (Row r in mainRows) Style(r, false);
        if (!mainRows[select].enabled) select = 0;
        Select(select);
        InputHintText.On(hintsLeft, "{↑ ↓}  Navigate      {Enter}  Select");
    }

    private void OpenPanel(Page p, string title)
    {
        page = p;
        ClearPanel();
        panel.gameObject.SetActive(true);
        TextMeshProUGUI t = Text("Title", panel, titleFont, 34f, Gold, TextAlignmentOptions.Left);
        t.text = title;
        t.fontStyle = FontStyles.SmallCaps;
        Place(t.rectTransform, 40f, 26f, 600f, 50f);
        Line(panel, 40f, 82f, 600f);
        // dim the main buttons while a page is open
        foreach (Row r in mainRows) Style(r, false);
    }

    private void ShowConfirmNewGame()
    {
        OpenPanel(Page.Confirm, "Begin a New Journey");
        Para("Your saved journey will be lost.\nThis cannot be undone.", 104f);
        panelRows.Add(PanelRow("Begin anew", 210f, StartNewGame));
        panelRows.Add(PanelRow("Cancel", 286f, () => ShowMain(0)));
        rows = panelRows;
        Select(1);
        InputHintText.On(hintsLeft, "{↑ ↓}  Navigate      {Enter}  Select      {Esc}  Back");
    }

    private void ShowLoad()
    {
        OpenPanel(Page.Load, "Load Game");
        if (hasSave)
        {
            ChapterInfo c = Chapters.Count > 0 ? Chapters.Current : null;
            string chapter = c != null ? "Chapter " + c.number + "  ·  " + c.title : "The story so far";
            TextMeshProUGUI head = Text("Slot", panel, titleFont, 28f, Cream, TextAlignmentOptions.Left);
            head.text = chapter;
            head.fontStyle = FontStyles.SmallCaps;
            Place(head.rectTransform, 40f, 104f, 600f, 40f);
            Para(LevelName(saveScene) + "\nLast saved  " + savedAt, 146f);
            panelRows.Add(PanelRow("Load", 240f, Continue));
            panelRows.Add(PanelRow("Back", 316f, () => ShowMain(2)));
        }
        else
        {
            Para("No saved journey yet.\nReach a checkpoint to save your progress.", 104f);
            panelRows.Add(PanelRow("Back", 240f, () => ShowMain(2)));
        }
        rows = panelRows;
        Select(0);
        InputHintText.On(hintsLeft, "{↑ ↓}  Navigate      {Enter}  Select      {Esc}  Back");
    }

    private void ShowSettings()
    {
        // the full Settings screen opens on top; back here when it closes
        busy = true;
        SettingsScreen.Open(() => { busy = false; ShowMain(3); });
    }

    // ===============================================================
    // ACTIONS
    // ===============================================================

    private void NewGame()
    {
        if (hasSave) ShowConfirmNewGame();
        else StartNewGame();
    }

    private void StartNewGame()
    {
        CheckpointManager.DeleteSave();   // also resets the quest journal
        if (PlayerInventory.Instance != null) Chronis.SetAmount(0);
        StartCoroutine(LoadScene(newGameScene));
    }

    private void Continue()
    {
        if (!hasSave) return;
        StartCoroutine(LoadScene(saveScene));
    }

    private void Exit()
    {
        busy = true;
        StartCoroutine(QuitRoutine());
    }

    private IEnumerator QuitRoutine()
    {
        yield return Fade(0f, 1f, 0.6f);
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private IEnumerator LoadScene(string scene)
    {
        busy = true;
        yield return Fade(0f, 1f, 0.9f);
        IsOpen = false;
        SceneManager.LoadScene(scene);
    }

    private IEnumerator Fade(float from, float to, float time)
    {
        fader.gameObject.SetActive(true);
        float t = 0f;
        while (t < time)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / time);
            fader.color = new Color(0f, 0f, 0f, Mathf.Lerp(from, to, k * k * (3f - 2f * k)));
            yield return null;
        }
        fader.color = new Color(0f, 0f, 0f, to);
        fader.raycastTarget = to > 0.5f;
        if (to <= 0f) fader.gameObject.SetActive(false);
    }

    private static string LevelName(string scene)
    {
        if (string.IsNullOrEmpty(scene)) return "";
        if (scene == "Level 1") return "Level 1  ·  The Villain's Castle";
        if (scene == "Demo Red") return "The Sanctuary Beyond Time";
        return scene;
    }

    // ===============================================================
    // BUILD
    // ===============================================================

    private void Build()
    {
        if (EventSystem.current == null)
        {
            GameObject es = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            es.transform.SetParent(transform, false);
        }

        GameObject cgo = new GameObject("Main Menu Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        cgo.transform.SetParent(transform, false);
        Canvas canvas = cgo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        CanvasScaler cs = cgo.GetComponent<CanvasScaler>();
        cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        cs.referenceResolution = new Vector2(1920f, 1080f);
        cs.matchWidthOrHeight = 0.5f;

        // background picture (fills the screen, keeps its shape)
        GameObject bgo = new GameObject("Background", typeof(RectTransform));
        bgo.transform.SetParent(cgo.transform, false);
        RectTransform brt = (RectTransform)bgo.transform;
        Stretch(brt);
        Image black = bgo.AddComponent<Image>();
        black.color = new Color(0.03f, 0.03f, 0.035f, 1f);
        GameObject pic = new GameObject("Picture", typeof(RectTransform));
        pic.transform.SetParent(brt, false);
        background = pic.AddComponent<RawImage>();
        background.raycastTarget = false;
        Texture2D tex = PickBackground();
        background.texture = tex;
        background.enabled = tex != null;
        AspectRatioFitter fit = pic.AddComponent<AspectRatioFitter>();
        fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        fit.aspectRatio = tex != null ? (float)tex.width / tex.height : 16f / 9f;

        // darker left side so the buttons read well
        GameObject shade = new GameObject("Shade", typeof(RectTransform));
        shade.transform.SetParent(brt, false);
        Stretch((RectTransform)shade.transform);
        RawImage sh = shade.AddComponent<RawImage>();
        sh.texture = ShadeTexture();
        sh.raycastTarget = false;

        // 1920x1080 layout (scaled down to fit, like the in-game screens)
        GameObject lgo = new GameObject("Layout (1920x1080)", typeof(RectTransform));
        lgo.transform.SetParent(cgo.transform, false);
        layout = (RectTransform)lgo.transform;
        layout.anchorMin = layout.anchorMax = layout.pivot = new Vector2(0.5f, 0.5f);
        layout.sizeDelta = new Vector2(1920f, 1080f);
        lgo.AddComponent<FitLayoutToScreen>();

        // title
        TextMeshProUGUI relics = Text("Title", layout, titleFont, 150f, Gold, TextAlignmentOptions.Center);
        relics.text = "RELICS";
        relics.characterSpacing = 18f;
        Place(relics.rectTransform, 460f, 70f, 1000f, 150f);
        TextMeshProUGUI beyond = Text("Subtitle", layout, titleFont, 44f, Cream, TextAlignmentOptions.Center);
        beyond.text = "BEYOND KINGDOMS";
        beyond.characterSpacing = 14f;
        Place(beyond.rectTransform, 560f, 196f, 800f, 64f);
        // a line either side of the subtitle, clear of the text
        float sw = Mathf.Min(beyond.GetPreferredValues(beyond.text).x, 800f);
        Image l1 = NewImage("Line", layout, new Color(Edge.r, Edge.g, Edge.b, 0.8f)); Place(l1.rectTransform, 960f - sw * 0.5f - 130f, 228f, 100f, 2f);
        Image l2 = NewImage("Line", layout, new Color(Edge.r, Edge.g, Edge.b, 0.8f)); Place(l2.rectTransform, 960f + sw * 0.5f + 30f, 228f, 100f, 2f);

        // buttons
        string[] names = { "New Game", "Continue", "Load Game", "Settings", "Exit" };
        Action[] acts = { NewGame, Continue, ShowLoad, ShowSettings, Exit };
        for (int i = 0; i < names.Length; i++)
        {
            Row r = MakeRow(layout, names[i], 160f, 406f + i * 78f, 410f, 62f, false);
            r.onSubmit = acts[i];
            int index = i;
            Hook(r, () => { if (page == Page.Main) Select(index); }, () => { if (page != Page.Main) ShowMain(index); Select(index); Submit(index); });
            mainRows.Add(r);
        }
        mainRows[1].enabled = hasSave;

        // side panel (load / settings / confirm)
        Image pbg = NewImage("Panel", layout, new Color(0.06f, 0.05f, 0.04f, 0.9f));
        Place(pbg.rectTransform, 640f, 406f, 680f, 400f);
        panel = pbg.rectTransform;
        Outline(panel, Edge);
        panel.gameObject.SetActive(false);

        // footer
        hintsLeft = Text("Hints", layout, bodyFont, 26f, Dim, TextAlignmentOptions.Left);
        Place(hintsLeft.rectTransform, 60f, 962f, 900f, 40f);

        saveStatus = Text("Save Status", layout, bodyFont, 26f, Dim, TextAlignmentOptions.Right);
        saveStatus.text = hasSave ? "Journey saved  ·  " + savedAt : "No saved journey";
        Place(saveStatus.rectTransform, 1060f, 962f, 800f, 40f);
        float tw = Mathf.Min(saveStatus.GetPreferredValues(saveStatus.text).x, 800f);
        Image dia = NewImage("Diamond", layout, Gold);
        Place(dia.rectTransform, 1860f - tw - 30f, 976f, 12f, 12f);
        dia.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
        Image diaIn = NewImage("Inner", dia.rectTransform, hasSave ? new Color(0.08f, 0.07f, 0.05f, 1f) : Gold);
        diaIn.rectTransform.anchorMin = Vector2.zero; diaIn.rectTransform.anchorMax = Vector2.one;
        diaIn.rectTransform.offsetMin = new Vector2(1.6f, 1.6f); diaIn.rectTransform.offsetMax = new Vector2(-1.6f, -1.6f);

        // fader on top
        GameObject fgo = new GameObject("Fader", typeof(RectTransform));
        fgo.transform.SetParent(cgo.transform, false);
        Stretch((RectTransform)fgo.transform);
        fader = fgo.AddComponent<Image>();
        fader.color = Color.black;
    }

private Texture2D PickBackground()
    {
        int level = hasSave && Chapters.Count > 0 ? Mathf.Min(Chapters.CurrentIndex, Chapters.Count - 1) : 0;

        // 1) the list in Resources/MenuBackgrounds.asset
        MenuBackgrounds set = Resources.Load<MenuBackgrounds>("MenuBackgrounds");
        Texture2D tex = set != null ? set.ForLevel(level) : null;
        if (tex != null) return tex;

        // 2) or just images named Level1, Level2 ... in Resources/MenuBackgrounds/
        for (int i = level; i >= 0; i--)
        {
            tex = Resources.Load<Texture2D>("MenuBackgrounds/Level" + (i + 1));
            if (tex != null) return tex;
        }
        return null;
    }

    // ---------------------------------------------------------------

    private Row MakeRow(RectTransform parent, string text, float x, float y, float w, float h, bool withValue)
    {
        Row r = new Row();
        // the button itself is the dark fill; a thin frame of 4 lines sits on it
        r.fill = NewImage("Button - " + text, parent, Fill);
        r.fill.raycastTarget = true;
        r.rect = r.fill.rectTransform;
        Place(r.rect, x, y, w, h);
        r.edges = Outline(r.rect, Edge);

        r.label = Text("Label", r.rect, titleFont, 30f, Cream, withValue ? TextAlignmentOptions.Left : TextAlignmentOptions.Center);
        r.label.text = text;
        r.label.fontStyle = FontStyles.SmallCaps;
        r.label.rectTransform.anchorMin = Vector2.zero; r.label.rectTransform.anchorMax = Vector2.one;
        r.label.rectTransform.offsetMin = new Vector2(withValue ? 30f : 0f, 0f);
        r.label.rectTransform.offsetMax = Vector2.zero;

        // diamond before the text when selected
        float tw = r.label.GetPreferredValues(text).x;
        r.diamond = NewImage("Diamond", r.rect, Gold);
        RectTransform d = r.diamond.rectTransform;
        d.anchorMin = d.anchorMax = new Vector2(withValue ? 0f : 0.5f, 0.5f);
        d.sizeDelta = new Vector2(8f, 8f);
        d.anchoredPosition = new Vector2(withValue ? 16f : -tw * 0.5f - 24f, 0f);
        d.localRotation = Quaternion.Euler(0f, 0f, 45f);

        if (withValue)
        {
            r.value = Text("Value", r.rect, bodyFont, 28f, Dim, TextAlignmentOptions.Right);
            r.value.rectTransform.anchorMin = Vector2.zero; r.value.rectTransform.anchorMax = Vector2.one;
            r.value.rectTransform.offsetMin = Vector2.zero;
            r.value.rectTransform.offsetMax = new Vector2(-30f, 0f);
        }
        return r;
    }

    private Row PanelRow(string text, float y, Action submit)
    {
        Row r = MakeRow(panel, text, 40f, y, 600f, 58f, true);
        r.onSubmit = submit;
        int index = panelRows.Count;
        Hook(r, () => { if (rows == panelRows) Select(index); }, () => { Select(index); Submit(index); });
        return r;
    }

    private void Hook(Row r, Action enter, Action click)
    {
        MenuRowPointer p = r.rect.gameObject.AddComponent<MenuRowPointer>();
        p.onEnter = enter;
        p.onClick = click;
    }

    private void ClearPanel()
    {
        panelRows.Clear();
        for (int i = panel.childCount - 1; i >= 0; i--)
        {
            Transform c = panel.GetChild(i);
            if (c.name != "Edge") Destroy(c.gameObject);
        }
    }

    private void Para(string text, float y)
    {
        TextMeshProUGUI t = Text("Text", panel, bodyFont, 28f, Dim, TextAlignmentOptions.TopLeft);
        t.enableWordWrapping = true;
        t.text = text;
        Place(t.rectTransform, 40f, y, 600f, 100f);
    }

    private static string Key(string k) { return "<color=#8A8174>[ " + k + " ]</color>"; }

    private static void Line(RectTransform parent, float x, float y, float w)
    {
        Image l = NewImage("Line", parent, new Color(Edge.r, Edge.g, Edge.b, 0.6f));
        Place(l.rectTransform, x, y, w, 2f);
    }

    private static Image[] Outline(RectTransform r, Color c)
    {
        float w = r.sizeDelta.x, h = r.sizeDelta.y;
        Image a = NewImage("Edge", r, c); Place(a.rectTransform, 0f, 0f, w, 2f);
        Image b = NewImage("Edge", r, c); Place(b.rectTransform, 0f, h - 2f, w, 2f);
        Image l = NewImage("Edge", r, c); Place(l.rectTransform, 0f, 0f, 2f, h);
        Image rr = NewImage("Edge", r, c); Place(rr.rectTransform, w - 2f, 0f, 2f, h);
        return new[] { a, b, l, rr };
    }

    private static void Place(RectTransform rt, float x, float y, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x, -y);
        rt.sizeDelta = new Vector2(w, h);
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    private static Image NewImage(string name, Transform parent, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        Image img = go.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    private static TextMeshProUGUI Text(string name, Transform parent, TMP_FontAsset font, float size, Color color, TextAlignmentOptions align)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
        if (font != null) t.font = font;
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.enableWordWrapping = false;
        t.raycastTarget = false;
        t.richText = true;
        return t;
    }

    // dark on the left, clear on the right, darker top and bottom
    private static Texture2D ShadeTexture()
    {
        const int w = 64, h = 32;
        Texture2D t = new Texture2D(w, h, TextureFormat.RGBA32, false);
        t.wrapMode = TextureWrapMode.Clamp;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = x / (w - 1f), v = y / (h - 1f);
                float left = Mathf.Clamp01(1f - u / 0.55f);
                left = left * left * 0.55f;
                float edge = Mathf.Max(Mathf.Clamp01(1f - v / 0.18f), Mathf.Clamp01((v - 0.82f) / 0.18f)) * 0.45f;
                t.SetPixel(x, y, new Color(0f, 0f, 0f, Mathf.Clamp01(left + edge)));
            }
        t.Apply();
        return t;
    }
}

/// Mouse hover / click on a menu row.
public class MenuRowPointer : MonoBehaviour, IPointerEnterHandler, IPointerClickHandler
{
    public Action onEnter, onClick;
    public void OnPointerEnter(PointerEventData e) { if (onEnter != null) onEnter(); }
    public void OnPointerClick(PointerEventData e) { if (onClick != null) onClick(); }
}

