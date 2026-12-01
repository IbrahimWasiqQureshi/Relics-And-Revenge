using UnityEngine;

// =====================================================================
// ShopItem  =  one line in a merchant's shop
//
// Kind:
//   HealingFlask  - +1 healing flask charge (can't buy when flasks are full)
//   Item          - adds the ItemData to the inventory (for later: keys,
//                   materials, weapons ...)
// Name, icon and description come from the ItemData asset.
// =====================================================================

//   FlaskCapacity - +1 maximum healing flask capacity (and a free charge)
public enum ShopItemKind { HealingFlask, Item, FlaskCapacity }

[System.Serializable]
public class ShopItem
{
    public ShopItemKind kind = ShopItemKind.HealingFlask;
    public ItemData item;
    [Tooltip("Optional name shown instead of the item's name.")]
    public string nameOverride = "";
    [Min(0)] public int price = 30;
    [Tooltip("Optional short line shown under the name (else the item's subtitle).")]
    public string blurb = "";
    [Tooltip("How many the merchant has. -1 = unlimited.")]
    public int stock = -1;

    public string DisplayName
    {
        get
        {
            if (!string.IsNullOrEmpty(nameOverride)) return nameOverride;
            return item != null ? item.displayName : "Item";
        }
    }

}
