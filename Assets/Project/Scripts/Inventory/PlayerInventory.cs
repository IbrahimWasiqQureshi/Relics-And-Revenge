using System;
using System.Collections.Generic;
using UnityEngine;

// =====================================================================
// PlayerInventory  =  what the player carries and wears
//
// Created automatically the first time anything uses it, and kept when
// the scene changes (so items carry over from level to level).
// You don't need to put it in a scene.
//
// From any script:
//   PlayerInventory.Instance.Add(item, 1);
//   PlayerInventory.Instance.Has(item);
//   PlayerInventory.Instance.GetCount(item);
//   PlayerInventory.Instance.Equip(item);   / Unequip(item)
//   PlayerInventory.Instance.Changed += ...  (anything changed)
// =====================================================================

public class PlayerInventory : MonoBehaviour
{
    /// The 8 places on the Equipment panel.
    public enum Slot { Weapon, Shield, Helmet, Chest, Gloves, Boots, Ring1, Ring2 }
    public const int SlotCount = 8;

    public enum RelicState { Sealed, Awakened, Equipped }

    [Serializable]
    public class Entry
    {
        public ItemData item;
        public int count;
    }

    private static PlayerInventory instance;

    public static PlayerInventory Instance
    {
        get
        {
            if (instance == null)
                Create();

            return instance;
        }
    }

    public static bool Exists { get { return instance != null; } }

    // ---- shown in the Inspector while playing (handy for debugging)
    [SerializeField] private InventorySettings settings;
    [SerializeField] private List<Entry> items = new List<Entry>();
    [SerializeField] private ItemData[] equipped = new ItemData[SlotCount];
    [SerializeField] private List<ItemData> attunedRelics = new List<ItemData>();
    [SerializeField] private int level = 1;
    [SerializeField] private int echoes = 0;

    /// Anything in the inventory changed (items, equipment, echoes).
    public event Action Changed;
    /// An item was added (item, amount added).
    public event Action<ItemData, int> ItemAdded;
    /// An item was equipped (true) or unequipped (false).
    public event Action<ItemData, bool> EquipmentChanged;

    public InventorySettings Settings { get { return settings; } }
    public IList<Entry> Items { get { return items; } }
    public int Capacity { get { return settings != null ? settings.capacity : 40; } }
    public int Level { get { return level; } }
    public int Echoes { get { return echoes; } }

    // =================================================================

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatic()
    {
        instance = null;
    }

    private static void Create()
    {
        GameObject go = new GameObject("Player Inventory");
        DontDestroyOnLoad(go);

        instance = go.AddComponent<PlayerInventory>();
        instance.Setup(InventorySettings.Load());
    }

    private void Awake()
    {
        // someone put a PlayerInventory in a scene by hand: keep only one
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        if (instance == null)
        {
            instance = this;
            DontDestroyOnLoad(gameObject);

            if (settings == null)
                settings = InventorySettings.Load();

            Setup(settings);
        }
    }

    private bool setUp;

    private void Setup(InventorySettings s)
    {
        if (setUp)
            return;

        setUp = true;
        settings = s;

        if (equipped == null || equipped.Length != SlotCount)
            equipped = new ItemData[SlotCount];

        if (settings == null)
        {
            Debug.LogWarning("PlayerInventory: no 'Inventory Settings' asset found in a Resources folder.");
            return;
        }

        level = settings.startingLevel;
        echoes = settings.startingEchoes;

        foreach (InventorySettings.StartingItem start in settings.startingItems)
        {
            if (start == null || start.item == null)
                continue;

            AddSilently(start.item, Mathf.Max(1, start.count));

            if (start.equipped)
                Equip(start.item);
        }
    }

    // =================================================================
    // ITEMS
    // =================================================================

    /// Adds an item. Returns false if the satchel is full.
    public bool Add(ItemData item, int amount = 1)
    {
        if (!AddSilently(item, amount))
            return false;

        if (ItemAdded != null) ItemAdded(item, amount);
        RaiseChanged();
        return true;
    }

    private bool AddSilently(ItemData item, int amount)
    {
        if (item == null || amount <= 0)
            return false;

        Entry entry = Find(item);

        if (entry != null)
        {
            entry.count = item.stackable ? Mathf.Min(entry.count + amount, item.maxStack) : Mathf.Max(entry.count, 1);
            return true;
        }

        if (items.Count >= Capacity)
        {
            Debug.Log("Satchel is full: can't carry " + item.displayName);
            return false;
        }

        items.Add(new Entry { item = item, count = item.stackable ? Mathf.Min(amount, item.maxStack) : 1 });
        return true;
    }

    /// Removes an amount. The item leaves the satchel at 0 (unless it keeps when empty).
    public void Remove(ItemData item, int amount = 1)
    {
        Entry entry = Find(item);

        if (entry == null)
            return;

        SetCount(item, entry.count - amount);
    }

    /// Sets the amount directly (the healing flask uses this for its charges).
    public void SetCount(ItemData item, int count)
    {
        if (item == null)
            return;

        Entry entry = Find(item);

        if (entry == null)
        {
            if (count <= 0 && !item.keepWhenEmpty)
                return;

            if (!AddSilently(item, Mathf.Max(1, count)))
                return;

            entry = Find(item);
            entry.count = Mathf.Clamp(count, 0, item.maxStack);
            RaiseChanged();
            return;
        }

        if (entry.count == count)
            return;

        entry.count = Mathf.Clamp(count, 0, item.maxStack);

        if (entry.count <= 0 && !item.keepWhenEmpty)
        {
            Unequip(item);
            items.Remove(entry);
        }

        RaiseChanged();
    }

    public bool Has(ItemData item)
    {
        return Find(item) != null;
    }

    public int GetCount(ItemData item)
    {
        Entry entry = Find(item);
        return entry != null ? entry.count : 0;
    }

    public Entry Find(ItemData item)
    {
        if (item == null)
            return null;

        for (int i = 0; i < items.Count; i++)
        {
            if (items[i].item == item)
                return items[i];
        }

        return null;
    }

    // =================================================================
    // EQUIPMENT
    // =================================================================

    public ItemData GetEquipped(Slot slot)
    {
        return equipped[(int)slot];
    }

    public bool IsEquipped(ItemData item)
    {
        if (item == null)
            return false;

        if (item.IsRelic)
            return attunedRelics.Contains(item);

        for (int i = 0; i < equipped.Length; i++)
        {
            if (equipped[i] == item)
                return true;
        }

        return false;
    }

    /// Equips (or attunes a relic). Replaces what was in that place.
    public bool Equip(ItemData item)
    {
        if (item == null || !item.CanEquip || !Has(item) || IsEquipped(item))
            return false;

        if (item.IsRelic)
        {
            int max = settings != null ? Mathf.Max(1, settings.relicAttunementSlots) : 1;

            if (attunedRelics.Count >= max)
            {
                ItemData old = attunedRelics[0];
                attunedRelics.RemoveAt(0);
                if (EquipmentChanged != null) EquipmentChanged(old, false);
            }

            attunedRelics.Add(item);
        }
        else
        {
            Slot slot = SlotFor(item);

            ItemData old = equipped[(int)slot];
            if (old != null && EquipmentChanged != null) EquipmentChanged(old, false);

            equipped[(int)slot] = item;
        }

        if (EquipmentChanged != null) EquipmentChanged(item, true);
        RaiseChanged();
        return true;
    }

    public bool Unequip(ItemData item)
    {
        if (item == null || !IsEquipped(item))
            return false;

        if (item.IsRelic)
            attunedRelics.Remove(item);

        for (int i = 0; i < equipped.Length; i++)
        {
            if (equipped[i] == item)
                equipped[i] = null;
        }

        if (EquipmentChanged != null) EquipmentChanged(item, false);
        RaiseChanged();
        return true;
    }

    public void ToggleEquip(ItemData item)
    {
        if (IsEquipped(item)) Unequip(item);
        else Equip(item);
    }

    private Slot SlotFor(ItemData item)
    {
        switch (item.equipSlot)
        {
            case EquipSlot.Shield: return Slot.Shield;
            case EquipSlot.Helmet: return Slot.Helmet;
            case EquipSlot.Chest: return Slot.Chest;
            case EquipSlot.Gloves: return Slot.Gloves;
            case EquipSlot.Boots: return Slot.Boots;
            case EquipSlot.Ring: return equipped[(int)Slot.Ring1] == null ? Slot.Ring1 : (equipped[(int)Slot.Ring2] == null ? Slot.Ring2 : Slot.Ring1);
            default: return Slot.Weapon;
        }
    }

    // =================================================================
    // RELICS OF THE FIVE
    // =================================================================

    public RelicState GetRelicState(ItemData relic)
    {
        if (relic == null || !Has(relic)) return RelicState.Sealed;
        return IsEquipped(relic) ? RelicState.Equipped : RelicState.Awakened;
    }

    public int AwakenedRelicCount()
    {
        int n = 0;

        if (settings != null)
        {
            foreach (ItemData relic in settings.relicsOfTheFive)
            {
                if (relic != null && Has(relic))
                    n++;
            }
        }

        return n;
    }

    // =================================================================
    // LEVEL / ECHOES
    // =================================================================

    public void AddEchoes(int amount)
    {
        echoes = Mathf.Max(0, echoes + amount);
        RaiseChanged();
    }

    public void SetLevel(int newLevel)
    {
        level = Mathf.Max(1, newLevel);
        RaiseChanged();
    }

    private void RaiseChanged()
    {
        if (Changed != null) Changed();
    }
}
