using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// =====================================================================
// InventorySlotUI  =  one square slot on the inventory screen
// (satchel slot, equipment slot or one of the Relics of the Five).
//
// Mouse over / arrow keys = select it (the detail panel shows the item)
// Enter / double-click    = equip or unequip it
//
// Colours are set here in the Inspector; the InventoryScreen fills the
// item, icon and texts.
// =====================================================================

public class InventorySlotUI : Selectable, IPointerClickHandler, ISubmitHandler
{
    public enum Kind { Satchel, Equipment, Relic }

    [Header("Slot")]
    [SerializeField] private Kind kind = Kind.Satchel;
    [Tooltip("Equipment slots only: which place on the body.")]
    [SerializeField] private PlayerInventory.Slot equipmentSlot;
    [Tooltip("Equipment slots only: the faint icon shown when nothing is worn.")]
    [SerializeField] private Sprite emptyIcon;
    [Tooltip("Relic slots only: 0-4, the position in Inventory Settings > Relics Of The Five.")]
    [SerializeField] private int relicIndex;

    [Header("Parts")]
    [SerializeField] private Image border;
    [SerializeField] private Image fill;
    [SerializeField] private Image icon;
    [SerializeField] private TMP_Text countText;
    [Tooltip("Text under the slot (equipment / relic slots).")]
    [SerializeField] private TMP_Text nameText;
    [Tooltip("Second line under relic slots (Equipped / Awakened / Sealed).")]
    [SerializeField] private TMP_Text stateText;

    [Header("Colours")]
    public Color borderEmpty = new Color(0.24f, 0.22f, 0.19f, 1f);
    public Color borderFilled = new Color(0.55f, 0.44f, 0.27f, 1f);
    public Color borderSelected = new Color(0.86f, 0.70f, 0.42f, 1f);
    public Color fillEmpty = new Color(0.075f, 0.07f, 0.062f, 1f);
    public Color fillFilled = new Color(0.16f, 0.14f, 0.11f, 1f);
    public Color fillSelected = new Color(0.22f, 0.19f, 0.14f, 1f);
    public Color iconEmptyColor = new Color(0.42f, 0.39f, 0.34f, 1f);
    public Color nameActive = new Color(0.86f, 0.72f, 0.47f, 1f);
    public Color nameInactive = new Color(0.50f, 0.47f, 0.42f, 1f);

    public Kind SlotKind { get { return kind; } }
    public PlayerInventory.Slot EquipmentSlot { get { return equipmentSlot; } }
    public int RelicIndex { get { return relicIndex; } }
    public ItemData Item { get; private set; }

    /// Set by the screen that owns the slot.
    public InventoryScreen Owner { get; set; }

    private bool filled;
    private bool highlighted;

    protected override void Awake()
    {
        base.Awake();
        transition = Transition.None;
    }

    // =================================================================

    /// Shows an item (or empty when item is null).
    public void Show(ItemData item, int count, Sprite iconWhenEmpty = null)
    {
        Item = item;
        filled = item != null;

        Sprite sprite = item != null ? item.icon : (iconWhenEmpty != null ? iconWhenEmpty : emptyIcon);

        if (icon != null)
        {
            icon.sprite = sprite;
            icon.enabled = sprite != null;
            icon.color = item != null ? item.iconColor : iconEmptyColor;
        }

        if (countText != null)
        {
            bool showCount = item != null && item.stackable && item.showCount;
            countText.gameObject.SetActive(showCount);
            if (showCount) countText.text = count.ToString("00");
        }

        Refresh();
    }

    public void SetTexts(string name, string state, bool active)
    {
        if (nameText != null)
        {
            nameText.text = name;
            nameText.color = active ? nameActive : nameInactive;
        }

        if (stateText != null)
            stateText.text = state;
    }

    public void SetFilledLook(bool look)
    {
        filled = look;
        Refresh();
    }

    private void Refresh()
    {
        if (border != null) border.color = highlighted ? borderSelected : (filled ? borderFilled : borderEmpty);
        if (fill != null) fill.color = highlighted ? fillSelected : (filled ? fillFilled : fillEmpty);
    }

    // =================================================================
    // INPUT
    // =================================================================

    public override void OnSelect(BaseEventData eventData)
    {
        base.OnSelect(eventData);
        highlighted = true;
        Refresh();

        if (Owner != null)
            Owner.OnSlotSelected(this);
    }

    public override void OnDeselect(BaseEventData eventData)
    {
        base.OnDeselect(eventData);
        highlighted = false;
        Refresh();
    }

    public override void OnPointerEnter(PointerEventData eventData)
    {
        base.OnPointerEnter(eventData);

        if (IsInteractable() && EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(gameObject);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (!IsInteractable())
            return;

        Select();

        if (eventData.clickCount >= 2 && Owner != null)
            Owner.OnSlotSubmit(this);
    }

    public void OnSubmit(BaseEventData eventData)
    {
        if (IsInteractable() && Owner != null)
            Owner.OnSlotSubmit(this);
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        highlighted = false;
        Refresh();
    }
}
