using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// =====================================================================
// InventoryScreen  =  the full-screen Inventory page of the pause menu
//
//   Tabs        Weapons / Items / Map   (Q / E)
//   Weapons     grid of the weapons you carry
//   Items       vertical list (icon, name, type, amount)
//   Map         top-down map of the level with your position (MapView)
//   Detail      the selected item (all its text comes from its ItemData)
//
//   Arrows / mouse = select     Enter / double-click = equip / unequip
//   F = jump to the detail button     Esc = back
//
// All texts, colours and layout live in the prefab, so you can edit them
// there. Item names, icons, descriptions and stats are edited on the
// ItemData assets (Assets/Project/Inventory/Items).
// =====================================================================

public class InventoryScreen : MonoBehaviour
{
    [Header("Keys")]
    [SerializeField] private KeyCode previousTabKey = KeyCode.Q;
    [SerializeField] private KeyCode nextTabKey = KeyCode.E;
    [SerializeField] private KeyCode inspectKey = KeyCode.F;

    [Header("Header")]
    [SerializeField] private TMP_Text headerStatsText;
    [Tooltip("{0} = level, {1} = Chronis")]
    [SerializeField] private string headerStatsFormat = "Level {0}      /      {1:N0} Chronis";

    [Header("Tabs")]
    [SerializeField] private InventoryTabUI[] tabs;
    [SerializeField] private int startTab = 0;

    [Header("Satchel")]
    [SerializeField] private TMP_Text satchelCountText;
    [Tooltip("{0} = items carried, {1} = capacity")]
    [SerializeField] private string satchelCountFormat = "{0:00} / {1}";
    [SerializeField] private ScrollRect satchelScroll;
    [SerializeField] private Transform satchelGrid;
    [Tooltip("Copied for every satchel slot (kept switched off).")]
    [SerializeField] private InventorySlotUI satchelSlotTemplate;
    [Tooltip("Always show at least this many slots (empty ones fill the rows).")]
    [SerializeField] private int minimumSlots = 8;
    [SerializeField] private int columns = 4;

    [Header("Panels (shown / hidden per tab)")]
    [SerializeField] private GameObject satchelPanel;
    [SerializeField] private GameObject detailPanel;
    [SerializeField] private GameObject mapPanel;
    [Tooltip("Header of the left panel - shows the tab's name.")]
    [SerializeField] private TMP_Text satchelHeaderText;

    [Header("Items tab: vertical list")]
    [SerializeField] private ScrollRect itemListScroll;
    [SerializeField] private Transform itemList;
    [Tooltip("One row (disabled). Copied for every item.")]
    [SerializeField] private InventorySlotUI itemRowTemplate;
    [SerializeField] private GameObject itemListEmpty;
    [Tooltip("Shown first in the Items list with the amount of Chronis you carry (Items/Chronis.asset).")]
    [SerializeField] private ItemData currencyItem;

    
[Header("Relics of the Five")]
    [SerializeField] private TMP_Text relicCountText;
    [Tooltip("{0} = awakened, {1} = total")]
    [SerializeField] private string relicCountFormat = "{0:00} / {1:00} awakened";
    [SerializeField] private InventorySlotUI[] relicSlots;
    [SerializeField] private Sprite sealedIcon;
    [SerializeField] private string stateSealed = "Sealed";
    [SerializeField] private string stateAwakened = "Awakened";
    [SerializeField] private string stateEquipped = "Equipped";
    [SerializeField] private string sealedDescription = "This relic still sleeps somewhere in the Kingdom of {0}.";

    [Header("Equipment")]
    [SerializeField] private InventorySlotUI[] equipmentSlots;
    [SerializeField] private string[] equipmentSlotNames = { "Weapon", "Shield", "Helmet", "Chest", "Gloves", "Boots", "Ring I", "Ring II" };

    [Header("Detail panel")]
    [SerializeField] private GameObject detailContent;
    [SerializeField] private TMP_Text emptyDetailText;
    [SerializeField] private string emptySlotMessage = "An empty slot.";
    [Tooltip("{0} = slot name")]
    [SerializeField] private string emptyEquipmentMessage = "Nothing is worn as {0}.";
    [SerializeField] private TMP_Text typeText;
    [SerializeField] private TMP_Text tagsText;
    [SerializeField] private Image iconFrame;
    [SerializeField] private Image iconImage;
    [SerializeField] private TMP_Text nameText;
    [SerializeField] private TMP_Text subtitleText;
    [SerializeField] private TMP_Text descriptionText;
    [SerializeField] private Transform statsList;
    [Tooltip("Copied for every stat row. Needs two texts named 'Label' and 'Value'.")]
    [SerializeField] private GameObject statRowTemplate;
    [SerializeField] private GameObject effectRow;
    [SerializeField] private Image effectIcon;
    [SerializeField] private TMP_Text effectText;
    [SerializeField] private Button actionButton;
    [SerializeField] private TMP_Text actionLabel;
    [SerializeField] private string labelEquip = "Equip";
    [SerializeField] private string labelEquipped = "Equipped";
    [SerializeField] private string labelAttune = "Attune";
    [SerializeField] private string labelAttuned = "Attuned";

    private readonly List<InventorySlotUI> satchelSlots = new List<InventorySlotUI>();
    private readonly List<InventorySlotUI> itemRows = new List<InventorySlotUI>();
    private readonly List<GameObject> statRows = new List<GameObject>();

    private int currentTab;
    private InventorySlotUI selected;
    private PlayerInventory inventory;
    private PauseMenuPage page;

    // =================================================================

    private void Awake()
    {
        page = GetComponent<PauseMenuPage>();
        currentTab = Mathf.Clamp(startTab, 0, tabs != null && tabs.Length > 0 ? tabs.Length - 1 : 0);

        if (satchelSlotTemplate != null)
            satchelSlotTemplate.gameObject.SetActive(false);

        if (statRowTemplate != null)
            statRowTemplate.SetActive(false);

        if (itemRowTemplate != null)
            itemRowTemplate.gameObject.SetActive(false);

        if (tabs != null)
        {
            for (int i = 0; i < tabs.Length; i++)
            {
                if (tabs[i] == null) continue;
                tabs[i].Owner = this;
                tabs[i].Index = i;
            }
        }

        foreach (InventorySlotUI slot in AllFixedSlots())
            slot.Owner = this;

        if (actionButton != null)
            actionButton.onClick.AddListener(DoAction);
    }

    private void OnEnable()
    {
        if (!Application.isPlaying)
            return;

        inventory = PlayerInventory.Instance;
        inventory.Changed += Refresh;

        selected = null;
        Refresh();
    }

    private void OnDisable()
    {
        if (inventory != null)
            inventory.Changed -= Refresh;
    }

    private void Update()
    {
        if (GameInput.Down(previousTabKey, Act.TabPrev)) SelectTab(currentTab - 1);
        if (GameInput.Down(nextTabKey, Act.TabNext)) SelectTab(currentTab + 1);

        if (GameInput.Down(inspectKey, Act.Special) && actionButton != null && actionButton.gameObject.activeInHierarchy)
            EventSystem.current.SetSelectedGameObject(actionButton.gameObject);
    }

    // =================================================================
    // TABS
    // =================================================================

    public void SelectTab(int index)
    {
        if (tabs == null || tabs.Length == 0)
            return;

        currentTab = (index % tabs.Length + tabs.Length) % tabs.Length;
        Refresh();

        InventorySlotUI first = FirstVisibleSlot();
        if (first != null) Select(first);
        else if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
    }

    private InventoryTabUI CurrentTab { get { return tabs != null && tabs.Length > 0 ? tabs[currentTab] : null; } }
    private bool MapMode { get { return CurrentTab != null && CurrentTab.IsMap; } }
    private bool ListMode { get { return !MapMode && CurrentTab != null && CurrentTab.Category == ItemCategory.Item && itemListScroll != null; } }

    private InventorySlotUI FirstVisibleSlot()
    {
        if (MapMode) return null;
        if (ListMode) return itemRows.Count > 0 && itemRows[0].gameObject.activeSelf ? itemRows[0] : null;
        return satchelSlots.Count > 0 ? satchelSlots[0] : null;
    }

    // =================================================================
    // REFRESH
    // =================================================================

    public void Refresh()
    {
        if (inventory == null)
            return;

        InventorySettings settings = inventory.Settings;

        if (headerStatsText != null)
            headerStatsText.text = string.Format(headerStatsFormat, inventory.Level, inventory.Echoes);

        if (tabs != null)
        {
            for (int i = 0; i < tabs.Length; i++)
                if (tabs[i] != null) tabs[i].SetActive(i == currentTab);
        }

        // which panels this tab uses
        bool map = MapMode, list = ListMode;
        if (mapPanel != null) mapPanel.SetActive(map);
        if (satchelPanel != null) satchelPanel.SetActive(!map);
        if (detailPanel != null) detailPanel.SetActive(!map);
        if (satchelScroll != null) satchelScroll.gameObject.SetActive(!map && !list);
        if (itemListScroll != null) itemListScroll.gameObject.SetActive(!map && list);
        if (satchelHeaderText != null && CurrentTab != null) satchelHeaderText.text = CurrentTab.Label;

        if (map)
        {
            if (page != null) page.FirstSelected = null;
            return;
        }

        if (list) RefreshItemList();
        else RefreshSatchel();
        RefreshRelics(settings);
        RefreshEquipment();

        if (page != null)
            page.FirstSelected = FirstVisibleSlot();

        // keep the detail panel in sync with what is selected
        if (selected != null && selected.isActiveAndEnabled)
            Inspect(selected);
        else
            ShowDetail(null, null);
    }

    private void RefreshItemList()
    {
        List<PlayerInventory.Entry> shown = new List<PlayerInventory.Entry>();
        foreach (PlayerInventory.Entry entry in inventory.Items)
            if (entry.item != null && InTab(entry.item.category, ItemCategory.Item))
                shown.Add(entry);

        if (satchelCountText != null)
            satchelCountText.text = shown.Count == 1 ? "1 item" : shown.Count + " items";

        // Chronis always on top, with the amount you carry
        if (currencyItem != null)
            shown.Insert(0, new PlayerInventory.Entry { item = currencyItem, count = inventory.Echoes });

        if (itemListEmpty != null) itemListEmpty.SetActive(shown.Count == 0);
        if (itemList == null || itemRowTemplate == null) return;

        while (itemRows.Count < shown.Count)
        {
            InventorySlotUI row = Instantiate(itemRowTemplate, itemList);
            row.name = "Row " + itemRows.Count;
            row.Owner = this;
            itemRows.Add(row);
        }

        for (int i = 0; i < itemRows.Count; i++)
        {
            bool used = i < shown.Count;
            itemRows[i].gameObject.SetActive(used);
            if (!used) continue;

            ItemData item = shown[i].item;
            itemRows[i].Show(item, shown[i].count);
            string second = !string.IsNullOrEmpty(item.subtitle) ? item.subtitle : item.typeLabel;
            itemRows[i].SetTexts(item.displayName, second, true);
        }
    }

    /// Only 3 tabs now: shields (Armor) live under Weapons, relics under Items.
    private static bool InTab(ItemCategory itemCategory, ItemCategory tabCategory)
    {
        if (tabCategory == ItemCategory.Weapon) return itemCategory == ItemCategory.Weapon || itemCategory == ItemCategory.Armor;
        if (tabCategory == ItemCategory.Item) return itemCategory == ItemCategory.Item || itemCategory == ItemCategory.Relic;
        return itemCategory == tabCategory;
    }


    private void RefreshSatchel()
    {
        if (satchelCountText != null)
            satchelCountText.text = string.Format(satchelCountFormat, inventory.Items.Count, inventory.Capacity);

        if (satchelGrid == null || satchelSlotTemplate == null)
            return;

        // items of the current tab
        List<PlayerInventory.Entry> shown = new List<PlayerInventory.Entry>();
        ItemCategory? filter = tabs != null && tabs.Length > 0 && tabs[currentTab] != null ? tabs[currentTab].Category : (ItemCategory?)null;

        foreach (PlayerInventory.Entry entry in inventory.Items)
        {
            if (entry.item != null && (filter == null || InTab(entry.item.category, filter.Value)))
                shown.Add(entry);
        }

        int cols = Mathf.Max(1, columns);
        int slotCount = Mathf.Max(minimumSlots, Mathf.CeilToInt(shown.Count / (float)cols) * cols);

        while (satchelSlots.Count < slotCount)
        {
            InventorySlotUI slot = Instantiate(satchelSlotTemplate, satchelGrid);
            slot.name = "Slot " + satchelSlots.Count;
            slot.Owner = this;
            satchelSlots.Add(slot);
        }

        for (int i = 0; i < satchelSlots.Count; i++)
        {
            InventorySlotUI slot = satchelSlots[i];
            bool used = i < slotCount;
            slot.gameObject.SetActive(used);

            if (!used) continue;

            if (i < shown.Count) slot.Show(shown[i].item, shown[i].count);
            else slot.Show(null, 0);
        }
    }

    private void RefreshRelics(InventorySettings settings)
    {
        int total = settings != null ? settings.relicsOfTheFive.Length : 0;

        if (relicCountText != null)
            relicCountText.text = string.Format(relicCountFormat, inventory.AwakenedRelicCount(), total);

        if (relicSlots == null)
            return;

        foreach (InventorySlotUI slot in relicSlots)
        {
            if (slot == null) continue;

            ItemData relic = settings != null && slot.RelicIndex < total ? settings.relicsOfTheFive[slot.RelicIndex] : null;
            PlayerInventory.RelicState state = inventory.GetRelicState(relic);
            string kingdom = relic != null ? relic.relicKingdom : "";

            if (state == PlayerInventory.RelicState.Sealed)
            {
                slot.Show(null, 0, sealedIcon);
                slot.SetTexts(kingdom, stateSealed, false);
            }
            else
            {
                slot.Show(relic, 1);
                slot.SetTexts(kingdom, state == PlayerInventory.RelicState.Equipped ? stateEquipped : stateAwakened, true);
            }
        }
    }

    private void RefreshEquipment()
    {
        if (equipmentSlots == null)
            return;

        foreach (InventorySlotUI slot in equipmentSlots)
        {
            if (slot == null) continue;

            ItemData item = inventory.GetEquipped(slot.EquipmentSlot);
            slot.Show(item, inventory.GetCount(item));
            slot.SetTexts(SlotName(slot.EquipmentSlot), "", item != null);
        }
    }

    // =================================================================
    // SELECTION / DETAIL
    // =================================================================

    public void OnSlotSelected(InventorySlotUI slot)
    {
        selected = slot;
        Inspect(slot);

        if (slot.SlotKind == InventorySlotUI.Kind.Satchel)
            ScrollTo(slot);
    }

    public void OnSlotSubmit(InventorySlotUI slot)
    {
        selected = slot;
        DoAction();
    }

    private void Select(InventorySlotUI slot)
    {
        if (slot != null && EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(slot.gameObject);
    }

    private void Inspect(InventorySlotUI slot)
    {
        if (slot.SlotKind == InventorySlotUI.Kind.Relic && slot.Item == null)
        {
            // sealed relic: show its name, keep its secrets
            InventorySettings s = inventory.Settings;
            ItemData relic = s != null && slot.RelicIndex < s.relicsOfTheFive.Length ? s.relicsOfTheFive[slot.RelicIndex] : null;
            ShowSealed(relic);
            return;
        }

        if (slot.Item == null)
        {
            string message = slot.SlotKind == InventorySlotUI.Kind.Equipment
                ? string.Format(emptyEquipmentMessage, SlotName(slot.EquipmentSlot))
                : emptySlotMessage;

            ShowDetail(null, message);
            return;
        }

        ShowDetail(slot.Item, null);

        // Chronis: show how many you carry under the name
        if (currencyItem != null && slot.Item == currencyItem)
            SetText(subtitleText, "You carry " + inventory.Echoes.ToString("N0") + " Chronis");
    }

    private void ShowDetail(ItemData item, string emptyMessage)
    {
        if (detailContent != null) detailContent.SetActive(item != null);

        if (emptyDetailText != null)
        {
            emptyDetailText.gameObject.SetActive(item == null);
            emptyDetailText.text = emptyMessage ?? "";
        }

        if (item == null)
            return;

        SetText(typeText, item.typeLabel);
        SetText(tagsText, item.tagsLabel);
        SetText(nameText, item.displayName);
        SetText(subtitleText, item.subtitle);
        SetText(descriptionText, item.description);

        if (iconFrame != null) iconFrame.color = item.accentColor;

        if (iconImage != null)
        {
            iconImage.sprite = item.icon;
            iconImage.enabled = item.icon != null;
            iconImage.color = item.accentColor;
        }

        ShowStats(item.stats);

        if (effectRow != null)
        {
            bool hasEffect = !string.IsNullOrEmpty(item.effectText);
            effectRow.SetActive(hasEffect);

            if (hasEffect)
            {
                SetText(effectText, item.effectText);

                if (effectIcon != null)
                {
                    effectIcon.sprite = item.effectIcon != null ? item.effectIcon : item.icon;
                    effectIcon.color = item.effectColor;
                }
            }
        }

        bool canEquip = item.CanEquip && inventory.Has(item);

        if (actionButton != null)
        {
            actionButton.gameObject.SetActive(canEquip);

            if (canEquip && actionLabel != null)
            {
                bool on = inventory.IsEquipped(item);
                actionLabel.text = item.IsRelic ? (on ? labelAttuned : labelAttune) : (on ? labelEquipped : labelEquip);
            }
        }
    }

    private void ShowSealed(ItemData relic)
    {
        if (relic == null)
        {
            ShowDetail(null, emptySlotMessage);
            return;
        }

        if (detailContent != null) detailContent.SetActive(true);
        if (emptyDetailText != null) emptyDetailText.gameObject.SetActive(false);

        SetText(typeText, relic.typeLabel);
        SetText(tagsText, stateSealed);
        SetText(nameText, "Relic of " + relic.relicKingdom);
        SetText(subtitleText, stateSealed);
        SetText(descriptionText, string.Format(sealedDescription, relic.relicKingdom));

        if (iconFrame != null) iconFrame.color = new Color(0.30f, 0.27f, 0.23f);

        if (iconImage != null)
        {
            iconImage.sprite = sealedIcon;
            iconImage.enabled = sealedIcon != null;
            iconImage.color = new Color(0.45f, 0.42f, 0.37f);
        }

        ShowStats(null);
        if (effectRow != null) effectRow.SetActive(false);
        if (actionButton != null) actionButton.gameObject.SetActive(false);
    }

    private void ShowStats(List<ItemStat> stats)
    {
        int count = stats != null ? stats.Count : 0;

        if (statsList == null || statRowTemplate == null)
            return;

        while (statRows.Count < count)
        {
            GameObject row = Instantiate(statRowTemplate, statsList);
            row.name = "Stat " + statRows.Count;
            statRows.Add(row);
        }

        for (int i = 0; i < statRows.Count; i++)
        {
            bool used = i < count;
            statRows[i].SetActive(used);

            if (!used) continue;

            Transform label = statRows[i].transform.Find("Label");
            Transform value = statRows[i].transform.Find("Value");
            if (label != null) label.GetComponent<TMP_Text>().text = stats[i].label;
            if (value != null) value.GetComponent<TMP_Text>().text = stats[i].value;
        }
    }

    // =================================================================
    // EQUIP
    // =================================================================

    private void DoAction()
    {
        if (selected == null || selected.Item == null || inventory == null)
            return;

        ItemData item = selected.Item;

        if (!item.CanEquip)
            return;

        InventorySlotUI keep = selected;
        inventory.ToggleEquip(item);

        // equipment slot emptied: stay on it, the detail shows it is empty now
        if (keep.SlotKind == InventorySlotUI.Kind.Equipment)
            Inspect(keep);

        Select(keep);
    }

    // =================================================================
    // HELPERS
    // =================================================================

    private void ScrollTo(InventorySlotUI slot)
    {
        ScrollRect scroll = ListMode ? itemListScroll : satchelScroll;
        if (scroll == null || scroll.content == null)
            return;

        RectTransform content = scroll.content;
        RectTransform viewport = scroll.viewport != null ? scroll.viewport : (RectTransform)scroll.transform;
        RectTransform item = (RectTransform)slot.transform;

        Canvas.ForceUpdateCanvases();

        float contentHeight = content.rect.height;
        float viewHeight = viewport.rect.height;

        if (contentHeight <= viewHeight)
            return;

        // item's top and bottom measured from the top of the content
        float top = -item.anchoredPosition.y - item.rect.height * (1f - item.pivot.y);
        float bottom = top + item.rect.height;
        float scrollY = content.anchoredPosition.y;

        if (top < scrollY) scrollY = top;
        else if (bottom > scrollY + viewHeight) scrollY = bottom - viewHeight;

        content.anchoredPosition = new Vector2(content.anchoredPosition.x, Mathf.Clamp(scrollY, 0f, contentHeight - viewHeight));
    }

    private string SlotName(PlayerInventory.Slot slot)
    {
        int i = (int)slot;
        return equipmentSlotNames != null && i < equipmentSlotNames.Length ? equipmentSlotNames[i] : slot.ToString();
    }

    private IEnumerable<InventorySlotUI> AllFixedSlots()
    {
        if (relicSlots != null)
            foreach (InventorySlotUI s in relicSlots) if (s != null) yield return s;

        if (equipmentSlots != null)
            foreach (InventorySlotUI s in equipmentSlots) if (s != null) yield return s;
    }

    private static void SetText(TMP_Text text, string value)
    {
        if (text == null) return;
        text.text = value ?? "";
        text.gameObject.SetActive(!string.IsNullOrEmpty(value));
    }
}
