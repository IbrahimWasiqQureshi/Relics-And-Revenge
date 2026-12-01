using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// =====================================================================
// QuickSlotHUD  =  the 3 consumable slots on the gameplay HUD
//
//   3 / 4 / 5   select a slot
//   Use key     use the selected consumable (default Q)
//
// The slots show the inventory items that have "Quick Use" ticked on
// their ItemData (in the order they were picked up). The Healing Flask
// drinks through HealingFlaskSystem; any other item loses 1 and calls
// QuickSlotHUD.ItemUsed so your own scripts can react.
// =====================================================================

public class QuickSlotHUD : MonoBehaviour
{
    [Serializable]
    public class Slot
    {
        public Image border;
        public Image fill;
        public Image icon;
        public TMP_Text count;
        public TMP_Text keyLabel;
        public KeyCode selectKey = KeyCode.Alpha3;
    }

    /// The HUD in the scene (HealingFlaskSystem leaves its Q key to it).
    public static QuickSlotHUD Active { get; private set; }

    /// A non-flask consumable was used from a slot.
    public static event Action<ItemData> ItemUsed;

    [Header("Keys")]
    [SerializeField] private KeyCode useKey = KeyCode.Q;
    [SerializeField] private TMP_Text useHint;
    [Tooltip("{0} = use key")]
    [SerializeField] private string useHintFormat = "[ {0} ]  Use selected consumable";

    [Header("Slots")]
    [SerializeField] private Slot[] slots = new Slot[3];

    [Header("Colours")]
    [SerializeField] private Color borderNormal = new Color(0.25f, 0.22f, 0.19f, 1f);
    [SerializeField] private Color borderSelected = new Color(0.80f, 0.65f, 0.38f, 1f);
    [SerializeField] private Color fillNormal = new Color(0.07f, 0.064f, 0.057f, 0.85f);
    [SerializeField] private Color fillSelected = new Color(0.17f, 0.15f, 0.12f, 0.9f);
    [SerializeField] private Color iconColor = new Color(0.86f, 0.72f, 0.47f, 1f);
    [SerializeField] private Color iconDim = new Color(0.50f, 0.47f, 0.42f, 1f);
    [SerializeField] private Color keyNormal = new Color(0.62f, 0.58f, 0.52f, 1f);
    [SerializeField] private Color keySelected = new Color(0.86f, 0.74f, 0.52f, 1f);

    private int selected;
    private readonly List<ItemData> items = new List<ItemData>();
    private PlayerInventory inventory;
    private HealingFlaskSystem flask;

    private void OnEnable()
    {
        Active = this;
    }

    private void OnDisable()
    {
        if (Active == this) Active = null;
    }

    private void Start()
    {
        inventory = PlayerInventory.Instance;
        inventory.Changed += Refresh;

        if (useHint != null)
            InputHintText.On(useHint, string.Format(useHintFormat, "{" + KeyName(useKey) + "}").Replace("[ {", "{").Replace("} ]", "}"));

        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i] != null && slots[i].keyLabel != null)
                slots[i].keyLabel.text = "[ " + KeyName(slots[i].selectKey) + " ]";
        }

        Refresh();
    }

    private void OnDestroy()
    {
        if (inventory != null)
            inventory.Changed -= Refresh;
    }

    private void Update()
    {
        if (PauseMenu.IsPaused)
            return;

        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i] != null && i < items.Count && Input.GetKeyDown(slots[i].selectKey))
            {
                selected = i;
                Refresh();
            }
        }

        // controller: D-pad left / right picks the slot
        if (items.Count > 0 && (GameInput.PadDown(Act.QuickNext) || GameInput.PadDown(Act.QuickPrev)))
        {
            int dir = GameInput.PadDown(Act.QuickNext) ? 1 : -1;
            int n = Mathf.Min(items.Count, slots.Length);
            selected = ((selected + dir) % n + n) % n;
            Refresh();
        }

        if (GameInput.Down(useKey, Act.UseItem))
            UseSelected();
    }

    // =================================================================

    public void UseSelected()
    {
        ItemData item = selected < items.Count ? items[selected] : null;

        if (item == null)
            return;

        InventorySettings settings = inventory.Settings;

        if (settings != null && item == settings.healingFlask)
        {
            if (flask == null)
            {
                GameObject player = GameObject.FindWithTag("Player");
                if (player != null) flask = player.GetComponent<HealingFlaskSystem>();
            }

            if (flask != null)
                flask.UseFlask();

            return;
        }

        if (inventory.GetCount(item) <= 0)
            return;

        inventory.Remove(item, 1);

        if (ItemUsed != null)
            ItemUsed(item);
    }

    public void Refresh()
    {
        if (inventory == null)
            return;

        items.Clear();

        foreach (PlayerInventory.Entry entry in inventory.Items)
        {
            if (entry.item != null && entry.item.quickUse)
                items.Add(entry.item);
        }

        // nothing to use: the hint is hidden too
        if (useHint != null)
            useHint.gameObject.SetActive(items.Count > 0);

        // keep the selection on a slot that has an item
        if (items.Count > 0 && selected >= items.Count)
            selected = items.Count - 1;

        for (int i = 0; i < slots.Length; i++)
        {
            Slot slot = slots[i];
            if (slot == null) continue;

            ItemData item = i < items.Count ? items[i] : null;

            // a slot (and its key label) only shows once it holds an item
            if (slot.border != null) slot.border.gameObject.SetActive(item != null);
            if (slot.keyLabel != null) slot.keyLabel.gameObject.SetActive(item != null);

            if (item == null) continue;
            bool isSelected = i == selected;
            int count = item != null ? inventory.GetCount(item) : 0;

            if (slot.border != null) slot.border.color = isSelected ? borderSelected : borderNormal;
            if (slot.fill != null) slot.fill.color = isSelected ? fillSelected : fillNormal;
            if (slot.keyLabel != null) slot.keyLabel.color = isSelected ? keySelected : keyNormal;

            if (slot.icon != null)
            {
                slot.icon.enabled = item != null && item.icon != null;
                if (item != null)
                {
                    slot.icon.sprite = item.icon;
                    slot.icon.color = count > 0 ? (isSelected ? iconColor : Color.Lerp(iconColor, iconDim, 0.35f)) : iconDim;
                }
            }

            if (slot.count != null)
            {
                slot.count.gameObject.SetActive(item != null && item.stackable);
                slot.count.text = count.ToString();
            }
        }
    }

    private static string KeyName(KeyCode key)
    {
        string s = key.ToString();
        if (s.StartsWith("Alpha")) return s.Substring(5);
        return s;
    }
}
