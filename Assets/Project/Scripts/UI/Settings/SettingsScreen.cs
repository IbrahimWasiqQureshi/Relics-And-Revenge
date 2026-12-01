using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// =====================================================================
// SETTINGS SCREEN  (full screen, from the main menu or the pause menu)
//
//   SettingsScreen.Open(onClose)
//
// Tabs: Graphics / Audio / Controls / Gameplay. Left: the options of the
// tab. Right: what the selected option does (brightness shows a test
// pattern), Apply and Back. Nothing changes until you press Apply;
// Back / Esc throws away unapplied changes. [F] restores the defaults.
//   [↑ ↓] select   [← →] adjust   [Q / E] tab   mouse works everywhere
// =====================================================================

public class SettingsScreen : MonoBehaviour
{
    public static bool IsOpen { get { return instance != null; } }

    private static SettingsScreen instance;

    // palette
    static readonly Color Gold = new Color(0.86f, 0.74f, 0.52f, 1f);
    static readonly Color GoldDim = new Color(0.62f, 0.51f, 0.33f, 1f);
    static readonly Color Cream = new Color(0.86f, 0.82f, 0.74f, 1f);
    static readonly Color Dim = new Color(0.60f, 0.57f, 0.51f, 1f);
    static readonly Color Edge = new Color(0.42f, 0.35f, 0.22f, 0.9f);
    static readonly Color Line = new Color(0.42f, 0.35f, 0.22f, 0.55f);
    static readonly Color Box = new Color(0.06f, 0.05f, 0.04f, 0.95f);
    static readonly Color RowSel = new Color(0.16f, 0.135f, 0.10f, 0.95f);
    static readonly Color TabSel = new Color(0.17f, 0.14f, 0.10f, 1f);

    private enum Kind { Choice, Slider, Toggle }

    private class Setting
    {
        public string label, title, help;
        public Kind kind;
        public bool brightnessPreview;
        // choice
        public Func<string[]> options;
        public Func<SettingsData, int> getIndex;
        public Action<SettingsData, int> setIndex;
        // slider
        public int min, max, step;
        public string suffix = "";
        public Func<SettingsData, int> getValue;
        public Action<SettingsData, int> setValue;
        // toggle
        public Func<SettingsData, bool> getBool;
        public Action<SettingsData, bool> setBool;
    }

    private class Tab { public string name, section; public List<Setting> settings = new List<Setting>(); }

    private class RowUI
    {
        public Image back;
        public TextMeshProUGUI label, value;
        public RectTransform track, box;
        public Image trackFill, handle, knob, toggleBox;
        public Image[] boxEdges;
    }

    private readonly List<Tab> tabs = new List<Tab>();
    private readonly List<RowUI> rowUI = new List<RowUI>();
    private readonly List<Image> tabBacks = new List<Image>(), tabLines = new List<Image>();
    private readonly List<TextMeshProUGUI> tabLabels = new List<TextMeshProUGUI>();

    private SettingsData pending;
    private int tab, focus;               // focus: rows..., then Apply, Back
    private Action onClose;

    private TMP_FontAsset titleFont, bodyFont;
    private RectTransform layout, rowsRoot;
    private TextMeshProUGUI sectionTitle, presetText, helpTitle, helpText, note;
    private RectTransform preview;
    private Image[] previewDiamonds;
    private Image applyFill, backFill, applyDiamond, backDiamond;
    private Image[] applyEdges, backEdges;
    private TextMeshProUGUI applyLabel, backLabel;
    private CanvasGroup group;
    private float openedAt;

    private Resolution[] resolutions;

    // ===============================================================

    public static void Open(Action onClose)
    {
        if (instance != null) return;
        GameObject go = new GameObject("Settings Screen");
        instance = go.AddComponent<SettingsScreen>();
        instance.onClose = onClose;
    }

    private void Awake()
    {
        pending = GameSettings.Current.Clone();
        GameUIStyle st = GameUIStyle.Get();
        titleFont = st.titleTMP;
        bodyFont = st.bodyTMP;
        resolutions = UniqueResolutions();
        DefineSettings();
        Build();
        ShowTab(0);
        openedAt = Time.unscaledTime;
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    private void Close()
    {
        Action cb = onClose;
        Destroy(gameObject);
        instance = null;
        if (cb != null) cb();
    }

    // ===============================================================
    // THE OPTIONS
    // ===============================================================

    private void DefineSettings()
    {
        Tab g = new Tab { name = "Graphics", section = "Display & Rendering" };
        g.settings.Add(new Setting
        {
            label = "Display mode", kind = Kind.Choice,
            help = "Fullscreen gives the best performance. Borderless lets you switch windows quickly. Windowed runs the game in a window.",
            options = () => new[] { "Fullscreen", "Borderless", "Windowed" },
            getIndex = d => d.displayMode, setIndex = (d, i) => d.displayMode = i
        });
        g.settings.Add(new Setting
        {
            label = "Resolution", kind = Kind.Choice,
            help = "The size of the picture. Your screen's own resolution looks sharpest.",
            options = () => Array.ConvertAll(resolutions, r => r.width + " × " + r.height),
            getIndex = d => ResolutionIndex(d), setIndex = (d, i) => { d.resolutionW = resolutions[i].width; d.resolutionH = resolutions[i].height; }
        });
        g.settings.Add(new Setting
        {
            label = "Graphics quality", kind = Kind.Choice,
            help = "Shadows, textures and detail. Lower it if the game runs slowly.",
            options = () => QualitySettings.names,
            getIndex = d => Mathf.Clamp(d.quality, 0, QualitySettings.names.Length - 1), setIndex = (d, i) => d.quality = i
        });
        g.settings.Add(new Setting
        {
            label = "Brightness", kind = Kind.Slider, min = 0, max = 100, step = 5, brightnessPreview = true,
            help = "Adjust until the darkest seal is barely visible. Preserve the shadows; not every path should be revealed.",
            getValue = d => d.brightness, setValue = (d, v) => d.brightness = v
        });
        g.settings.Add(new Setting
        {
            label = "Anti-aliasing", kind = Kind.Choice,
            help = "Smooths jagged edges. Higher values cost more performance.",
            options = () => new[] { "Off", "2×", "4×", "8×" },
            getIndex = d => d.antiAliasing >= 8 ? 3 : d.antiAliasing >= 4 ? 2 : d.antiAliasing >= 2 ? 1 : 0,
            setIndex = (d, i) => d.antiAliasing = i == 0 ? 0 : 1 << i
        });
        g.settings.Add(new Setting
        {
            label = "Vertical sync", kind = Kind.Toggle,
            help = "Matches the frame rate to your screen and stops tearing. When on, the frame rate limit is your screen's refresh rate.",
            getBool = d => d.vsync, setBool = (d, b) => d.vsync = b
        });
        g.settings.Add(new Setting
        {
            label = "Frame rate limit", kind = Kind.Choice,
            help = "The highest frame rate the game will run at (used when vertical sync is off).",
            options = () => new[] { "30 FPS", "60 FPS", "120 FPS", "144 FPS", "Unlimited" },
            getIndex = d => Array.IndexOf(FrameLimits, d.frameLimit) < 0 ? 1 : Array.IndexOf(FrameLimits, d.frameLimit),
            setIndex = (d, i) => d.frameLimit = FrameLimits[i]
        });
        tabs.Add(g);

        Tab a = new Tab { name = "Audio", section = "Sound" };
        a.settings.Add(new Setting
        {
            label = "Master volume", kind = Kind.Slider, min = 0, max = 100, step = 5, suffix = "%",
            help = "The volume of everything in the game.",
            getValue = d => d.masterVolume, setValue = (d, v) => d.masterVolume = v
        });
        a.settings.Add(new Setting
        {
            label = "Sound in background", kind = Kind.Toggle,
            help = "Keep playing sound when the game window is not in focus.",
            getBool = d => d.audioInBackground, setBool = (d, b) => d.audioInBackground = b
        });
        tabs.Add(a);

        Tab c = new Tab { name = "Controls", section = "Camera & Input" };
        c.settings.Add(new Setting
        {
            label = "Mouse sensitivity", kind = Kind.Slider, min = 20, max = 200, step = 10, suffix = "%",
            help = "How fast the camera turns with the mouse.",
            getValue = d => d.mouseSensitivity, setValue = (d, v) => d.mouseSensitivity = v
        });
        c.settings.Add(new Setting
        {
            label = "Controller sensitivity", kind = Kind.Slider, min = 20, max = 200, step = 10, suffix = "%",
            help = "How fast the camera turns with the right stick of a controller.",
            getValue = d => d.padSensitivity, setValue = (d, v) => d.padSensitivity = v
        });
        c.settings.Add(new Setting
        {
            label = "Invert camera Y", kind = Kind.Toggle,
            help = "Moving up looks down, like a flight stick.",
            getBool = d => d.invertY, setBool = (d, b) => d.invertY = b
        });
        tabs.Add(c);

        Tab p = new Tab { name = "Gameplay", section = "Experience" };
        p.settings.Add(new Setting
        {
            label = "Camera shake", kind = Kind.Slider, min = 0, max = 100, step = 10, suffix = "%",
            help = "How much the camera shakes when blows land, shields block and bosses roar.",
            getValue = d => d.cameraShake, setValue = (d, v) => d.cameraShake = v
        });
        p.settings.Add(new Setting
        {
            label = "Subtitles", kind = Kind.Toggle,
            help = "Show spoken lines (the Ancient Voice, merchants, bosses) at the bottom of the screen.",
            getBool = d => d.subtitles, setBool = (d, b) => d.subtitles = b
        });
        tabs.Add(p);
    }

    private static readonly int[] FrameLimits = { 30, 60, 120, 144, 0 };

    private int ResolutionIndex(SettingsData d)
    {
        int w = d.resolutionW > 0 ? d.resolutionW : Screen.currentResolution.width;
        int h = d.resolutionH > 0 ? d.resolutionH : Screen.currentResolution.height;
        for (int i = 0; i < resolutions.Length; i++)
            if (resolutions[i].width == w && resolutions[i].height == h) return i;
        return resolutions.Length - 1;
    }

    private static Resolution[] UniqueResolutions()
    {
        List<Resolution> list = new List<Resolution>();
        foreach (Resolution r in Screen.resolutions)
        {
            if (r.height < 600) continue;
            bool dup = false;
            foreach (Resolution o in list) if (o.width == r.width && o.height == r.height) dup = true;
            if (!dup) list.Add(r);
        }
        if (list.Count == 0) list.Add(Screen.currentResolution);
        return list.ToArray();
    }

    // ===============================================================
    // INPUT
    // ===============================================================

    private void Update()
    {
        if (Time.unscaledTime - openedAt < 0.05f) return; // the key that opened us

        if (openRow >= 0) { UpdateDropdown(); return; }

        int rows = tabs[tab].settings.Count;
        if ((Input.GetKeyDown(KeyCode.UpArrow) || GameInput.PadDown(Act.Up)) || Input.GetKeyDown(KeyCode.W)) SetFocus((focus - 1 + rows + 2) % (rows + 2));
        if ((Input.GetKeyDown(KeyCode.DownArrow) || GameInput.PadDown(Act.Down)) || Input.GetKeyDown(KeyCode.S)) SetFocus((focus + 1) % (rows + 2));
        if ((Input.GetKeyDown(KeyCode.LeftArrow) || GameInput.PadDown(Act.Left)) || Input.GetKeyDown(KeyCode.A)) Adjust(focus, -1);
        if ((Input.GetKeyDown(KeyCode.RightArrow) || GameInput.PadDown(Act.Right)) || Input.GetKeyDown(KeyCode.D)) Adjust(focus, 1);
        if ((Input.GetKeyDown(KeyCode.Q) || GameInput.PadDown(Act.TabPrev))) ShowTab((tab - 1 + tabs.Count) % tabs.Count);
        if ((Input.GetKeyDown(KeyCode.E) || GameInput.PadDown(Act.TabNext))) ShowTab((tab + 1) % tabs.Count);
        if ((Input.GetKeyDown(KeyCode.F) || GameInput.PadDown(Act.Special))) { pending = GameSettings.Defaults(); RefreshAll(); }
        if (Input.GetKeyDown(KeyCode.Return) || (Input.GetKeyDown(KeyCode.KeypadEnter) || GameInput.PadDown(Act.Submit)) || Input.GetKeyDown(KeyCode.Space)) Submit(focus);
        if (Input.GetKeyDown(KeyCode.Escape) || (Input.GetKeyDown(KeyCode.Backspace) || GameInput.PadDown(Act.Cancel))) Close();
    }

    private void Adjust(int row, int dir)
    {
        List<Setting> list = tabs[tab].settings;
        if (row < 0 || row >= list.Count) return;
        Setting s = list[row];
        switch (s.kind)
        {
            case Kind.Choice:
                int n = s.options().Length;
                s.setIndex(pending, ((s.getIndex(pending) + dir) % n + n) % n);
                break;
            case Kind.Slider:
                s.setValue(pending, Mathf.Clamp(s.getValue(pending) + dir * s.step, s.min, s.max));
                break;
            case Kind.Toggle:
                s.setBool(pending, !s.getBool(pending));
                break;
        }
        RefreshAll();
    }

    private void Submit(int index)
    {
        int rows = tabs[tab].settings.Count;
        if (index == rows) { GameSettings.Save(pending); pending = GameSettings.Current.Clone(); RefreshAll(); }
        else if (index == rows + 1) Close();
        else if (tabs[tab].settings[index].kind == Kind.Choice) OpenDropdown(index);
        else Adjust(index, 1);
    }

    private void SetFocus(int index)
    {
        focus = index;
        RefreshAll();
    }

    private void SetSliderFromPointer(int row, PointerEventData e)
    {
        Setting s = tabs[tab].settings[row];
        RowUI ui = rowUI[row];
        Vector2 local;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(ui.track, e.position, e.pressEventCamera, out local)) return;
        float t = Mathf.Clamp01(local.x / ui.track.rect.width);
        int v = Mathf.RoundToInt(Mathf.Lerp(s.min, s.max, t) / s.step) * s.step;
        s.setValue(pending, Mathf.Clamp(v, s.min, s.max));
        focus = row;
        RefreshAll();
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

        GameObject cgo = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(CanvasGroup));
        cgo.transform.SetParent(transform, false);
        Canvas canvas = cgo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;
        CanvasScaler cs = cgo.GetComponent<CanvasScaler>();
        cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        cs.referenceResolution = new Vector2(1920f, 1080f);
        cs.matchWidthOrHeight = 0.5f;
        group = cgo.GetComponent<CanvasGroup>();

        // full-screen background (dark, warmer at the top)
        GameObject bg = new GameObject("Background", typeof(RectTransform));
        bg.transform.SetParent(cgo.transform, false);
        RectTransform brt = (RectTransform)bg.transform;
        brt.anchorMin = Vector2.zero; brt.anchorMax = Vector2.one; brt.offsetMin = brt.offsetMax = Vector2.zero;
        RawImage bgi = bg.AddComponent<RawImage>();
        bgi.texture = Gradient(new Color(0.125f, 0.11f, 0.095f, 1f), new Color(0.045f, 0.04f, 0.035f, 1f));
        bgi.raycastTarget = true;

        GameObject lgo = new GameObject("Layout (1920x1080)", typeof(RectTransform));
        lgo.transform.SetParent(cgo.transform, false);
        layout = (RectTransform)lgo.transform;
        layout.anchorMin = layout.anchorMax = layout.pivot = new Vector2(0.5f, 0.5f);
        layout.sizeDelta = new Vector2(1920f, 1080f);
        lgo.AddComponent<FitLayoutToScreen>();

        // header
        DiamondOutline(layout, 72f, 86f, 20f, Gold);
        TextMeshProUGUI title = Text(layout, titleFont, 56f, Gold, TextAlignmentOptions.Left, "Settings");
        title.fontStyle = FontStyles.SmallCaps;
        Place(title.rectTransform, 104f, 50f, 600f, 76f);
        TextMeshProUGUI sub = Text(layout, bodyFont, 26f, Dim, TextAlignmentOptions.Right, "Configure your experience");
        Place(sub.rectTransform, 1160f, 68f, 700f, 40f);
        HLine(layout, 60f, 128f, 1800f, Line);

        // tabs
        for (int i = 0; i < 4; i++)
        {
            int index = i;
            Image tb = NewImage(layout, new Color(0, 0, 0, 0));
            tb.raycastTarget = true;
            Place(tb.rectTransform, 60f + i * 222f, 184f, 210f, 58f);
            TextMeshProUGUI tl = Text(tb.rectTransform, titleFont, 26f, Dim, TextAlignmentOptions.Center, "");
            tl.fontStyle = FontStyles.SmallCaps;
            Fill(tl.rectTransform);
            Image line = NewImage(tb.rectTransform, Edge);
            Place(line.rectTransform, 0f, 56f, 210f, 2f);
            Pointer(tb.gameObject, null, () => ShowTab(index));
            tabBacks.Add(tb); tabLabels.Add(tl); tabLines.Add(line);
        }

        // left panel
        Frame(layout, 60f, 268f, 1180f, 650f);
        sectionTitle = Text(layout, titleFont, 26f, Gold, TextAlignmentOptions.Left, "");
        sectionTitle.fontStyle = FontStyles.SmallCaps;
        Place(sectionTitle.rectTransform, 94f, 296f, 700f, 40f);
        presetText = Text(layout, bodyFont, 24f, Dim, TextAlignmentOptions.Right, "");
        Place(presetText.rectTransform, 806f, 298f, 400f, 40f);
        HLine(layout, 94f, 351f, 1112f, Line);
        GameObject rr = new GameObject("Rows", typeof(RectTransform));
        rr.transform.SetParent(layout, false);
        rowsRoot = (RectTransform)rr.transform;
        Place(rowsRoot, 94f, 372f, 1112f, 520f);

        // right panel
        Frame(layout, 1264f, 268f, 596f, 650f);
        DiamondOutline(layout, 1312f, 319f, 14f, Gold);
        helpTitle = Text(layout, titleFont, 32f, Gold, TextAlignmentOptions.Left, "");
        helpTitle.fontStyle = FontStyles.SmallCaps;
        Place(helpTitle.rectTransform, 1342f, 296f, 480f, 48f);
        HLine(layout, 1298f, 362f, 528f, Line);
        helpText = Text(layout, bodyFont, 29f, Cream, TextAlignmentOptions.TopLeft, "");
        helpText.enableWordWrapping = true;
        helpText.lineSpacing = -4f;
        Place(helpText.rectTransform, 1298f, 388f, 528f, 120f);

        Image pv = NewImage(layout, new Color(0.03f, 0.028f, 0.025f, 1f));
        Place(pv.rectTransform, 1298f, 518f, 528f, 130f);
        preview = pv.rectTransform;
        previewDiamonds = new Image[3];
        for (int i = 0; i < 3; i++) previewDiamonds[i] = DiamondOutline(preview, 184f + i * 80f, 65f, 36f, Gold);

        note = Text(layout, bodyFont, 24f, Dim, TextAlignmentOptions.Left, "");
        Place(note.rectTransform, 1298f, 670f, 528f, 36f);

        MakeButton("Apply", 726f, out applyFill, out applyEdges, out applyLabel, out applyDiamond, () => { SetFocus(tabs[tab].settings.Count); Submit(focus); }, () => SetFocus(tabs[tab].settings.Count));
        MakeButton("Back", 802f, out backFill, out backEdges, out backLabel, out backDiamond, Close, () => SetFocus(tabs[tab].settings.Count + 1));

        // footer
        TextMeshProUGUI hl = Text(layout, bodyFont, 25f, Dim, TextAlignmentOptions.Left, "");
        InputHintText.On(hl, "{↑ ↓}  Select      {← →}  Adjust      {Q / E}  Category");
        Place(hl.rectTransform, 60f, 952f, 900f, 40f);
        TextMeshProUGUI hr = Text(layout, bodyFont, 25f, Dim, TextAlignmentOptions.Right, "");
        InputHintText.On(hr, "{F}  Restore defaults      {Esc}  Back");
        Place(hr.rectTransform, 960f, 952f, 900f, 40f);
    }

    private void MakeButton(string text, float y, out Image fill, out Image[] edges, out TextMeshProUGUI label, out Image diamond, Action click, Action hover)
    {
        fill = NewImage(layout, Box);
        fill.raycastTarget = true;
        Place(fill.rectTransform, 1298f, y, 528f, 62f);
        edges = Outline(fill.rectTransform, Edge);
        label = Text(fill.rectTransform, titleFont, 28f, Cream, TextAlignmentOptions.Center, text);
        label.fontStyle = FontStyles.SmallCaps;
        label.characterSpacing = 4f;
        Fill(label.rectTransform);
        float tw = label.GetPreferredValues(text).x;
        diamond = NewImage(fill.rectTransform, Gold);
        RectTransform d = diamond.rectTransform;
        d.anchorMin = d.anchorMax = new Vector2(0.5f, 0.5f);
        d.sizeDelta = new Vector2(8f, 8f);
        d.anchoredPosition = new Vector2(-tw * 0.5f - 24f, 0f);
        d.localRotation = Quaternion.Euler(0f, 0f, 45f);
        Pointer(fill.gameObject, hover, click);
    }

    // ---------------------------------------------------------------

    private void ShowTab(int index)
    {
        CloseDropdown();
        tab = index;
        focus = 0;
        for (int i = 0; i < tabBacks.Count; i++)
        {
            bool sel = i == tab;
            tabLabels[i].text = i < tabs.Count ? tabs[i].name : "";
            tabBacks[i].color = sel ? TabSel : new Color(0, 0, 0, 0);
            tabLabels[i].color = sel ? Gold : Dim;
            tabLines[i].color = sel ? Gold : Edge;
            tabLines[i].rectTransform.sizeDelta = new Vector2(210f, sel ? 3f : 2f);
        }
        sectionTitle.text = tabs[tab].section;
        BuildRows();
        RefreshAll();
    }

    private void BuildRows()
    {
        for (int i = rowsRoot.childCount - 1; i >= 0; i--) Destroy(rowsRoot.GetChild(i).gameObject);
        rowUI.Clear();

        List<Setting> list = tabs[tab].settings;
        for (int i = 0; i < list.Count; i++)
        {
            Setting s = list[i];
            int row = i;
            RowUI ui = new RowUI();
            float y = i * 70f;

            ui.back = NewImage(rowsRoot, new Color(0, 0, 0, 0));
            ui.back.raycastTarget = true;
            Place(ui.back.rectTransform, 0f, y, 1112f, 70f);
            HLine(rowsRoot, 0f, y + 69f, 1112f, new Color(Line.r, Line.g, Line.b, 0.35f));
            Pointer(ui.back.gameObject, () => { if (openRow < 0) SetFocus(row); }, () =>
            {
                if (s.kind == Kind.Choice) { SetFocus(row); OpenDropdown(row); }
                else if (s.kind == Kind.Toggle) Adjust(row, 1);
            });

            ui.label = Text(ui.back.rectTransform, bodyFont, 31f, Cream, TextAlignmentOptions.Left, s.label);
            Place(ui.label.rectTransform, 20f, 0f, 680f, 70f);

            if (s.kind == Kind.Choice)
            {
                Image box = NewImage(ui.back.rectTransform, Box);
                Place(box.rectTransform, 712f, 11f, 380f, 48f);
                ui.box = box.rectTransform;
                ui.boxEdges = Outline(box.rectTransform, Edge);
                ui.value = Text(box.rectTransform, bodyFont, 28f, Cream, TextAlignmentOptions.Left, "");
                Place(ui.value.rectTransform, 18f, 0f, 310f, 48f);
                Chevron(box.rectTransform, 352f, 24f);
            }
            else if (s.kind == Kind.Slider)
            {
                Image track = NewImage(ui.back.rectTransform, new Color(0.3f, 0.27f, 0.23f, 0.6f));
                track.raycastTarget = true;
                Place(track.rectTransform, 712f, 25f, 320f, 20f);   // tall hit area
                track.color = new Color(0, 0, 0, 0);
                ui.track = track.rectTransform;
                Image rail = NewImage(ui.track, new Color(0.3f, 0.27f, 0.23f, 0.7f));
                Place(rail.rectTransform, 0f, 8.5f, 320f, 3f);
                ui.trackFill = NewImage(ui.track, GoldDim);
                Place(ui.trackFill.rectTransform, 0f, 8.5f, 0f, 3f);
                ui.handle = NewImage(ui.track, Gold);
                Place(ui.handle.rectTransform, 0f, 1f, 8f, 18f);
                ui.value = Text(ui.back.rectTransform, bodyFont, 28f, Cream, TextAlignmentOptions.Left, "");
                Place(ui.value.rectTransform, 1050f, 0f, 80f, 70f);
                SliderDrag drag = track.gameObject.AddComponent<SliderDrag>();
                drag.onPointer = e => SetSliderFromPointer(row, e);
            }
            else
            {
                ui.toggleBox = NewImage(ui.back.rectTransform, Box);
                Place(ui.toggleBox.rectTransform, 712f, 22f, 66f, 26f);
                ui.boxEdges = Outline(ui.toggleBox.rectTransform, Edge);
                ui.knob = NewImage(ui.toggleBox.rectTransform, Dim);
                Place(ui.knob.rectTransform, 4f, 4f, 22f, 18f);
                ui.value = Text(ui.back.rectTransform, bodyFont, 28f, Cream, TextAlignmentOptions.Left, "");
                Place(ui.value.rectTransform, 792f, 0f, 120f, 70f);
            }
            rowUI.Add(ui);
        }
    }

    // ---------------------------------------------------------------

    private void RefreshAll()
    {
        List<Setting> list = tabs[tab].settings;
        for (int i = 0; i < list.Count; i++)
        {
            Setting s = list[i];
            RowUI ui = rowUI[i];
            bool sel = i == focus;
            ui.back.color = sel ? RowSel : new Color(0, 0, 0, 0);
            ui.label.color = sel ? Gold : Cream;

            if (s.kind == Kind.Choice)
            {
                string[] o = s.options();
                int k = Mathf.Clamp(s.getIndex(pending), 0, o.Length - 1);
                ui.value.text = o.Length > 0 ? o[k] : "-";
                foreach (Image e in ui.boxEdges) e.color = sel ? Gold : Edge;
            }
            else if (s.kind == Kind.Slider)
            {
                int v = s.getValue(pending);
                float t = Mathf.InverseLerp(s.min, s.max, v);
                ui.trackFill.rectTransform.sizeDelta = new Vector2(320f * t, 3f);
                ui.handle.rectTransform.anchoredPosition = new Vector2(320f * t - 4f, -1f);
                ui.value.text = v + s.suffix;
            }
            else
            {
                bool on = s.getBool(pending);
                ui.knob.color = on ? Gold : new Color(0.38f, 0.36f, 0.33f, 1f);
                ui.knob.rectTransform.anchoredPosition = new Vector2(on ? 40f : 4f, -4f);
                ui.value.text = on ? "On" : "Off";
                ui.value.color = on ? Gold : Dim;
                foreach (Image e in ui.boxEdges) e.color = sel || on ? Gold : Edge;
            }
        }

        // right panel: about the selected option
        Setting cur = focus < list.Count ? list[focus] : null;
        if (cur != null)
        {
            helpTitle.text = cur.label;
            helpText.text = cur.help;
        }
        bool showPreview = cur != null && cur.brightnessPreview;
        preview.gameObject.SetActive(showPreview);
        if (showPreview)
        {
            // three seals: very dark, dark, bright - seen through the chosen brightness
            float gamma = BrightnessEffect.GammaFor(pending.brightness / 100f);
            float[] baseLevel = { 0.035f, 0.11f, 0.75f };
            for (int i = 0; i < 3; i++)
            {
                float lv = Mathf.Pow(baseLevel[i], gamma);
                previewDiamonds[i].color = new Color(Gold.r * lv / 0.75f, Gold.g * lv / 0.75f, Gold.b * lv / 0.75f, 1f);
            }
        }
        float helpH = helpText.GetPreferredValues(helpText.text, 528f, 0f).y;
        helpText.rectTransform.sizeDelta = new Vector2(528f, helpH);

        string[] q = QualitySettings.names;
        presetText.text = tab == 0 && q.Length > 0 ? "Current preset  ·  " + q[Mathf.Clamp(pending.quality, 0, q.Length - 1)] : "";

        bool dirty = !pending.SameAs(GameSettings.Current);
        note.text = dirty ? "Changes are not saved until applied." : "All changes are applied.";
        note.color = dirty ? Gold : Dim;

        int rows = list.Count;
        StyleButton(applyFill, applyEdges, applyLabel, applyDiamond, focus == rows);
        StyleButton(backFill, backEdges, backLabel, backDiamond, focus == rows + 1);
    }

    private static void StyleButton(Image fill, Image[] edges, TextMeshProUGUI label, Image diamond, bool sel)
    {
        fill.color = sel ? RowSel : Box;
        foreach (Image e in edges) e.color = sel ? Gold : Edge;
        label.color = sel ? Gold : Cream;
        diamond.enabled = sel;
    }

    // ===============================================================
    // DROPDOWN LIST (choice options)
    // ===============================================================

    private const int MaxVisible = 7;
    private const float OptionH = 46f;
    private int openRow = -1, dropSel, dropFirst;
    private GameObject dropRoot;
    private RectTransform dropList;
    private readonly List<Image> dropBacks = new List<Image>();
    private readonly List<TextMeshProUGUI> dropTexts = new List<TextMeshProUGUI>();

    private void OpenDropdown(int row)
    {
        CloseDropdown();
        Setting s = tabs[tab].settings[row];
        string[] options = s.options();
        if (options.Length == 0) return;
        openRow = row;
        dropSel = Mathf.Clamp(s.getIndex(pending), 0, options.Length - 1);
        dropFirst = Mathf.Clamp(dropSel - MaxVisible / 2, 0, Mathf.Max(0, options.Length - MaxVisible));

        // click anywhere else closes it
        dropRoot = new GameObject("Dropdown", typeof(RectTransform));
        dropRoot.transform.SetParent(layout, false);
        RectTransform rr = (RectTransform)dropRoot.transform;
        rr.anchorMin = rr.anchorMax = rr.pivot = new Vector2(0.5f, 0.5f);
        rr.sizeDelta = new Vector2(6000f, 6000f);
        Image blocker = dropRoot.AddComponent<Image>();
        blocker.color = new Color(0f, 0f, 0f, 0f);
        blocker.raycastTarget = true;
        Pointer(dropRoot, null, CloseDropdown);

        // the list sits right under the box (or above it near the bottom of the screen)
        RectTransform box = rowUI[row].box;
        Vector3[] c = new Vector3[4];
        box.GetWorldCorners(c);
        Vector2 bl = layout.InverseTransformPoint(c[0]);   // bottom-left (layout centre = 0,0)
        Vector2 tl = layout.InverseTransformPoint(c[1]);
        int visible = Mathf.Min(MaxVisible, options.Length);
        float h = visible * OptionH + 4f;
        float x = bl.x + 960f;
        float yBelow = 540f - bl.y;            // top-left y in layout space
        float y = yBelow + h > 1040f ? (540f - tl.y) - h : yBelow - 1f;

        Image list = NewImage(layout, new Color(0.05f, 0.043f, 0.036f, 1f));
        list.raycastTarget = true;
        list.transform.SetParent(dropRoot.transform.parent, false);
        list.transform.SetAsLastSibling();
        dropList = list.rectTransform;
        Place(dropList, x, y, 380f, h);
        list.transform.SetParent(rr, true);
        Outline(dropList, Gold);

        dropBacks.Clear();
        dropTexts.Clear();
        for (int i = 0; i < visible; i++)
        {
            int slot = i;
            Image ob = NewImage(dropList, new Color(0, 0, 0, 0));
            ob.raycastTarget = true;
            Place(ob.rectTransform, 2f, 2f + i * OptionH, 376f, OptionH);
            TextMeshProUGUI ot = Text(ob.rectTransform, bodyFont, 27f, Cream, TextAlignmentOptions.Left, "");
            Place(ot.rectTransform, 16f, 0f, 340f, OptionH);
            Pointer(ob.gameObject, () => { dropSel = dropFirst + slot; RefreshDropdown(); }, () => { dropSel = dropFirst + slot; ChooseDropdown(); });
            dropBacks.Add(ob);
            dropTexts.Add(ot);
        }
        RefreshDropdown();
    }

    private void RefreshDropdown()
    {
        if (openRow < 0) return;
        Setting s = tabs[tab].settings[openRow];
        string[] options = s.options();
        int current = s.getIndex(pending);
        if (dropSel < dropFirst) dropFirst = dropSel;
        if (dropSel >= dropFirst + dropBacks.Count) dropFirst = dropSel - dropBacks.Count + 1;
        for (int i = 0; i < dropBacks.Count; i++)
        {
            int k = dropFirst + i;
            bool sel = k == dropSel;
            dropBacks[i].color = sel ? RowSel : new Color(0, 0, 0, 0);
            string mark = k == current ? "   <color=#8A8174>•</color>" : "";
            dropTexts[i].text = (k < options.Length ? options[k] : "") + mark;
            dropTexts[i].color = sel ? Gold : Cream;
        }
        }

    private void UpdateDropdown()
    {
        int n = tabs[tab].settings[openRow].options().Length;
        if ((Input.GetKeyDown(KeyCode.UpArrow) || GameInput.PadDown(Act.Up)) || Input.GetKeyDown(KeyCode.W)) { dropSel = Mathf.Max(0, dropSel - 1); RefreshDropdown(); }
        if ((Input.GetKeyDown(KeyCode.DownArrow) || GameInput.PadDown(Act.Down)) || Input.GetKeyDown(KeyCode.S)) { dropSel = Mathf.Min(n - 1, dropSel + 1); RefreshDropdown(); }
        float wheel = Input.mouseScrollDelta.y;
        if (wheel > 0.1f) { dropSel = Mathf.Max(0, dropSel - 1); RefreshDropdown(); }
        if (wheel < -0.1f) { dropSel = Mathf.Min(n - 1, dropSel + 1); RefreshDropdown(); }
        if (Input.GetKeyDown(KeyCode.Return) || (Input.GetKeyDown(KeyCode.KeypadEnter) || GameInput.PadDown(Act.Submit)) || Input.GetKeyDown(KeyCode.Space)) ChooseDropdown();
        if (Input.GetKeyDown(KeyCode.Escape) || (Input.GetKeyDown(KeyCode.Backspace) || GameInput.PadDown(Act.Cancel))) CloseDropdown();
    }

    private void ChooseDropdown()
    {
        if (openRow < 0) return;
        tabs[tab].settings[openRow].setIndex(pending, dropSel);
        CloseDropdown();
        RefreshAll();
    }

    private void CloseDropdown()
    {
        openRow = -1;
        if (dropRoot != null) Destroy(dropRoot);
        dropRoot = null;
        dropBacks.Clear();
        dropTexts.Clear();
        openedAt = Time.unscaledTime; // don't let the same key press act again
    }

    // ===============================================================
    // small UI helpers
    // ===============================================================

    private static string Key(string k) { return "<color=#8A8174>[ " + k + " ]</color>"; }

    private static void Place(RectTransform rt, float x, float y, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x, -y);
        rt.sizeDelta = new Vector2(w, h);
    }

    private static void Fill(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    private static Image NewImage(Transform parent, Color color)
    {
        GameObject go = new GameObject("Image", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        Image img = go.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    private static TextMeshProUGUI Text(Transform parent, TMP_FontAsset font, float size, Color color, TextAlignmentOptions align, string text)
    {
        GameObject go = new GameObject("Text", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
        if (font != null) t.font = font;
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.enableWordWrapping = false;
        t.raycastTarget = false;
        t.richText = true;
        t.text = text;
        return t;
    }

    private static void HLine(Transform parent, float x, float y, float w, Color c)
    {
        Image l = NewImage(parent, c);
        Place(l.rectTransform, x, y, w, 2f);
    }

    private static Image[] Outline(RectTransform r, Color c)
    {
        float w = r.sizeDelta.x, h = r.sizeDelta.y;
        Image a = NewImage(r, c); Place(a.rectTransform, 0f, 0f, w, 2f);
        Image b = NewImage(r, c); Place(b.rectTransform, 0f, h - 2f, w, 2f);
        Image l = NewImage(r, c); Place(l.rectTransform, 0f, 0f, 2f, h);
        Image rr = NewImage(r, c); Place(rr.rectTransform, w - 2f, 0f, 2f, h);
        return new[] { a, b, l, rr };
    }

    // panel with a thin frame and brighter corner brackets
    private static void Frame(Transform parent, float x, float y, float w, float h)
    {
        Image bg = NewImage(parent, new Color(0.07f, 0.06f, 0.05f, 0.55f));
        Place(bg.rectTransform, x, y, w, h);
        Outline(bg.rectTransform, new Color(Edge.r, Edge.g, Edge.b, 0.6f));
        const float L = 14f, T = 2f;
        float[,] c = { { 0, 0, 1, 1 }, { w, 0, -1, 1 }, { 0, h, 1, -1 }, { w, h, -1, -1 } };
        for (int i = 0; i < 4; i++)
        {
            float cx = c[i, 0], cy = c[i, 1], sx = c[i, 2], sy = c[i, 3];
            Image hz = NewImage(bg.rectTransform, Gold);
            Place(hz.rectTransform, sx > 0 ? cx : cx - L, sy > 0 ? cy : cy - T, L, T);
            Image vt = NewImage(bg.rectTransform, Gold);
            Place(vt.rectTransform, sx > 0 ? cx : cx - T, sy > 0 ? cy : cy - L, T, L);
        }
    }

    private static Image DiamondOutline(Transform parent, float cx, float cy, float size, Color color)
    {
        Image outer = NewImage(parent, color);
        RectTransform rt = outer.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(cx, -cy);
        rt.sizeDelta = new Vector2(size, size);
        rt.localRotation = Quaternion.Euler(0f, 0f, 45f);
        Image inner = NewImage(rt, new Color(0.03f, 0.028f, 0.025f, 1f));
        inner.rectTransform.anchorMin = Vector2.zero; inner.rectTransform.anchorMax = Vector2.one;
        inner.rectTransform.offsetMin = new Vector2(2f, 2f); inner.rectTransform.offsetMax = new Vector2(-2f, -2f);
        return outer;
    }

    // a small "v" made of two bars
    private static void Chevron(Transform parent, float cx, float cy)
    {
        for (int i = 0; i < 2; i++)
        {
            Image bar = NewImage(parent, GoldDim);
            RectTransform r = bar.rectTransform;
            r.anchorMin = r.anchorMax = new Vector2(0f, 1f);
            r.pivot = new Vector2(i == 0 ? 1f : 0f, 0.5f);
            r.sizeDelta = new Vector2(9f, 2f);
            r.anchoredPosition = new Vector2(cx, -cy - 2f);
            r.localRotation = Quaternion.Euler(0f, 0f, i == 0 ? -40f : 40f);
        }
    }

    private static void Pointer(GameObject go, Action enter, Action click)
    {
        MenuRowPointer p = go.AddComponent<MenuRowPointer>();
        p.onEnter = enter;
        p.onClick = click;
    }

    private static Texture2D Gradient(Color top, Color bottom)
    {
        Texture2D t = new Texture2D(1, 64, TextureFormat.RGBA32, false);
        t.wrapMode = TextureWrapMode.Clamp;
        for (int i = 0; i < 64; i++) t.SetPixel(0, i, Color.Lerp(bottom, top, i / 63f));
        t.Apply();
        return t;
    }
}

/// Click / drag on a settings slider.
public class SliderDrag : MonoBehaviour, IPointerDownHandler, IDragHandler
{
    public Action<PointerEventData> onPointer;
    public void OnPointerDown(PointerEventData e) { if (onPointer != null) onPointer(e); }
    public void OnDrag(PointerEventData e) { if (onPointer != null) onPointer(e); }
}
