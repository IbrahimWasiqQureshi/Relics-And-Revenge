using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// =====================================================================
// QuestJournalUI  =  the Quests page of the pause menu
//
// Sits on "Page - Quests". Builds a full-screen journal from code:
//   left   - the chapters you've reached (finished ones + the current one;
//            chapters still ahead are never listed)
//   right  - the selected chapter: story, objectives (done / current),
//            standing orders and the reward
// Content comes from Chapters / ChapterBook - nothing to edit here.
// [ W / S ] or arrows browse chapters, mouse click works too.
// =====================================================================

public class QuestJournalUI : MonoBehaviour
{
    // palette (matches the pause menu / mock-up)
    static readonly Color Gold = new Color(0.79f, 0.66f, 0.42f, 1f);
    static readonly Color GoldDim = new Color(0.58f, 0.48f, 0.31f, 1f);
    static readonly Color Cream = new Color(0.85f, 0.81f, 0.74f, 1f);
    static readonly Color Dim = new Color(0.56f, 0.53f, 0.47f, 1f);
    static readonly Color Line = new Color(0.45f, 0.37f, 0.23f, 0.55f);
    static readonly Color Frame = new Color(0.42f, 0.35f, 0.22f, 0.85f);
    static readonly Color PanelBg = new Color(0.085f, 0.075f, 0.062f, 0.85f);
    static readonly Color RowSel = new Color(0.17f, 0.15f, 0.12f, 1f);
    static readonly Color Dark = new Color(0.075f, 0.066f, 0.055f, 1f);

    [SerializeField] private TMP_FontAsset titleFont;   // Cinzel SDF
    [SerializeField] private TMP_FontAsset bodyFont;    // CormorantGaramond SDF

    private RectTransform layout;
    private RectTransform listRoot;
    private RectTransform detailRoot;
    private TextMeshProUGUI countText, footerText;
    private readonly List<Image> rowBacks = new List<Image>();
    private int selected;
    private bool built;

    private void OnEnable()
    {
        Build();
        selected = Mathf.Max(0, Chapters.VisibleCount - 1); // open on the chapter in progress
        Refresh();
        Chapters.Changed += Refresh;
    }

    private void OnDisable()
    {
        Chapters.Changed -= Refresh;
    }

    private void LateUpdate()
    {
        FitToScreen();
    }

    // keep the whole 1920x1080 journal on screen on any aspect ratio (wide game views cut the top off)
    private void FitToScreen()
    {
        if (layout == null) return;
        RectTransform parent = layout.parent as RectTransform;
        if (parent == null) return;
        Vector2 size = parent.rect.size;
        if (size.x <= 0f || size.y <= 0f) return;
        float k = Mathf.Min(1f, Mathf.Min(size.x / 1920f, size.y / 1080f));
        layout.localScale = new Vector3(k, k, 1f);
    }

    private void Update()
    {
        int n = Chapters.VisibleCount;
        if (n <= 1) return;
        if (Input.GetKeyDown(KeyCode.W) || (Input.GetKeyDown(KeyCode.UpArrow) || GameInput.PadDown(Act.Up))) Select(selected - 1);
        if (Input.GetKeyDown(KeyCode.S) || (Input.GetKeyDown(KeyCode.DownArrow) || GameInput.PadDown(Act.Down))) Select(selected + 1);
    }

    private void Select(int index)
    {
        int n = Chapters.VisibleCount;
        if (n == 0) return;
        selected = (index % n + n) % n;
        Refresh();
    }

    // =================================================================
    // BUILD (once): frame, header, panels, hints
    // =================================================================

    private void Build()
    {
        if (built) return;
        built = true;

        // old placeholder content of the page goes away
        foreach (Transform child in transform)
            child.gameObject.SetActive(false);

        if (titleFont == null || bodyFont == null)
        {
            foreach (TMP_Text t in GetComponentsInChildren<TMP_Text>(true))
            {
                if (titleFont == null && t.font != null && t.font.name.Contains("Cinzel")) titleFont = t.font;
                if (bodyFont == null && t.font != null && t.font.name.Contains("Cormorant")) bodyFont = t.font;
            }
        }

        GameObject lgo = new GameObject("Journal (1920x1080)", typeof(RectTransform));
        lgo.transform.SetParent(transform, false);
        layout = (RectTransform)lgo.transform;
        layout.anchorMin = layout.anchorMax = layout.pivot = new Vector2(0.5f, 0.5f);
        layout.sizeDelta = new Vector2(1920f, 1080f);

        // background covering the whole screen (any aspect ratio)
        Image bg = NewImage("Background", layout, new Color(0.07f, 0.062f, 0.052f, 0.985f));
        bg.rectTransform.anchorMin = bg.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        bg.rectTransform.sizeDelta = new Vector2(6000f, 6000f);
        bg.raycastTarget = true;

        // header
        Diamond(layout, 72f, 112f, 22f, Gold, false);
        TextMeshProUGUI title = NewText("Title", layout, titleFont, 66f, Gold, TextAlignmentOptions.Left);
        title.text = "Quest Journal";
        title.fontStyle = FontStyles.SmallCaps;
        Place(title.rectTransform, 105f, 70f, 900f, 84f);

        TextMeshProUGUI sub = NewText("Subtitle", layout, bodyFont, 28f, Dim, TextAlignmentOptions.Right);
        sub.text = "The chronicles of a broken realm";
        Place(sub.rectTransform, 1060f, 90f, 800f, 50f);

        HLine(layout, 60f, 158f, 1800f, Line);

        // left: chapters
        FramePanel(layout, 60f, 185f, 510f, 758f);
        TextMeshProUGUI head = NewText("Main Quests", layout, titleFont, 30f, Gold, TextAlignmentOptions.Left);
        head.text = "Main Quests";
        head.fontStyle = FontStyles.SmallCaps;
        Place(head.rectTransform, 88f, 202f, 380f, 50f);
        countText = NewText("Count", layout, bodyFont, 24f, Dim, TextAlignmentOptions.Right);
        Place(countText.rectTransform, 400f, 204f, 142f, 50f);
        HLine(layout, 88f, 262f, 454f, Line);

        GameObject list = new GameObject("Chapter List", typeof(RectTransform));
        list.transform.SetParent(layout, false);
        listRoot = (RectTransform)list.transform;
        Place(listRoot, 88f, 282f, 454f, 560f);

        footerText = NewText("Footer", layout, bodyFont, 24f, Dim, TextAlignmentOptions.Left);
        Place(footerText.rectTransform, 88f, 860f, 454f, 40f);

        // right: details
        FramePanel(layout, 595f, 185f, 1265f, 758f);
        GameObject detail = new GameObject("Chapter Detail", typeof(RectTransform));
        detail.transform.SetParent(layout, false);
        detailRoot = (RectTransform)detail.transform;
        Place(detailRoot, 0f, 0f, 1920f, 1080f);

        // hints
        TextMeshProUGUI hintL = NewText("Hints Left", layout, bodyFont, 26f, Dim, TextAlignmentOptions.Left);
        InputHintText.On(hintL, "{W / S}  Browse chapters");
        Place(hintL.rectTransform, 60f, 975f, 900f, 40f);
        TextMeshProUGUI hintR = NewText("Hints Right", layout, bodyFont, 26f, Dim, TextAlignmentOptions.Right);
        InputHintText.On(hintR, "{Esc}  Back");
        Place(hintR.rectTransform, 960f, 975f, 900f, 40f);
    }

    private static string Key(string k)
    {
        return "<color=#8A8174>[ " + k + " ]</color>";
    }

    // =================================================================
    // REFRESH: list + details for the selected chapter
    // =================================================================

    private void Refresh()
    {
        if (!built) return;

        Clear(listRoot);
        Clear(detailRoot);
        rowBacks.Clear();

        int visible = Chapters.VisibleCount;
        int current = Chapters.CurrentIndex;
        selected = Mathf.Clamp(selected, 0, Mathf.Max(0, visible - 1));

        countText.text = visible.ToString("00");

        if (visible == 0)
        {
            footerText.text = "No chapters yet";
            return;
        }

        // ---- chapter rows (oldest at the top)
        for (int i = 0; i < visible; i++)
        {
            ChapterInfo c = Chapters.Get(i);
            bool done = Chapters.IsChapterComplete(i);
            bool sel = i == selected;
            float y = i * 92f;

            Image back = NewImage("Row " + c.number, listRoot, sel ? RowSel : new Color(0, 0, 0, 0));
            Place(back.rectTransform, 0f, y, 454f, 92f);
            back.raycastTarget = true;
            int index = i;
            Button b = back.gameObject.AddComponent<Button>();
            b.transition = Selectable.Transition.None;
            b.onClick.AddListener(() => Select(index));
            rowBacks.Add(back);

            if (sel)
            {
                Image bar = NewImage("Selected Bar", back.rectTransform, Gold);
                Place(bar.rectTransform, 0f, 0f, 2f, 92f);
            }

            if (done) Check(back.rectTransform, 30f, 46f, GoldDim);
            else Diamond(back.rectTransform, 30f, 46f, 15f, sel ? Gold : GoldDim, sel);

            TextMeshProUGUI t = NewText("Name", back.rectTransform, titleFont, 25f, sel ? Gold : Cream, TextAlignmentOptions.Left);
            t.text = "Chapter " + c.number + "  ·  " + c.title;
            t.fontStyle = FontStyles.SmallCaps;
            t.enableAutoSizing = true;
            t.fontSizeMin = 17f;
            t.fontSizeMax = 25f;
            Place(t.rectTransform, 58f, 12f, 380f, 38f);

            TextMeshProUGUI s = NewText("Status", back.rectTransform, bodyFont, 22f, Dim, TextAlignmentOptions.Left);
            string region = string.IsNullOrEmpty(c.region) ? "" : c.region + "  ·  ";
            s.text = region + (done ? "Complete" : "In progress");
            Place(s.rectTransform, 58f, 50f, 390f, 32f);

            HLine(listRoot, 0f, y + 92f, 454f, Line);
        }

        footerText.text = current < Chapters.Count
            ? "Chapter " + Chapters.Get(current).number + " in progress"
            : "The story so far is complete";

        // ---- details
        ChapterInfo ch = Chapters.Get(selected);
        bool chapterDone = Chapters.IsChapterComplete(selected);
        float x = 634f, w = 1186f;

        TextMeshProUGUI crumb = NewText("Breadcrumb", detailRoot, titleFont, 20f, GoldDim, TextAlignmentOptions.Left);
        crumb.text = "MAIN QUEST     /     CHAPTER " + ch.number;
        crumb.characterSpacing = 4f;
        Place(crumb.rectTransform, x, 220f, 900f, 32f);

        TextMeshProUGUI title = NewText("Chapter Title", detailRoot, titleFont, 58f, Gold, TextAlignmentOptions.Left);
        title.text = ch.title;
        title.fontStyle = FontStyles.SmallCaps;
        Place(title.rectTransform, x, 250f, 1050f, 76f);

        TextMeshProUGUI region2 = NewText("Region", detailRoot, bodyFont, 27f, Dim, TextAlignmentOptions.Left);
        region2.text = ch.region;
        Place(region2.rectTransform, x, 322f, 1050f, 40f);

        // chapter number badge (top right)
        Image badge = NewImage("Badge", detailRoot, Frame);
        Place(badge.rectTransform, 1720f, 237f, 100f, 100f);
        Image badgeIn = NewImage("Inner", badge.rectTransform, Dark);
        badgeIn.rectTransform.anchorMin = Vector2.zero; badgeIn.rectTransform.anchorMax = Vector2.one;
        badgeIn.rectTransform.offsetMin = new Vector2(1, 1); badgeIn.rectTransform.offsetMax = new Vector2(-1, -1);
        TextMeshProUGUI num = NewText("Number", badge.rectTransform, titleFont, 46f, Gold, TextAlignmentOptions.Center);
        num.text = ch.number;
        num.rectTransform.anchorMin = Vector2.zero; num.rectTransform.anchorMax = Vector2.one;
        num.rectTransform.offsetMin = num.rectTransform.offsetMax = Vector2.zero;

        HLine(detailRoot, x, 374f, w, Line);

        float y2 = 398f;
        if (!string.IsNullOrEmpty(ch.story))
        {
            TextMeshProUGUI story = Para("Story", ch.story, 31f, Cream, x, y2, w);
            y2 += story.rectTransform.sizeDelta.y + 14f;
        }
        if (!string.IsNullOrEmpty(ch.description))
        {
            TextMeshProUGUI desc = Para("Description", ch.description, 26f, Dim, x, y2, w);
            y2 += desc.rectTransform.sizeDelta.y + 12f;
        }

        // standing orders (e.g. "Kill anyone who comes in your way") under the description
        foreach (ChapterObjective o in ch.objectives)
        {
            if (!o.isOrder) continue;
            TextMeshProUGUI dash = NewText("Order Dash", detailRoot, bodyFont, 28f, GoldDim, TextAlignmentOptions.Left);
            dash.text = "—";
            Place(dash.rectTransform, x, y2, 30f, 40f);
            TextMeshProUGUI order = NewText("Order", detailRoot, bodyFont, 28f, Gold, TextAlignmentOptions.Left);
            order.text = "<i>" + o.text + "</i>";
            Place(order.rectTransform, x + 42f, y2, 1100f, 40f);
            y2 += 44f;
        }
        y2 += 14f;

        TextMeshProUGUI objHead = NewText("Objectives", detailRoot, titleFont, 26f, Gold, TextAlignmentOptions.Left);
        objHead.text = "Objectives";
        objHead.fontStyle = FontStyles.SmallCaps;
        Place(objHead.rectTransform, x, y2, 600f, 40f);
        y2 += 52f;

        ChapterObjective next = chapterDone ? null : Chapters.NextObjective(selected);
        foreach (ChapterObjective o in ch.objectives)
        {
            bool isDone = Chapters.IsDone(selected, o);
            bool isCurrent = o == next;

            if (o.isOrder) continue; // shown above

            {
                Image box = NewImage("Checkbox", detailRoot, isCurrent ? Gold : GoldDim);
                Place(box.rectTransform, x, y2 + 9f, 24f, 24f);
                Image boxIn = NewImage("Inner", box.rectTransform, Dark);
                boxIn.rectTransform.anchorMin = Vector2.zero; boxIn.rectTransform.anchorMax = Vector2.one;
                boxIn.rectTransform.offsetMin = new Vector2(1.5f, 1.5f); boxIn.rectTransform.offsetMax = new Vector2(-1.5f, -1.5f);
                if (isDone) Check(box.rectTransform, 12f, 12f, Gold);
            }

            Color col = o.isOrder ? Cream : isDone ? Dim : isCurrent ? Gold : Cream;
            TextMeshProUGUI ot = NewText("Objective", detailRoot, bodyFont, 30f, col, TextAlignmentOptions.Left);
            ot.text = o.isOrder ? "<i>" + o.text + "</i>" : o.text;
            ot.enableWordWrapping = true;
            Place(ot.rectTransform, x + 42f, y2, 900f, 44f);
            float h = Mathf.Max(44f, ot.GetPreferredValues(o.text, 900f, 0f).y);
            ot.rectTransform.sizeDelta = new Vector2(900f, h);

            if (isCurrent)
            {
                float tw = Mathf.Min(ot.GetPreferredValues(o.text).x, 900f);
                TextMeshProUGUI tag = NewText("Current Tag", detailRoot, titleFont, 15f, GoldDim, TextAlignmentOptions.Left);
                tag.text = "CURRENT";
                tag.characterSpacing = 4f;
                Place(tag.rectTransform, x + 42f + tw + 18f, y2 + 10f, 160f, 26f);
            }

            y2 += h + 4f;
        }

        // rewards + status at the bottom of the panel
        HLine(detailRoot, x, 802f, w, Line);
        TextMeshProUGUI rh = NewText("Rewards Label", detailRoot, titleFont, 18f, GoldDim, TextAlignmentOptions.Left);
        rh.text = "REWARDS";
        rh.characterSpacing = 4f;
        Place(rh.rectTransform, x, 826f, 400f, 30f);
        TextMeshProUGUI rt = NewText("Rewards", detailRoot, bodyFont, 28f, Cream, TextAlignmentOptions.Left);
        rt.text = string.IsNullOrEmpty(ch.rewards) ? "—" : ch.rewards;
        Place(rt.rectTransform, x, 856f, 850f, 44f);

        Image st = NewImage("Status", detailRoot, chapterDone ? GoldDim : Frame);
        Place(st.rectTransform, 1520f, 828f, 300f, 62f);
        Image stIn = NewImage("Inner", st.rectTransform, Dark);
        stIn.rectTransform.anchorMin = Vector2.zero; stIn.rectTransform.anchorMax = Vector2.one;
        stIn.rectTransform.offsetMin = new Vector2(1, 1); stIn.rectTransform.offsetMax = new Vector2(-1, -1);
        TextMeshProUGUI stt = NewText("Label", st.rectTransform, titleFont, 24f, chapterDone ? Gold : Cream, TextAlignmentOptions.Center);
        stt.text = chapterDone ? "Completed" : "In Progress";
        stt.fontStyle = FontStyles.SmallCaps;
        stt.rectTransform.anchorMin = Vector2.zero; stt.rectTransform.anchorMax = Vector2.one;
        stt.rectTransform.offsetMin = stt.rectTransform.offsetMax = Vector2.zero;
    }

    private TextMeshProUGUI Para(string name, string text, float size, Color color, float x, float y, float w)
    {
        TextMeshProUGUI t = NewText(name, detailRoot, bodyFont, size, color, TextAlignmentOptions.TopLeft);
        t.enableWordWrapping = true;
        t.lineSpacing = -6f;
        t.text = text;
        float h = t.GetPreferredValues(text, w, 0f).y;
        Place(t.rectTransform, x, y, w, h);
        return t;
    }

    // =================================================================
    // small UI helpers
    // =================================================================

    private static void Clear(RectTransform root)
    {
        for (int i = root.childCount - 1; i >= 0; i--)
            Destroy(root.GetChild(i).gameObject);
    }

    // top-left based placement inside a 1920x1080 (or any) parent
    private static void Place(RectTransform rt, float x, float y, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x, -y);
        rt.sizeDelta = new Vector2(w, h);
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

    private static TextMeshProUGUI NewText(string name, Transform parent, TMP_FontAsset font, float size, Color color, TextAlignmentOptions align)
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

    private static void HLine(Transform parent, float x, float y, float w, Color c)
    {
        Image l = NewImage("Line", parent, c);
        Place(l.rectTransform, x, y, w, 1f);
    }

    // outlined panel with brighter corner brackets
    private static void FramePanel(Transform parent, float x, float y, float w, float h)
    {
        Image bg = NewImage("Panel", parent, PanelBg);
        Place(bg.rectTransform, x, y, w, h);

        Image t = NewImage("Edge", parent, Frame); Place(t.rectTransform, x, y, w, 1f);
        Image b = NewImage("Edge", parent, Frame); Place(b.rectTransform, x, y + h - 1f, w, 1f);
        Image l = NewImage("Edge", parent, Frame); Place(l.rectTransform, x, y, 1f, h);
        Image r = NewImage("Edge", parent, Frame); Place(r.rectTransform, x + w - 1f, y, 1f, h);

        const float L = 12f, T = 2f;
        float[,] corners = { { x - 1f, y - 1f, 1f, 1f }, { x + w + 1f, y - 1f, -1f, 1f }, { x - 1f, y + h + 1f, 1f, -1f }, { x + w + 1f, y + h + 1f, -1f, -1f } };
        for (int i = 0; i < 4; i++)
        {
            float cx = corners[i, 0], cy = corners[i, 1], sx = corners[i, 2], sy = corners[i, 3];
            Image hz = NewImage("Corner", parent, Gold);
            Place(hz.rectTransform, sx > 0 ? cx : cx - L, sy > 0 ? cy : cy - T, L, T);
            Image vt = NewImage("Corner", parent, Gold);
            Place(vt.rectTransform, sx > 0 ? cx : cx - T, sy > 0 ? cy : cy - L, T, L);
        }
    }

    // rotated square outline (filled = solid)
    private static void Diamond(Transform parent, float cx, float cy, float size, Color color, bool filled)
    {
        Image outer = NewImage("Diamond", parent, color);
        RectTransform rt = outer.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(cx, -cy);
        rt.sizeDelta = new Vector2(size, size);
        rt.localRotation = Quaternion.Euler(0f, 0f, 45f);

        Image inner = NewImage("Inner", rt, filled ? color : Dark);
        inner.rectTransform.anchorMin = Vector2.zero; inner.rectTransform.anchorMax = Vector2.one;
        float pad = filled ? size * 0.28f : 1.6f;
        inner.rectTransform.offsetMin = new Vector2(pad, pad);
        inner.rectTransform.offsetMax = new Vector2(-pad, -pad);
        if (filled)
        {
            // outline + gap + solid centre
            inner.color = Dark;
            inner.rectTransform.offsetMin = new Vector2(1.6f, 1.6f);
            inner.rectTransform.offsetMax = new Vector2(-1.6f, -1.6f);
            Image core = NewImage("Core", inner.rectTransform, color);
            core.rectTransform.anchorMin = Vector2.zero; core.rectTransform.anchorMax = Vector2.one;
            float p = size * 0.22f;
            core.rectTransform.offsetMin = new Vector2(p, p);
            core.rectTransform.offsetMax = new Vector2(-p, -p);
        }
    }

    // a small tick made of two bars, centred at (cx, cy) from the parent's top-left
    private static void Check(Transform parent, float cx, float cy, Color color)
    {
        GameObject g = new GameObject("Check", typeof(RectTransform));
        g.transform.SetParent(parent, false);
        RectTransform root = (RectTransform)g.transform;
        root.anchorMin = root.anchorMax = new Vector2(0f, 1f);
        root.pivot = new Vector2(0.5f, 0.5f);
        root.anchoredPosition = new Vector2(cx, -cy);
        root.sizeDelta = new Vector2(16f, 16f);

        Image a = NewImage("Short", root, color);
        a.rectTransform.anchorMin = a.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        a.rectTransform.pivot = new Vector2(1f, 0.5f);
        a.rectTransform.sizeDelta = new Vector2(7f, 2.2f);
        a.rectTransform.anchoredPosition = new Vector2(-1.5f, -2.5f);
        a.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -45f);

        Image b = NewImage("Long", root, color);
        b.rectTransform.anchorMin = b.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        b.rectTransform.pivot = new Vector2(0f, 0.5f);
        b.rectTransform.sizeDelta = new Vector2(13f, 2.2f);
        b.rectTransform.anchoredPosition = new Vector2(-2.5f, -3.2f);
        b.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 50f);
    }
}
