using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// =====================================================================
// InventoryLayoutTool  =  turns the inventory page of the Pause Menu prefab
// into the 3-tab layout:  Weapons | Items | Map
//   - removes the Armor and Relics tabs, the Equipment panel and the
//     "Relics of the Five" section
//   - Weapons: wide grid (8 columns) + detail panel on the right
//   - Items:   vertical list (icon, name, type, amount) + detail on the right
//   - Map:     full-width map panel (MapView)
// Menu: Tools > Relics > Rebuild Inventory Layout (safe to run again)
// =====================================================================

public static class InventoryLayoutTool
{
    private const string PrefabPath = "Assets/Project/UI/Pause Menu/Pause Menu.prefab";

    [MenuItem("Tools/Relics/Rebuild Inventory Layout")]
    public static void Rebuild()
    {
        string log = Run();
        Debug.Log(log);
    }

    public static string Run()
    {
        var log = new System.Text.StringBuilder();
        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);

        try
        {
            var screen = root.GetComponentInChildren<InventoryScreen>(true);
            Transform layout = screen.transform.Find("Layout (1920x1080)");
            var body = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Project/UI/Fonts/CormorantGaramond SDF.asset");

            // ---------- TABS ----------
            Transform tabsRoot = layout.Find("Tabs");
            Kill(Child(tabsRoot, "Tab - Armor"));
            Kill(Child(tabsRoot, "Tab - Relics"));
            Transform weapons = Child(tabsRoot, "Tab - Weapons");
            Transform items = Child(tabsRoot, "Tab - Items");
            Transform mapTab = Child(tabsRoot, "Tab - Map");
            if (mapTab == null)
            {
                mapTab = Object.Instantiate(items.gameObject, tabsRoot).transform;
                mapTab.name = "Tab - Map";
            }
            var mso = new SerializedObject(mapTab.GetComponent<InventoryTabUI>());
            mso.FindProperty("kind").enumValueIndex = (int)InventoryTabUI.TabKind.Map;
            mso.FindProperty("label").stringValue = "Map";
            mso.ApplyModifiedPropertiesWithoutUndo();
            mapTab.Find("Label").GetComponent<TMP_Text>().text = "Map";
            // tabs sit right under the title line, panels right under the tabs
            const float TabsY = -142f, PanelsY = -214f;
            ((RectTransform)weapons).anchoredPosition = new Vector2(60, TabsY);
            ((RectTransform)items).anchoredPosition = new Vector2(282, TabsY);
            ((RectTransform)mapTab).anchoredPosition = new Vector2(504, TabsY);
            log.AppendLine("Tabs: Weapons | Items | Map");

            // ---------- EQUIPMENT ----------
            if (Kill(Child(layout, "Panel - Equipment"))) log.AppendLine("Equipment panel removed");

            // ---------- SATCHEL (wide, no relics) ----------
            var satchel = (RectTransform)Child(layout, "Panel - Satchel");
            var remove = new List<GameObject>();
            foreach (Transform c in satchel)
            {
                var rt = (RectTransform)c;
                if (c.name.StartsWith("Relic") || (c.name == "Divider" && rt.anchoredPosition.y < -200)) remove.Add(c.gameObject);
            }
            foreach (var g in remove) Object.DestroyImmediate(g);

            const float W = 1104f, H = 649f;
            satchel.anchoredPosition = new Vector2(satchel.anchoredPosition.x, PanelsY);
            var detailPanel = (RectTransform)Child(layout, "Panel - Detail");
            detailPanel.anchoredPosition = new Vector2(detailPanel.anchoredPosition.x, PanelsY);
            float grow = W - satchel.sizeDelta.x;
            satchel.sizeDelta = new Vector2(W, H);
            MoveRightCorners(satchel, grow);

            var count = (RectTransform)Child(satchel, "Count");
            count.anchoredPosition = new Vector2(W - 28 - count.sizeDelta.x, count.anchoredPosition.y);
            var div = (RectTransform)Child(satchel, "Divider");
            div.sizeDelta = new Vector2(W - 56, div.sizeDelta.y);
            var scroll = (RectTransform)Child(satchel, "Satchel Scroll");
            scroll.sizeDelta = new Vector2(W - 56, 520);
            var grid = scroll.Find("Grid").GetComponent<GridLayoutGroup>();
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 8;
            grid.spacing = new Vector2(((W - 56) - 8 * grid.cellSize.x) / 7f, grid.spacing.y);
            log.AppendLine("Weapons grid: 8 columns, relics section removed");

            // ---------- ITEM LIST ----------
            Kill(Child(satchel, "Item List Scroll"));
            RectTransform listScroll = NewRect("Item List Scroll", satchel);
            listScroll.anchoredPosition = scroll.anchoredPosition;
            listScroll.sizeDelta = scroll.sizeDelta;
            listScroll.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0);
            listScroll.gameObject.AddComponent<RectMask2D>();
            var sr = listScroll.gameObject.AddComponent<ScrollRect>();
            sr.horizontal = false;
            sr.movementType = ScrollRect.MovementType.Clamped;
            sr.scrollSensitivity = 40;
            sr.viewport = listScroll;

            RectTransform list = NewRect("List", listScroll);
            list.anchorMin = new Vector2(0, 1); list.anchorMax = new Vector2(1, 1); list.pivot = new Vector2(0.5f, 1);
            list.sizeDelta = Vector2.zero; list.anchoredPosition = Vector2.zero;
            var vlg = list.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 8; vlg.childControlWidth = true; vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true; vlg.childForceExpandHeight = false;
            vlg.padding = new RectOffset(2, 2, 2, 2);
            list.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            sr.content = list;

            // one row: [icon]  Name (gold)             x03
            //                  type / subtitle (dim)
            RectTransform row = NewRect("Row Template", list);
            row.gameObject.AddComponent<LayoutElement>().preferredHeight = 78;
            var border = row.gameObject.AddComponent<Image>();
            RectTransform fill = NewRect("Fill", row); Stretch(fill, 1);
            var fillImg = fill.gameObject.AddComponent<Image>();

            RectTransform iconBox = NewRect("Icon Box", row);
            iconBox.anchorMin = iconBox.anchorMax = new Vector2(0, 0.5f); iconBox.pivot = new Vector2(0, 0.5f);
            iconBox.anchoredPosition = new Vector2(14, 0); iconBox.sizeDelta = new Vector2(56, 56);
            var ib = iconBox.gameObject.AddComponent<Image>(); ib.color = new Color(0.075f, 0.07f, 0.062f, 1f); ib.raycastTarget = false;
            RectTransform icon = NewRect("Icon", iconBox);
            icon.anchorMin = icon.anchorMax = new Vector2(0.5f, 0.5f); icon.pivot = new Vector2(0.5f, 0.5f);
            icon.anchoredPosition = Vector2.zero; icon.sizeDelta = new Vector2(36, 36);
            var iconImg = icon.gameObject.AddComponent<Image>(); iconImg.raycastTarget = false; iconImg.preserveAspect = true;

            var nameT = NewText("Name", row, body, 30, new Color32(0xDB, 0xBD, 0x85, 0xFF), TextAlignmentOptions.BottomLeft);
            var nrt = nameT.rectTransform; nrt.anchorMin = new Vector2(0, 0.5f); nrt.anchorMax = new Vector2(1, 1); nrt.pivot = new Vector2(0, 0);
            nrt.offsetMin = new Vector2(88, 0); nrt.offsetMax = new Vector2(-140, -6);
            var typeT = NewText("Type", row, body, 22, new Color32(0xA3, 0x99, 0x8A, 0xFF), TextAlignmentOptions.TopLeft);
            var trt = typeT.rectTransform; trt.anchorMin = new Vector2(0, 0); trt.anchorMax = new Vector2(1, 0.5f); trt.pivot = new Vector2(0, 1);
            trt.offsetMin = new Vector2(88, 6); trt.offsetMax = new Vector2(-140, 0);
            var countT = NewText("Count", row, body, 30, new Color32(0xD1, 0xC7, 0xB5, 0xFF), TextAlignmentOptions.MidlineRight);
            var crt = countT.rectTransform; crt.anchorMin = new Vector2(1, 0); crt.anchorMax = new Vector2(1, 1); crt.pivot = new Vector2(1, 0.5f);
            crt.sizeDelta = new Vector2(120, 0); crt.anchoredPosition = new Vector2(-24, 0);

            var slot = row.gameObject.AddComponent<InventorySlotUI>();
            var sso = new SerializedObject(slot);
            sso.FindProperty("border").objectReferenceValue = border;
            sso.FindProperty("fill").objectReferenceValue = fillImg;
            sso.FindProperty("icon").objectReferenceValue = iconImg;
            sso.FindProperty("countText").objectReferenceValue = countT;
            sso.FindProperty("nameText").objectReferenceValue = nameT;
            sso.FindProperty("stateText").objectReferenceValue = typeT;
            sso.ApplyModifiedPropertiesWithoutUndo();
            row.gameObject.SetActive(false);

            var empty = NewText("Empty", listScroll, body, 28, new Color32(0xA3, 0x99, 0x8A, 0xFF), TextAlignmentOptions.Center);
            empty.text = "Your satchel holds no items yet.";
            Stretch(empty.rectTransform, 0);
            empty.gameObject.SetActive(false);
            log.AppendLine("Items list built");

            // ---------- MAP PANEL ----------
            Kill(Child(layout, "Panel - Map"));
            var map = (RectTransform)Object.Instantiate(satchel.gameObject, layout).transform;
            map.name = "Panel - Map";
            var strip = new List<GameObject>();
            foreach (Transform c in map) if (c.name != "Fill" && c.name != "Corner" && c.name != "Header" && c.name != "Divider") strip.Add(c.gameObject);
            foreach (var g in strip) Object.DestroyImmediate(g);
            const float MW = 1800f, MH = 716f;   // the map panel is taller: down to the hints line
            map.sizeDelta = new Vector2(MW, MH);
            map.anchoredPosition = satchel.anchoredPosition;
            MoveRightCorners(map, MW - W);
            foreach (Transform c in map)
            {
                var cornerRt = (RectTransform)c;
                if (c.name == "Corner" && cornerRt.anchoredPosition.y < -300f) cornerRt.anchoredPosition += new Vector2(0f, -(MH - H));
            }
            const float AreaH = MH - 98f - 40f;
            map.Find("Header").GetComponent<TMP_Text>().text = "Map";
            var mdiv = (RectTransform)map.Find("Divider");
            mdiv.sizeDelta = new Vector2(MW - 56, mdiv.sizeDelta.y);

            var region = NewText("Region", map, body, 26, new Color32(0xA3, 0x99, 0x8A, 0xFF), TextAlignmentOptions.MidlineRight);
            region.text = "Level";
            region.rectTransform.sizeDelta = new Vector2(700, 40);
            region.rectTransform.anchoredPosition = new Vector2(MW - 28 - 700, -24);

            RectTransform area = NewRect("Map Area", map);
            area.anchoredPosition = new Vector2(28, -98); area.sizeDelta = new Vector2(MW - 56, AreaH);
            area.gameObject.AddComponent<Image>().color = new Color(0.06f, 0.055f, 0.05f, 1f);
            RectTransform mapImg = NewRect("Map", area); Stretch(mapImg, 6);
            var raw = mapImg.gameObject.AddComponent<RawImage>(); raw.raycastTarget = false;
            RectTransform marker = NewRect("You", mapImg);
            marker.anchorMin = marker.anchorMax = new Vector2(0.5f, 0.5f); marker.pivot = new Vector2(0.5f, 0.5f);
            marker.sizeDelta = new Vector2(30, 30);
            var mImg = marker.gameObject.AddComponent<Image>();
            mImg.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Project/UI/Icons/MapArrow.png");
            mImg.color = new Color32(0xF2, 0xC8, 0x5A, 0xFF); mImg.raycastTarget = false;
            var shadow = marker.gameObject.AddComponent<Shadow>(); shadow.effectColor = new Color(0, 0, 0, 0.9f); shadow.effectDistance = new Vector2(2, -2);

            var legend = NewText("Legend", map, body, 22, new Color32(0xA3, 0x99, 0x8A, 0xFF), TextAlignmentOptions.MidlineLeft);
            legend.text = "<color=#F2C85A>▲</color>  You        <color=#8a8174>[ W A S D ]  or  drag</color>  Move        <color=#8a8174>[ Scroll ]  [ + / - ]</color>  Zoom        <color=#8a8174>[ C ]</color>  Back to you";
            legend.rectTransform.sizeDelta = new Vector2(1400, 30);
            legend.rectTransform.anchoredPosition = new Vector2(28, -(98 + AreaH + 4));

            var mv = map.gameObject.AddComponent<MapView>();
            var mvso = new SerializedObject(mv);
            mvso.FindProperty("mapImage").objectReferenceValue = raw;
            mvso.FindProperty("playerMarker").objectReferenceValue = marker;
            mvso.FindProperty("regionText").objectReferenceValue = region;
            mvso.ApplyModifiedPropertiesWithoutUndo();
            map.gameObject.SetActive(false);
            log.AppendLine("Map panel built");

            // ---------- HINTS ----------
            Transform hints = Child(layout, "Hints Left");
            if (hints != null)
                hints.GetComponent<TMP_Text>().text = "<color=#8a8174>[ Q / E ]</color>  Tabs        <color=#8a8174>[ ↑↓←→ ]</color>  Navigate        <color=#8a8174>[ F ]</color>  Inspect";

            // ---------- WIRE ----------
            var so = new SerializedObject(screen);
            var tabsProp = so.FindProperty("tabs");
            tabsProp.arraySize = 3;
            tabsProp.GetArrayElementAtIndex(0).objectReferenceValue = weapons.GetComponent<InventoryTabUI>();
            tabsProp.GetArrayElementAtIndex(1).objectReferenceValue = items.GetComponent<InventoryTabUI>();
            tabsProp.GetArrayElementAtIndex(2).objectReferenceValue = mapTab.GetComponent<InventoryTabUI>();
            so.FindProperty("startTab").intValue = 0;
            so.FindProperty("satchelPanel").objectReferenceValue = satchel.gameObject;
            so.FindProperty("detailPanel").objectReferenceValue = Child(layout, "Panel - Detail").gameObject;
            so.FindProperty("mapPanel").objectReferenceValue = map.gameObject;
            so.FindProperty("satchelHeaderText").objectReferenceValue = satchel.Find("Header").GetComponent<TMP_Text>();
            so.FindProperty("itemListScroll").objectReferenceValue = sr;
            so.FindProperty("itemList").objectReferenceValue = list;
            so.FindProperty("itemRowTemplate").objectReferenceValue = slot;
            so.FindProperty("itemListEmpty").objectReferenceValue = empty.gameObject;
            so.FindProperty("currencyItem").objectReferenceValue = AssetDatabase.LoadAssetAtPath<ItemData>("Assets/Project/Inventory/Items/Chronis.asset");
            so.FindProperty("columns").intValue = 8;
            so.FindProperty("minimumSlots").intValue = 32;
            so.FindProperty("relicSlots").arraySize = 0;
            so.FindProperty("equipmentSlots").arraySize = 0;
            so.FindProperty("relicCountText").objectReferenceValue = null;
            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            log.AppendLine("Saved " + PrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
        return log.ToString();
    }

    // ---------------- helpers ----------------

    private static Transform Child(Transform parent, string name)
    {
        foreach (Transform c in parent) if (c.name == name) return c;
        return null;
    }

    private static bool Kill(Transform t)
    {
        if (t == null) return false;
        Object.DestroyImmediate(t.gameObject);
        return true;
    }

    private static void MoveRightCorners(RectTransform panel, float dx)
    {
        foreach (Transform c in panel)
        {
            var rt = (RectTransform)c;
            if (c.name == "Corner" && rt.anchoredPosition.x > 300f) rt.anchoredPosition += new Vector2(dx, 0f);
        }
    }

    private static RectTransform NewRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
        rt.pivot = new Vector2(0, 1);
        return rt;
    }

    private static void Stretch(RectTransform rt, float inset)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = new Vector2(inset, inset); rt.offsetMax = new Vector2(-inset, -inset);
    }

    private static TextMeshProUGUI NewText(string name, Transform parent, TMP_FontAsset font, float size, Color color, TextAlignmentOptions align)
    {
        var t = NewRect(name, parent).gameObject.AddComponent<TextMeshProUGUI>();
        t.font = font; t.fontSize = size; t.color = color; t.alignment = align;
        t.raycastTarget = false; t.enableWordWrapping = false; t.richText = true;
        return t;
    }
}
