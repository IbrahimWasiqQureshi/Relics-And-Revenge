using System.Collections.Generic;
using UnityEngine;

// =====================================================================
// InventorySettings  =  the inventory's setup (one asset for the whole game)
//
// Lives at  Assets/Project/Resources/Inventory Settings.asset
// (it must stay in a "Resources" folder so the game can find it).
//
//   Starting Items   what the player already carries (sword, shield ...)
//   Relics Of The Five   the five relic slots on the inventory screen
//   Healing Flask / Magical Key   so the flask and door scripts know their items
// =====================================================================

[CreateAssetMenu(menuName = "Relics/Inventory/Inventory Settings", fileName = "Inventory Settings")]
public class InventorySettings : ScriptableObject
{
    [System.Serializable]
    public class StartingItem
    {
        public ItemData item;
        public int count = 1;
        public bool equipped = true;
    }

    [Header("Satchel")]
    [Tooltip("How many different items fit in the satchel.")]
    public int capacity = 40;

    [Header("Player (shown at the top right)")]
    public int startingLevel = 1;
    public int startingEchoes = 0;

    [Header("Starts with")]
    public List<StartingItem> startingItems = new List<StartingItem>();

    [Header("Relics of the Five (in order)")]
    public ItemData[] relicsOfTheFive = new ItemData[5];
    [Tooltip("How many relics can be attuned (equipped) at the same time.")]
    public int relicAttunementSlots = 1;

    [Header("Items used by other scripts")]
    public ItemData healingFlask;
    public ItemData magicalKey;

    public const string ResourcePath = "Inventory Settings";

    public static InventorySettings Load()
    {
        return Resources.Load<InventorySettings>(ResourcePath);
    }
}
