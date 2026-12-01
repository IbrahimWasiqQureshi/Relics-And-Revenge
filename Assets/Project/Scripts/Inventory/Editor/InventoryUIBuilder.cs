using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// =====================================================================
// InventoryUIBuilder  =  builds the full-screen "Page - Inventory" inside
// the Pause Menu prefab, laid out like the design (1920 x 1080).
// Tools > Relics > Build Inventory Screen.
//
// NOTE: running it again REBUILDS the page (hand edits on it are lost).
// After the first build, edit the prefab directly instead.
// =====================================================================

public static class InventoryUIBuilder
{
    private const string FontDir = "Assets/Project/UI/Fonts/";
    private const string IconDir = "Assets/Project/UI/Inventory/Icons/";

    private static readonly Color Bg = new Color(0.082f, 0.075f, 0.066f, 0.985f);
    private static readonly Color PanelFill = new Color(0.098f, 0.088f, 0.076f, 1f);
    private static readonly Color PanelBorder = new Color(0.34f, 0.28f, 0.20f, 0.85f);
    private static readonly Color Corner = new Color(0.74f, 0.59f, 0.35f, 1f);
    private static readonly Color Gold = new Color(0.88f, 0.75f, 0.52f, 1f);
    private static readonly Color GoldDim = new Color(0.80f, 0.64f, 0.37f, 1f);
    private static readonly Color Parchment = new Color(0.82f, 0.78f, 0.71f, 1f);
    private static readonly Color Muted = new Color(0.64f, 0.60f, 0.54f, 1f);
    private static readonly Color Line = new Color(0.36f, 0.30f, 0.21f, 0.9f);

    private static TMP_FontAsset cinzel, cormorant;

    [MenuItem("Tools/Relics/Build Inventory Screen")]
    public static void Build()
    {
        cinzel = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontDir + "Cinzel SDF.asset");
        cormorant = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontDir + "CormorantGaramond SDF.asset");
        EnsureArrowGlyphs();

        GameObject root = PrefabUtility.LoadPrefabContents(PauseMenuBuilder.PrefabPath);

        try
        {
            Transform menu = root.transform.Find("Canvas/Menu");
            Transform panel = menu.Find("Panel");
            Transform title = menu.Find("Game Title");

            // remove old inventory pages
            Transform old = panel.Find("Page - Inventory");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            old = menu.Find("Page - Inventory");
            if (old != null) Object.DestroyImmediate(old.gameObject);

            PauseMenuPage page = BuildPage(menu);

            // ---- wire into the pause menu
            PauseMenu pm = root.GetComponent<PauseMenu>();
            SerializedObject so = new SerializedObject(pm);

            SerializedProperty pages = so.FindProperty("pages");
            bool placed = false;
            for (int i = 0; i < pages.arraySize; i++)
            {
                if (pages.GetArrayElementAtIndex(i).objectReferenceValue == null)
                {
                    pages.GetArrayElementAtIndex(i).objectReferenceValue = page;
                    placed = true;
                    break;
                }
            }
            if (!placed)
            {
                pages.arraySize++;
                pages.GetArrayElementAtIndex(pages.arraySize - 1).objectReferenceValue = page;
            }

            SerializedProperty hide = so.FindProperty("hideOnFullScreenPage");
            hide.arraySize = 2;
            hide.GetArrayElementAtIndex(0).objectReferenceValue = panel.gameObject;
            hide.GetArrayElementAtIndex(1).objectReferenceValue = title.gameObject;

            SerializedProperty hotkeys = so.FindProperty("pageHotkeys");
            hotkeys.arraySize = 1;
            SerializedProperty hk = hotkeys.GetArrayElementAtIndex(0);
            hk.FindPropertyRelative("key").intValue = (int)KeyCode.I;
            hk.FindPropertyRelative("page").objectReferenceValue = page;
            so.ApplyModifiedPropertiesWithoutUndo();

            // the pause list's Inventory button opens it
            Transform invButton = panel.Find("Page - Main/Buttons/Button - Inventory");
            if (invButton != null)
            {
                SerializedObject b = new SerializedObject(invButton.GetComponent<PauseMenuButton>());
                b.FindProperty("page").objectReferenceValue = page;
                b.ApplyModifiedPropertiesWithoutUndo();
            }

            page.gameObject.SetActive(false);
            PrefabUtility.SaveAsPrefabAsset(root, PauseMenuBuilder.PrefabPath);
            Debug.Log("Inventory screen built into " + PauseMenuBuilder.PrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    // =================================================================

    private static PauseMenuPage BuildPage(Transform menu)
    {
        GameObject pageGO = New("Page - Inventory", menu);
        Stretch(pageGO);

        Image bg = pageGO.AddComponent<Image>();
        bg.color = Bg;

        PauseMenuPage page = pageGO.AddComponent<PauseMenuPage>();
        Set(page, "fullScreen", true);

        InventoryScreen screen = pageGO.AddComponent<InventoryScreen>();
        SerializedObject s = new SerializedObject(screen);

        // all coordinates below are pixels of the 1920 x 1080 design
        GameObject layout = New("Layout (1920x1080)", pageGO.transform);
        RectTransform lr = (RectTransform)layout.transform;
        lr.anchorMin = lr.anchorMax = lr.pivot = new Vector2(0.5f, 0.5f);
        lr.sizeDelta = new Vector2(1920, 1080);
        Transform L = layout.transform;

        // ---- header
        DiamondOutline(L, 72, 86, 15f);
        TMP_Text header = Text("Title", L, "Inventory", cinzel, 50, Gold, 104, 56, 700, 62, TextAlignmentOptions.MidlineLeft);
        header.characterSpacing = 3f;
        TMP_Text stats = Text("Level and Echoes", L, "Level 1      /      0 echoes", cormorant, 26, Muted, 1160, 68, 700, 40, TextAlignmentOptions.MidlineRight);
        Rule(L, 60, 128, 1800);
        s.FindProperty("headerStatsText").objectReferenceValue = stats;

        // ---- tabs
        string[] tabNames = { "Weapons", "Armor", "Items", "Relics" };
        ItemCategory[] cats = { ItemCategory.Weapon, ItemCategory.Armor, ItemCategory.Item, ItemCategory.Relic };
        GameObject tabsGO = New("Tabs", L);
        Stretch(tabsGO);
        SerializedProperty tabs = s.FindProperty("tabs");
        tabs.arraySize = 4;

        for (int i = 0; i < 4; i++)
        {
            GameObject t = New("Tab - " + tabNames[i], tabsGO.transform);
            TL(t, 60 + 222 * i, 184, 210, 57);
            Image tbg = t.AddComponent<Image>();
            tbg.color = new Color(0, 0, 0, 0);

            GameObject ul = New("Underline", t.transform);
            RectTransform ur = (RectTransform)ul.transform;
            ur.anchorMin = new Vector2(0, 0); ur.anchorMax = new Vector2(1, 0); ur.pivot = new Vector2(0.5f, 0);
            ur.anchoredPosition = Vector2.zero; ur.sizeDelta = new Vector2(0, 1);
            Image uli = ul.AddComponent<Image>(); uli.raycastTarget = false;

            TMP_Text tl = Text("Label", t.transform, tabNames[i], cinzel, 24, Muted, 0, 0, 210, 57, TextAlignmentOptions.Center);
            tl.characterSpacing = 2f;

            InventoryTabUI tab = t.AddComponent<InventoryTabUI>();
            SerializedObject ts = new SerializedObject(tab);
            ts.FindProperty("category").enumValueIndex = (int)cats[i];
            ts.FindProperty("label").stringValue = tabNames[i];
            ts.FindProperty("background").objectReferenceValue = tbg;
            ts.FindProperty("underline").objectReferenceValue = uli;
            ts.FindProperty("labelText").objectReferenceValue = tl;
            ts.ApplyModifiedPropertiesWithoutUndo();

            tabs.GetArrayElementAtIndex(i).objectReferenceValue = tab;
        }

        // ---- panels
        Transform left = Panel("Panel - Satchel", L, 60, 268, 600, 649);
        Transform mid = Panel("Panel - Equipment", L, 684, 268, 480, 649);
        Transform right = Panel("Panel - Detail", L, 1188, 268, 672, 649);

        BuildSatchel(left, s);
        BuildEquipment(mid, s);
        BuildDetail(right, s);

        // ---- footer hints
        Text("Hints Left", L, "<color=#8a8174>[ Q / E ]</color>  Category        <color=#8a8174>[ ↑↓←→ ]</color>  Navigate        <color=#8a8174>[ F ]</color>  Inspect", cormorant, 24, Muted, 60, 950, 1000, 38, TextAlignmentOptions.MidlineLeft);
        Text("Hints Right", L, "<color=#8a8174>[ Enter ]</color>  Equip        <color=#8a8174>[ Esc ]</color>  Back", cormorant, 24, Muted, 1060, 950, 800, 38, TextAlignmentOptions.MidlineRight);

        s.FindProperty("sealedIcon").objectReferenceValue = Icon("lock");
        s.ApplyModifiedPropertiesWithoutUndo();

        return page;
    }

    private static void BuildSatchel(Transform p, SerializedObject s)
    {
        Text("Header", p, "Satchel", cinzel, 28, Gold, 28, 24, 300, 40, TextAlignmentOptions.MidlineLeft);
        TMP_Text count = Text("Count", p, "00 / 40", cormorant, 25, Muted, 272, 24, 300, 40, TextAlignmentOptions.MidlineRight);
        Rule(p, 28, 77, 544);

        // scroll view
        GameObject view = New("Satchel Scroll", p);
        TL(view, 28, 98, 560, 230);
        ScrollRect sr = view.AddComponent<ScrollRect>();
        view.AddComponent<RectMask2D>();
        Image hit = view.AddComponent<Image>(); hit.color = new Color(0, 0, 0, 0);   // so the wheel works over gaps

        GameObject content = New("Grid", view.transform);
        RectTransform cr = (RectTransform)content.transform;
        cr.anchorMin = new Vector2(0, 1); cr.anchorMax = new Vector2(1, 1); cr.pivot = new Vector2(0.5f, 1);
        cr.anchoredPosition = Vector2.zero; cr.sizeDelta = new Vector2(0, 230);
        GridLayoutGroup grid = content.AddComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(108, 108);
        grid.spacing = new Vector2(18, 14);
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = 4;
        ContentSizeFitter fit = content.AddComponent<ContentSizeFitter>();
        fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        sr.content = cr;
        sr.viewport = (RectTransform)view.transform;
        sr.horizontal = false;
        sr.movementType = ScrollRect.MovementType.Clamped;
        sr.scrollSensitivity = 40f;

        InventorySlotUI template = Slot("Slot Template", content.transform, 0, 0, 108, 108, 50, InventorySlotUI.Kind.Satchel, true);

        s.FindProperty("satchelCountText").objectReferenceValue = count;
        s.FindProperty("satchelScroll").objectReferenceValue = sr;
        s.FindProperty("satchelGrid").objectReferenceValue = content.transform;
        s.FindProperty("satchelSlotTemplate").objectReferenceValue = template;

        // relics of the five
        Text("Relics Header", p, "Relics of the Five", cinzel, 26, Gold, 28, 343, 380, 40, TextAlignmentOptions.MidlineLeft);
        TMP_Text rc = Text("Relics Count", p, "00 / 05 awakened", cormorant, 25, Muted, 272, 343, 300, 40, TextAlignmentOptions.MidlineRight);
        Rule(p, 28, 397, 544);
        s.FindProperty("relicCountText").objectReferenceValue = rc;

        SerializedProperty relics = s.FindProperty("relicSlots");
        relics.arraySize = 5;

        for (int i = 0; i < 5; i++)
        {
            InventorySlotUI slot = Slot("Relic " + (i + 1), p, 30 + 109 * i, 418, 90, 90, 40, InventorySlotUI.Kind.Relic, false);
            Set(slot, "relicIndex", i);

            TMP_Text n = Text("Name", slot.transform, "", cinzel, 16, Muted, -15, 98, 120, 22, TextAlignmentOptions.Center);
            n.characterSpacing = 2f;
            TMP_Text st = Text("State", slot.transform, "Sealed", cormorant, 20, Muted, -15, 121, 120, 26, TextAlignmentOptions.Center);
            Set(slot, "nameText", n);
            Set(slot, "stateText", st);

            relics.GetArrayElementAtIndex(i).objectReferenceValue = slot;
        }

        Text("Relics Footer", p, "The remaining kingdoms keep their secrets.", cormorant, 24, Muted, 28, 578, 544, 36, TextAlignmentOptions.MidlineLeft);
    }

    private static void BuildEquipment(Transform p, SerializedObject s)
    {
        Text("Header", p, "Equipment", cinzel, 28, Gold, 28, 24, 300, 40, TextAlignmentOptions.MidlineLeft);
        Rule(p, 28, 80, 424);

        string[] names = { "Weapon", "Shield", "Helmet", "Chest", "Gloves", "Boots", "Ring I", "Ring II" };
        string[] icons = { "sword", "shield", "hard-hat", "shirt", "hand", "footprints", "circle", "circle" };

        SerializedProperty slots = s.FindProperty("equipmentSlots");
        slots.arraySize = 8;

        for (int i = 0; i < 8; i++)
        {
            float x = i % 2 == 0 ? 102 : 290;
            float y = 104 + 132 * (i / 2);

            InventorySlotUI slot = Slot("Slot - " + names[i], p, x, y, 88, 88, 40, InventorySlotUI.Kind.Equipment, false);
            SerializedObject so = new SerializedObject(slot);
            so.FindProperty("equipmentSlot").enumValueIndex = i;
            so.FindProperty("emptyIcon").objectReferenceValue = Icon(icons[i]);
            so.ApplyModifiedPropertiesWithoutUndo();

            TMP_Text n = Text("Name", slot.transform, names[i], cormorant, 23, Muted, -30, 94, 148, 30, TextAlignmentOptions.Center);
            Set(slot, "nameText", n);

            // a worn item looks like the empty slot but bright
            slot.fillFilled = new Color(0.075f, 0.07f, 0.062f, 1f);
            slot.nameActive = Parchment;
            slot.nameInactive = Muted;

            slots.GetArrayElementAtIndex(i).objectReferenceValue = slot;
        }
    }

    private static void BuildDetail(Transform p, SerializedObject s)
    {
        TMP_Text empty = Text("Empty Message", p, "", cormorant, 27, Muted, 28, 280, 616, 60, TextAlignmentOptions.Center);
        s.FindProperty("emptyDetailText").objectReferenceValue = empty;

        GameObject content = New("Detail", p);
        Stretch(content);
        Transform c = content.transform;
        s.FindProperty("detailContent").objectReferenceValue = content;

        TMP_Text type = Text("Type", c, "Ancient Relic", cinzel, 20, GoldDim, 28, 22, 400, 32, TextAlignmentOptions.MidlineLeft);
        type.characterSpacing = 2f;
        TMP_Text tags = Text("Tags", c, "Bound · Unique", cormorant, 23, Muted, 272, 22, 372, 32, TextAlignmentOptions.MidlineRight);

        // icon box
        GameObject frame = New("Icon Frame", c);
        TL(frame, 28, 74, 108, 108);
        Image frameImg = frame.AddComponent<Image>(); frameImg.color = new Color(0.62f, 0.16f, 0.15f);
        frameImg.raycastTarget = false;
        GameObject inner = New("Inner", frame.transform);
        Inset(inner, 1);
        Image innerImg = inner.AddComponent<Image>(); innerImg.color = new Color(0.07f, 0.064f, 0.056f, 1f); innerImg.raycastTarget = false;
        GameObject icon = New("Icon", frame.transform);
        Center(icon, 58, 58);
        Image iconImg = icon.AddComponent<Image>(); iconImg.raycastTarget = false; iconImg.preserveAspect = true;

        TMP_Text name = Text("Name", c, "Heart of the First", cinzel, 38, Gold, 164, 84, 490, 50, TextAlignmentOptions.MidlineLeft);
        name.characterSpacing = 1.5f;
        name.enableAutoSizing = true; name.fontSizeMin = 24; name.fontSizeMax = 38;
        name.textWrappingMode = TextWrappingModes.NoWrap;
        TMP_Text sub = Text("Subtitle", c, "Relic of Life · Rank II", cormorant, 26, Muted, 164, 138, 490, 36, TextAlignmentOptions.MidlineLeft);
        Rule(c, 28, 203, 616);

        TMP_Text desc = Text("Description", c, "", cormorant, 27, Parchment, 28, 222, 616, 96, TextAlignmentOptions.TopLeft);
        desc.lineSpacing = -6f;

        // stats
        GameObject list = New("Stats", c);
        TL(list, 28, 318, 616, 184);
        VerticalLayoutGroup vl = list.AddComponent<VerticalLayoutGroup>();
        vl.childControlHeight = false; vl.childControlWidth = true; vl.childForceExpandHeight = false; vl.spacing = 0;

        GameObject row = New("Stat Row Template", list.transform);
        ((RectTransform)row.transform).sizeDelta = new Vector2(616, 46);
        Text("Label", row.transform, "Maximum health", cormorant, 26, Muted, 0, 0, 400, 46, TextAlignmentOptions.MidlineLeft);
        Text("Value", row.transform, "+120", cormorant, 26, Parchment, 216, 0, 400, 46, TextAlignmentOptions.MidlineRight);
        Rule(c, 28, 502, 616);

        // effect line
        GameObject effect = New("Effect", c);
        TL(effect, 28, 520, 616, 40);
        GameObject eIcon = New("Icon", effect.transform);
        TL(eIcon, 0, 9, 22, 22);
        Image eImg = eIcon.AddComponent<Image>(); eImg.raycastTarget = false; eImg.preserveAspect = true;
        TMP_Text eText = Text("Text", effect.transform, "", cormorant, 25, Parchment, 32, 0, 584, 40, TextAlignmentOptions.MidlineLeft);

        // action button
        GameObject btn = New("Action Button", c);
        TL(btn, 28, 571, 616, 62);
        Image bBorder = btn.AddComponent<Image>(); bBorder.color = new Color(0.62f, 0.50f, 0.30f, 1f);
        GameObject bFill = New("Fill", btn.transform);
        Inset(bFill, 1);
        Image bFillImg = bFill.AddComponent<Image>(); bFillImg.color = Color.white; bFillImg.raycastTarget = false;
        TMP_Text bLabel = Text("Label", btn.transform, "Equipped", cinzel, 25, Gold, 0, 0, 616, 62, TextAlignmentOptions.Center);
        bLabel.characterSpacing = 3f;
        Button button = btn.AddComponent<Button>();
        button.targetGraphic = bFillImg;
        ColorBlock cb = button.colors;
        cb.normalColor = new Color(0.09f, 0.082f, 0.07f, 1f);
        cb.highlightedColor = new Color(0.17f, 0.15f, 0.115f, 1f);
        cb.selectedColor = new Color(0.17f, 0.15f, 0.115f, 1f);
        cb.pressedColor = new Color(0.22f, 0.19f, 0.14f, 1f);
        cb.colorMultiplier = 1f;
        cb.fadeDuration = 0.08f;
        button.colors = cb;
        Navigation nav = button.navigation; nav.mode = Navigation.Mode.None; button.navigation = nav;

        s.FindProperty("typeText").objectReferenceValue = type;
        s.FindProperty("tagsText").objectReferenceValue = tags;
        s.FindProperty("iconFrame").objectReferenceValue = frameImg;
        s.FindProperty("iconImage").objectReferenceValue = iconImg;
        s.FindProperty("nameText").objectReferenceValue = name;
        s.FindProperty("subtitleText").objectReferenceValue = sub;
        s.FindProperty("descriptionText").objectReferenceValue = desc;
        s.FindProperty("statsList").objectReferenceValue = list.transform;
        s.FindProperty("statRowTemplate").objectReferenceValue = row;
        s.FindProperty("effectRow").objectReferenceValue = effect;
        s.FindProperty("effectIcon").objectReferenceValue = eImg;
        s.FindProperty("effectText").objectReferenceValue = eText;
        s.FindProperty("actionButton").objectReferenceValue = button;
        s.FindProperty("actionLabel").objectReferenceValue = bLabel;
    }

    // =================================================================
    // PIECES
    // =================================================================

    private static InventorySlotUI Slot(string name, Transform parent, float x, float y, float w, float h, float iconSize, InventorySlotUI.Kind kind, bool withCount)
    {
        GameObject go = New(name, parent);
        TL(go, x, y, w, h);

        Image border = go.AddComponent<Image>();
        GameObject fillGO = New("Fill", go.transform);
        Inset(fillGO, 1);
        Image fill = fillGO.AddComponent<Image>(); fill.raycastTarget = false;

        GameObject iconGO = New("Icon", go.transform);
        Center(iconGO, iconSize, iconSize);
        Image icon = iconGO.AddComponent<Image>(); icon.raycastTarget = false; icon.preserveAspect = true;

        InventorySlotUI slot = go.AddComponent<InventorySlotUI>();
        slot.targetGraphic = border;
        slot.transition = Selectable.Transition.None;

        SerializedObject so = new SerializedObject(slot);
        so.FindProperty("kind").enumValueIndex = (int)kind;
        so.FindProperty("border").objectReferenceValue = border;
        so.FindProperty("fill").objectReferenceValue = fill;
        so.FindProperty("icon").objectReferenceValue = icon;

        if (withCount)
        {
            GameObject cGO = New("Count", go.transform);
            RectTransform r = (RectTransform)cGO.transform;
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(1, 0);
            r.anchoredPosition = new Vector2(-6, 2);
            r.sizeDelta = new Vector2(50, 26);
            TextMeshProUGUI t = cGO.AddComponent<TextMeshProUGUI>();
            t.font = cormorant; t.fontSize = 21; t.color = Parchment; t.alignment = TextAlignmentOptions.BottomRight; t.raycastTarget = false; t.text = "00";
            so.FindProperty("countText").objectReferenceValue = t;
        }

        so.ApplyModifiedPropertiesWithoutUndo();
        return slot;
    }

    private static Transform Panel(string name, Transform parent, float x, float y, float w, float h)
    {
        GameObject go = New(name, parent);
        TL(go, x, y, w, h);

        Image border = go.AddComponent<Image>(); border.color = PanelBorder; border.raycastTarget = false;
        GameObject fill = New("Fill", go.transform);
        Inset(fill, 1);
        Image f = fill.AddComponent<Image>(); f.color = PanelFill; f.raycastTarget = false;

        // gold corner brackets
        float len = 14f, th = 2f;
        foreach (int sx in new[] { 0, 1 })
        foreach (int sy in new[] { 0, 1 })
        {
            float cx = sx == 0 ? -1 : w + 1 - len;
            float cy = sy == 0 ? -1 : h + 1 - th;
            Bar(go.transform, cx, cy, len, th);
            Bar(go.transform, sx == 0 ? -1 : w + 1 - th, sy == 0 ? -1 : h + 1 - len, th, len);
        }

        return go.transform;
    }

    private static void Bar(Transform parent, float x, float y, float w, float h)
    {
        GameObject b = New("Corner", parent);
        TL(b, x, y, w, h);
        Image i = b.AddComponent<Image>(); i.color = Corner; i.raycastTarget = false;
    }

    private static void Rule(Transform parent, float x, float y, float w)
    {
        GameObject r = New("Divider", parent);
        TL(r, x, y, w, 1);
        Image i = r.AddComponent<Image>(); i.color = Line; i.raycastTarget = false;
    }

    private static void DiamondOutline(Transform parent, float cx, float cy, float side)
    {
        GameObject outer = New("Diamond", parent);
        TL(outer, cx - side * 0.5f, cy - side * 0.5f, side, side);
        RectTransform r = (RectTransform)outer.transform;
        r.pivot = new Vector2(0.5f, 0.5f);
        r.anchoredPosition = new Vector2(cx, -cy);
        outer.transform.localRotation = Quaternion.Euler(0, 0, 45);
        Image o = outer.AddComponent<Image>(); o.color = GoldDim; o.raycastTarget = false;

        GameObject inner = New("Inner", outer.transform);
        Inset(inner, 1.6f);
        Image i = inner.AddComponent<Image>(); i.color = Bg; i.raycastTarget = false;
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

    /// Position from the parent's top-left corner (design pixels).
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
        t.text = value;
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.textWrappingMode = TextWrappingModes.Normal;
        t.overflowMode = TextOverflowModes.Overflow;
        t.raycastTarget = false;
        return t;
    }

    private static Sprite Icon(string name)
    {
        return AssetDatabase.LoadAssetAtPath<Sprite>(IconDir + "icon-" + name + ".png");
    }

    private static void Set(Object target, string field, object value)
    {
        SerializedObject so = new SerializedObject(target);
        SerializedProperty p = so.FindProperty(field);

        if (value is bool) p.boolValue = (bool)value;
        else if (value is int) p.intValue = (int)value;
        else if (value is string) p.stringValue = (string)value;
        else p.objectReferenceValue = value as Object;

        so.ApplyModifiedPropertiesWithoutUndo();
    }

    /// The key hints use arrow symbols; if the body font lacks them, borrow them from TMP's default font.
    private static void EnsureArrowGlyphs()
    {
        if (cormorant == null)
            return;

        uint[] missing;
        if (cormorant.HasCharacters("←↑→↓·", out missing, false, true))
            return;

        TMP_FontAsset fallback = TMP_Settings.defaultFontAsset;

        if (fallback != null && !cormorant.fallbackFontAssetTable.Contains(fallback))
        {
            cormorant.fallbackFontAssetTable.Add(fallback);
            EditorUtility.SetDirty(cormorant);
            AssetDatabase.SaveAssets();
            Debug.Log("Inventory: added " + fallback.name + " as fallback font for the arrow symbols.");
        }
    }
}
