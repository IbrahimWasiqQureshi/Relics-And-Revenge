using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// =====================================================================
// ShopUI  =  the merchant's trade window (built in code, game style)
//
//   W/S or arrows   choose            E / Enter / click   buy
//   Esc / Tab       leave
//
// While open the game is paused (time stops, the player can't move or
// attack) and the mouse is free. The merchant keeps talking.
// =====================================================================

public class ShopUI : MonoBehaviour
{
    private class Row
    {
        public RectTransform rect;
        public Image border, fill, icon, coin;
        public TextMeshProUGUI name, blurb, price, owned;
    }

    private static ShopUI instance;
    public static bool IsOpen { get { return instance != null && instance.open; } }
    /// True while open, and in the frame it was closed (so the same Esc doesn't also open the pause menu).
    public static bool BlocksInput { get { return instance != null && (instance.open || instance.closedFrame >= Time.frameCount - 1); } }
    private int closedFrame = -10;
    public static bool IsOpenFor(MerchantShop m) { return IsOpen && instance.merchant == m; }

    private static readonly Color Gold = new Color32(0xDB, 0xBD, 0x85, 0xFF);
    private static readonly Color Cream = new Color32(0xD1, 0xC7, 0xB5, 0xFF);
    private static readonly Color Dim = new Color32(0xA3, 0x99, 0x8A, 0xFF);
    private static readonly Color KeyCol = new Color32(0x8A, 0x81, 0x74, 0xFF);
    private static readonly Color Bad = new Color32(0xC0, 0x5A, 0x4A, 0xFF);
    private static readonly Color PanelCol = new Color(0.075f, 0.068f, 0.058f, 0.96f);
    private static readonly Color Line = new Color(0.76f, 0.60f, 0.34f, 0.55f);

    private MerchantShop merchant;
    private bool open;
    private int selected;
    private int openedFrame;
    private float savedTimeScale = 1f;
    private CursorLockMode savedLock;
    private bool savedCursor;
    private readonly List<Behaviour> switchedOff = new List<Behaviour>();

    private Canvas canvas;
    private RectTransform panel, rowsRoot;
    private TextMeshProUGUI title, chronisText, lineText, messageText, hints;
    private Image headerCoin;
    private TextMeshProUGUI haveLabel;
    private readonly List<Row> rows = new List<Row>();
    private float messageTime = -10f;

    private static readonly string[] GameplayTypes = { "PlayerController", "ThirdPersonController", "PlayerInput", "HealingFlaskSystem", "LockOnManager" };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatic() { instance = null; }

    // =================================================================

    public static void Open(MerchantShop merchant, string line)
    {
        if (instance == null)
        {
            var go = new GameObject("Shop UI");
            instance = go.AddComponent<ShopUI>();
        }
        instance.Show(merchant, line);
    }

    public static void Close()
    {
        if (instance != null) instance.Hide();
    }

    private void Show(MerchantShop m, string line)
    {
        if (open) return;
        merchant = m;
        open = true;
        openedFrame = Time.frameCount;
        selected = 0;

        Build();
        title.text = m.MerchantName.ToUpper();
        lineText.text = string.IsNullOrEmpty(line) ? "" : "“" + line + "”";
        messageText.text = "";
        canvas.gameObject.SetActive(true);
        Refresh();

        // pause the game, free the mouse
        savedTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
        Time.timeScale = 0f;
        savedLock = Cursor.lockState;
        savedCursor = Cursor.visible;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        switchedOff.Clear();
        var names = new HashSet<string>(GameplayTypes);
        foreach (Behaviour b in FindObjectsByType<Behaviour>(FindObjectsSortMode.None))
            if (b != null && b.enabled && names.Contains(b.GetType().Name)) { b.enabled = false; switchedOff.Add(b); }
    }

    private void Hide()
    {
        if (!open) return;
        open = false;
        closedFrame = Time.frameCount;
        if (canvas != null) canvas.gameObject.SetActive(false);

        Time.timeScale = savedTimeScale;
        Cursor.lockState = savedLock;
        Cursor.visible = savedCursor;
        foreach (var b in switchedOff) if (b != null) b.enabled = true;
        switchedOff.Clear();
    }

    // =================================================================

    private void Update()
    {
        if (!open) return;
        if (merchant == null || merchant.IsDead) { Hide(); return; }

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        int count = merchant.Items.Count;
        if (count > 0)
        {
            if (Input.GetKeyDown(KeyCode.W) || (Input.GetKeyDown(KeyCode.UpArrow) || GameInput.PadDown(Act.Up))) { selected = (selected - 1 + count) % count; Refresh(); }
            if (Input.GetKeyDown(KeyCode.S) || (Input.GetKeyDown(KeyCode.DownArrow) || GameInput.PadDown(Act.Down))) { selected = (selected + 1) % count; Refresh(); }

            // mouse: hover selects, click buys
            for (int i = 0; i < rows.Count && i < count; i++)
            {
                if (!RectTransformUtility.RectangleContainsScreenPoint(rows[i].rect, Input.mousePosition, null)) continue;
                if (selected != i) { selected = i; Refresh(); }
                if (Input.GetMouseButtonDown(0)) BuySelected();
            }

            if (Time.frameCount != openedFrame && (Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.Return) || (Input.GetKeyDown(KeyCode.KeypadEnter) || GameInput.PadDown(Act.Submit))))
                BuySelected();
        }

        if (Time.frameCount != openedFrame && (Input.GetKeyDown(KeyCode.Escape) || (Input.GetKeyDown(KeyCode.Tab) || GameInput.PadDown(Act.Cancel))))
        {
            Hide();
            return;
        }

        // fade the message
        float age = Time.unscaledTime - messageTime;
        messageText.alpha = age < 2.5f ? Mathf.Clamp01((2.5f - age) * 2f) : 0f;
    }

    private void BuySelected()
    {
        if (selected < 0 || selected >= merchant.Items.Count) return;
        ShopItem entry = merchant.Items[selected];
        bool ok = merchant.CannotBuyReason(entry) == null;
        string msg = merchant.Buy(entry);
        messageText.text = msg;
        messageText.color = ok ? Gold : Bad;
        messageTime = Time.unscaledTime;
        Refresh();
    }

    private void Refresh()
    {
        chronisText.text = Chronis.Amount.ToString("N0");
        // coin icon and label sit right before the number
        float numberWidth = chronisText.GetPreferredValues(chronisText.text).x;
        headerCoin.rectTransform.anchoredPosition = new Vector2(-34f - numberWidth - 10f, -27f);
        haveLabel.rectTransform.anchoredPosition = new Vector2(-34f - numberWidth - 10f - 32f - 10f, -22f);

        IList<ShopItem> items = merchant.Items;
        while (rows.Count < items.Count) rows.Add(MakeRow(rows.Count));

        for (int i = 0; i < rows.Count; i++)
        {
            Row r = rows[i];
            bool used = i < items.Count;
            r.rect.gameObject.SetActive(used);
            if (!used) continue;

            ShopItem e = items[i];
            ItemData d = e.item;
            string reason = merchant.CannotBuyReason(e);
            bool isSel = i == selected;

            r.name.text = e.DisplayName;
            r.blurb.text = !string.IsNullOrEmpty(e.blurb) ? e.blurb : (d != null ? d.subtitle : "");
            r.price.text = e.price.ToString("N0");
            r.price.color = Chronis.CanAfford(e.price) ? Cream : Bad;
            string owned = merchant.OwnedText(e);
            r.owned.text = reason != null && reason != "Not enough Chronis" ? reason : owned;
            r.owned.color = reason != null && reason != "Not enough Chronis" ? Bad : Dim;

            r.icon.sprite = d != null ? d.icon : null;
            r.icon.enabled = r.icon.sprite != null;
            r.icon.color = d != null ? d.iconColor : Color.white;

            r.fill.color = isSel ? new Color(0.20f, 0.17f, 0.12f, 1f) : new Color(0.12f, 0.105f, 0.085f, 1f);
            r.border.color = isSel ? new Color(0.86f, 0.70f, 0.42f, 1f) : new Color(0.30f, 0.26f, 0.20f, 1f);
            r.name.color = reason == null ? Gold : new Color(Gold.r, Gold.g, Gold.b, 0.55f);
        }

        // panel height follows the number of rows
        float h = 236f + items.Count * 104f;
        panel.sizeDelta = new Vector2(panel.sizeDelta.x, h);
    }

    // =================================================================
    // building the window
    // =================================================================

    private void Build()
    {
        if (canvas != null) return;

        var cgo = new GameObject("Shop Canvas", typeof(RectTransform));
        cgo.transform.SetParent(transform, false);
        canvas = cgo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 90;
        var scaler = cgo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        // dim the game behind
        var dim = NewImage("Dim", cgo.transform, new Color(0f, 0f, 0f, 0.45f));
        Stretch(dim.rectTransform);

        // the panel
        var p = NewImage("Panel", cgo.transform, Line);
        panel = p.rectTransform;
        panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.5f);
        panel.pivot = new Vector2(0.5f, 0.5f);
        panel.sizeDelta = new Vector2(860f, 340f);
        var inner = NewImage("Fill", panel, PanelCol);
        Stretch(inner.rectTransform, 1f);

        TMP_FontAsset titleFont = merchant.TitleFont, bodyFont = merchant.BodyFont;

        // header: diamond + name ............ coin + amount
        var diamond = NewImage("Diamond", panel, Gold);
        Place(diamond.rectTransform, 36f, -42f, 14f, 14f);
        diamond.rectTransform.localRotation = Quaternion.Euler(0, 0, 45);
        title = NewText("Title", panel, titleFont, 42f, Gold, TextAlignmentOptions.MidlineLeft);
        Place(title.rectTransform, 68f, -16f, 500f, 54f);

        chronisText = NewText("Chronis", panel, bodyFont, 32f, Cream, TextAlignmentOptions.MidlineRight);
        chronisText.rectTransform.anchorMin = chronisText.rectTransform.anchorMax = new Vector2(1f, 1f);
        chronisText.rectTransform.pivot = new Vector2(1f, 1f);
        chronisText.rectTransform.anchoredPosition = new Vector2(-34f, -18f);
        chronisText.rectTransform.sizeDelta = new Vector2(200f, 50f);
        headerCoin = NewImage("Coin", panel, new Color32(0xF2, 0xC8, 0x5A, 0xFF));
        headerCoin.sprite = merchant.ChronisIcon;
        headerCoin.preserveAspect = true;
        headerCoin.rectTransform.anchorMin = headerCoin.rectTransform.anchorMax = new Vector2(1f, 1f);
        headerCoin.rectTransform.pivot = new Vector2(1f, 1f);
        headerCoin.rectTransform.anchoredPosition = new Vector2(-240f, -27f);
        headerCoin.rectTransform.sizeDelta = new Vector2(32f, 32f);
        var have = NewText("Have", panel, bodyFont, 24f, Dim, TextAlignmentOptions.MidlineRight);
        haveLabel = have;
        have.text = "Your Chronis";
        have.rectTransform.anchorMin = have.rectTransform.anchorMax = new Vector2(1f, 1f);
        have.rectTransform.pivot = new Vector2(1f, 1f);
        have.rectTransform.anchoredPosition = new Vector2(-282f, -22f);
        have.rectTransform.sizeDelta = new Vector2(200f, 40f);

        // merchant's line
        lineText = NewText("Line", panel, bodyFont, 27f, Dim, TextAlignmentOptions.TopLeft);
        lineText.fontStyle = FontStyles.Italic;
        lineText.enableWordWrapping = true;
        TopStretch(lineText.rectTransform, 36f, -78f, 44f);

        var div = NewImage("Divider", panel, Line);
        TopStretch(div.rectTransform, 34f, -128f, 1f);

        // rows
        var rr = new GameObject("Rows", typeof(RectTransform));
        rowsRoot = (RectTransform)rr.transform;
        rowsRoot.SetParent(panel, false);
        TopStretch(rowsRoot, 34f, -144f, 10f);

        // footer
        messageText = NewText("Message", panel, bodyFont, 27f, Gold, TextAlignmentOptions.MidlineLeft);
        BottomStretch(messageText.rectTransform, 36f, 58f, 34f);
        var div2 = NewImage("Divider", panel, Line);
        BottomStretch(div2.rectTransform, 34f, 52f, 1f);
        hints = NewText("Hints", panel, bodyFont, 25f, Dim, TextAlignmentOptions.MidlineLeft);
        string k = "#" + ColorUtility.ToHtmlStringRGB(KeyCol);
        InputHintText.On(hints, "{W / S}  Choose        {Enter}  Buy        {Esc}  Leave");
        BottomStretch(hints.rectTransform, 36f, 10f, 40f);
    }

    private Row MakeRow(int index)
    {
        TMP_FontAsset bodyFont = merchant.BodyFont;
        var r = new Row();

        var b = NewImage("Row " + index, rowsRoot, Color.white);
        r.border = b;
        r.rect = b.rectTransform;
        TopStretch(r.rect, 0f, -index * 104f, 94f);
        r.fill = NewImage("Fill", r.rect, Color.white);
        Stretch(r.fill.rectTransform, 1f);

        var box = NewImage("Icon Box", r.rect, new Color(0.075f, 0.07f, 0.062f, 1f));
        box.rectTransform.anchorMin = box.rectTransform.anchorMax = new Vector2(0f, 0.5f);
        box.rectTransform.pivot = new Vector2(0f, 0.5f);
        box.rectTransform.anchoredPosition = new Vector2(16f, 0f);
        box.rectTransform.sizeDelta = new Vector2(68f, 68f);
        r.icon = NewImage("Icon", box.rectTransform, Color.white);
        r.icon.preserveAspect = true;
        r.icon.rectTransform.anchorMin = r.icon.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        r.icon.rectTransform.sizeDelta = new Vector2(44f, 44f);

        r.name = NewText("Name", r.rect, bodyFont, 34f, Gold, TextAlignmentOptions.BottomLeft);
        Band(r.name.rectTransform, 104f, 0.5f, 1f, -6f, 260f);
        r.blurb = NewText("Blurb", r.rect, bodyFont, 24f, Dim, TextAlignmentOptions.TopLeft);
        Band(r.blurb.rectTransform, 104f, 0f, 0.5f, 6f, 260f);

        r.price = NewText("Price", r.rect, bodyFont, 34f, Cream, TextAlignmentOptions.BottomRight);
        RightBand(r.price.rectTransform, 0.5f, 1f, -6f, 64f, 170f);
        r.coin = NewImage("Coin", r.rect, new Color32(0xF2, 0xC8, 0x5A, 0xFF));
        r.coin.sprite = merchant.ChronisIcon;
        r.coin.preserveAspect = true;
        r.coin.rectTransform.anchorMin = r.coin.rectTransform.anchorMax = new Vector2(1f, 0.5f);
        r.coin.rectTransform.pivot = new Vector2(1f, 0f);
        r.coin.rectTransform.anchoredPosition = new Vector2(-24f, 10f);
        r.coin.rectTransform.sizeDelta = new Vector2(28f, 28f);
        r.owned = NewText("Owned", r.rect, bodyFont, 23f, Dim, TextAlignmentOptions.TopRight);
        RightBand(r.owned.rectTransform, 0f, 0.5f, 6f, 24f, 260f);
        return r;
    }

    // ---------------- small layout helpers ----------------

    private static Image NewImage(string name, Transform parent, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    private static TextMeshProUGUI NewText(string name, Transform parent, TMP_FontAsset font, float size, Color color, TextAlignmentOptions align)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var t = go.AddComponent<TextMeshProUGUI>();
        if (font != null) t.font = font;
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.enableWordWrapping = false;
        t.raycastTarget = false;
        t.richText = true;
        return t;
    }

    private static void Stretch(RectTransform rt, float inset = 0f)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = new Vector2(inset, inset); rt.offsetMax = new Vector2(-inset, -inset);
    }

    private static void Place(RectTransform rt, float x, float y, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x, y);
        rt.sizeDelta = new Vector2(w, h);
    }

    /// full width minus side margins, fixed height, from the top
    private static void TopStretch(RectTransform rt, float side, float y, float h)
    {
        rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = new Vector2(1f, 1f); rt.pivot = new Vector2(0.5f, 1f);
        rt.offsetMin = new Vector2(side, y - h); rt.offsetMax = new Vector2(-side, y);
    }

    private static void BottomStretch(RectTransform rt, float side, float y, float h)
    {
        rt.anchorMin = new Vector2(0f, 0f); rt.anchorMax = new Vector2(1f, 0f); rt.pivot = new Vector2(0.5f, 0f);
        rt.offsetMin = new Vector2(side, y); rt.offsetMax = new Vector2(-side, y + h);
    }

    /// a horizontal band inside a row (between yMin..yMax of the row height)
    private static void Band(RectTransform rt, float left, float yMin, float yMax, float yOffset, float right)
    {
        rt.anchorMin = new Vector2(0f, yMin); rt.anchorMax = new Vector2(1f, yMax); rt.pivot = new Vector2(0f, 0.5f);
        rt.offsetMin = new Vector2(left, yOffset > 0 ? yOffset : 0f); rt.offsetMax = new Vector2(-right, yOffset < 0 ? yOffset : 0f);
    }

    private static void RightBand(RectTransform rt, float yMin, float yMax, float yOffset, float right, float width)
    {
        rt.anchorMin = new Vector2(1f, yMin); rt.anchorMax = new Vector2(1f, yMax); rt.pivot = new Vector2(1f, 0.5f);
        rt.offsetMin = new Vector2(-right - width, yOffset > 0 ? yOffset : 0f); rt.offsetMax = new Vector2(-right, yOffset < 0 ? yOffset : 0f);
    }
}
