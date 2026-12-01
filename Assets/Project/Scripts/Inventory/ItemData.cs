using System.Collections.Generic;
using UnityEngine;

// =====================================================================
// ItemData  =  ONE item of the game (a sword, the healing flask, a relic ...)
//
// Create one:  Project window > right-click > Create > Relics > Inventory > Item
// Everything the inventory screen shows comes from here, so to change an
// item's name, icon, text or stats you only edit this asset.
// =====================================================================

public enum ItemCategory { Weapon, Armor, Item, Relic }

/// The places on the body an item can be worn (rings can go in Ring I or Ring II).
public enum EquipSlot { None, Weapon, Shield, Helmet, Chest, Gloves, Boots, Ring }

[System.Serializable]
public class ItemStat
{
    public string label = "Maximum health";
    public string value = "+120";
}

[CreateAssetMenu(menuName = "Relics/Inventory/Item", fileName = "New Item")]
public class ItemData : ScriptableObject
{
    [Header("Identity")]
    [Tooltip("Unique id (used for saving later). Filled from the asset name if empty.")]
    public string id;
    public string displayName = "New Item";
    [Tooltip("Which tab it is listed under.")]
    public ItemCategory category = ItemCategory.Item;

    [Header("Look")]
    public Sprite icon;
    [Tooltip("Icon colour in the slots.")]
    public Color iconColor = new Color(0.86f, 0.72f, 0.47f, 1f);
    [Tooltip("Colour of the big icon frame and icon in the detail panel (e.g. red for the Relic of Life).")]
    public Color accentColor = new Color(0.76f, 0.60f, 0.34f, 1f);

    [Header("Detail panel text")]
    [Tooltip("Small gold label at the top, e.g. ANCIENT RELIC, WEAPON, CONSUMABLE.")]
    public string typeLabel = "Item";
    [Tooltip("Top-right text, e.g. Bound · Unique.")]
    public string tagsLabel = "";
    [Tooltip("Line under the name, e.g. Relic of Life · Rank II.")]
    public string subtitle = "";
    [TextArea(3, 6)] public string description = "";
    public List<ItemStat> stats = new List<ItemStat>();

    [Tooltip("Optional effect line at the bottom (with a small icon).")]
    [TextArea(1, 3)] public string effectText = "";
    public Sprite effectIcon;
    public Color effectColor = new Color(0.80f, 0.22f, 0.20f, 1f);

    [Header("Stacking")]
    public bool stackable = false;
    public int maxStack = 99;
    [Tooltip("Show the amount in the corner of the slot (e.g. 03).")]
    public bool showCount = true;
    [Tooltip("Keep the item in the satchel when its amount reaches 0 (the healing flask keeps its bottle).")]
    public bool keepWhenEmpty = false;

    [Header("Quick slots (gameplay HUD)")]
    [Tooltip("Shown in the 3 consumable slots on the HUD and used with the Use key.")]
    public bool quickUse = false;

    [Header("Equipping")]
    [Tooltip("Where it is worn. None = can't be equipped (relics are attuned instead).")]
    public EquipSlot equipSlot = EquipSlot.None;

    [Header("Relic (only for relics)")]
    [Tooltip("Kingdom name shown under the relic slot, e.g. Life, Illusion.")]
    public string relicKingdom = "";

    public bool IsRelic { get { return category == ItemCategory.Relic; } }
    public bool CanEquip { get { return equipSlot != EquipSlot.None || IsRelic; } }

    private void OnValidate()
    {
        if (string.IsNullOrEmpty(id))
            id = name.ToLowerInvariant().Replace(' ', '_');

        if (maxStack < 1)
            maxStack = 1;
    }
}
