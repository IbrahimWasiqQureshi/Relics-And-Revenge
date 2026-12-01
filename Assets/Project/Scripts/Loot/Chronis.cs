using System;
using UnityEngine;

// =====================================================================
// Chronis  =  the game's coin (Bloodborne's "blood echoes").
//
// Stored in the inventory (PlayerInventory), so it carries between levels
// and shows on the inventory screen.
//
//   Chronis.Amount
//   Chronis.Add(25);                 // + shows "+25" on the HUD
//   if (Chronis.TrySpend(100)) ...   // for the shops
//   Chronis.Gained += amount => ...
// =====================================================================

public static class Chronis
{
    public const string Name = "Chronis";

    /// Fired with the amount every time Chronis are gained.
    public static event Action<int> Gained;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatic() { Gained = null; }

    public static int Amount { get { return PlayerInventory.Instance.Echoes; } }

    public static void Add(int amount)
    {
        if (amount <= 0) return;
        PlayerInventory.Instance.AddEchoes(amount);
        if (Gained != null) Gained(amount);
    }

    /// Used by the save system.
    public static void SetAmount(int amount)
    {
        PlayerInventory.Instance.AddEchoes(Mathf.Max(0, amount) - Amount);
    }

    
public static bool CanAfford(int amount) { return Amount >= amount; }

    public static bool TrySpend(int amount)
    {
        if (amount < 0 || Amount < amount) return false;
        PlayerInventory.Instance.AddEchoes(-amount);
        return true;
    }
}
