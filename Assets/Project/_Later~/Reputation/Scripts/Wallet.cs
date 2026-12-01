using UnityEngine;

// =====================================================================
// Wallet  =  the player's coins.
//
// Uses the currency your inventory already has (PlayerInventory "Echoes"),
// so coins also show in the inventory screen and carry between levels.
//
//   Wallet.Coins
//   Wallet.Add(50);
//   if (Wallet.TrySpend(30)) { ... }
// =====================================================================

public static class Wallet
{
    /// The name shown in the HUD and messages.
    public const string CurrencyName = "Coins";

    public static int Coins { get { return PlayerInventory.Instance.Echoes; } }

    public static void Add(int amount)
    {
        if (amount == 0) return;
        PlayerInventory.Instance.AddEchoes(amount);
        if (amount > 0) PickupNotice.Show("+" + amount + " " + CurrencyName);
    }

    public static bool CanAfford(int amount) { return Coins >= amount; }

    public static bool TrySpend(int amount)
    {
        if (amount < 0 || Coins < amount) return false;
        PlayerInventory.Instance.AddEchoes(-amount);
        return true;
    }

    /// Used by the save system.
    public static void SetCoins(int amount)
    {
        PlayerInventory.Instance.AddEchoes(amount - Coins);
    }
}
