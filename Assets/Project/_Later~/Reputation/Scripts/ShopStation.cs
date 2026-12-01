using System.Collections.Generic;
using UnityEngine;

// =====================================================================
// ShopStation  =  the merchant / blacksmith (1-2 per scene)
//
// Put on any object (a merchant NPC, a stall, an anvil). Walk up, press [T]:
//   [Y] buy a healing flask charge
//   [U] upgrade your weapon (+15% damage per level, all player weapons)
//   [N] leave
// Prices change with your reputation (Hero = cheaper, Distrusted = dearer).
// Hated players are refused.
// =====================================================================

public class ShopStation : MonoBehaviour
{
    [SerializeField] private string shopName = "Blacksmith";
    [SerializeField] private KeyCode talkKey = KeyCode.T;
    [SerializeField] private float talkRange = 3.5f;
    [SerializeField] private float markerHeight = 2.6f;

    [Header("Prices (before reputation)")]
    [SerializeField] private int flaskPrice = 30;
    [Tooltip("Upgrade price = this x next level (60, 120, 180 ...)")]
    [SerializeField] private int upgradePricePerLevel = 60;

    [Header("Lines")]
    [SerializeField] private string greeting = "Steel and potions, traveller. What do you need?";
    [SerializeField] private string refuseLine = "I don't trade with murderers. Get out of my sight.";

    private GUIStyle markerStyle;
    private string lastMessage;

    private const System.Reflection.BindingFlags Flags =
        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;

    private void Update()
    {
        if (PauseMenu.IsPaused || ReputationUI.DialogueOpen) return;

        Transform player = NPCReputation.FindPlayer();
        if (player == null || Vector3.Distance(player.position, transform.position) > talkRange) return;

        GamePrompt.Show("Press " + talkKey + " to trade with the " + shopName);
        if (Input.GetKeyDown(talkKey))
        {
            lastMessage = null;
            OpenShop();
        }
    }

    private void OpenShop()
    {
        float mult = ReputationManager.Instance.PriceMultiplier();
        var options = new List<ReputationUI.Option>();

        if (mult < 0f)
        {
            options.Add(new ReputationUI.Option(KeyCode.N, "Leave", null));
            ReputationUI.OpenDialogue(shopName, refuseLine, options, transform, talkRange + 3f);
            return;
        }

        int flaskCost = Price(flaskPrice, mult);
        int level = ReputationManager.Instance.WeaponLevel;
        int upgradeCost = Price(upgradePricePerLevel * (level + 1), mult);

        string flaskStatus;
        bool flaskOk = CanBuyFlask(out flaskStatus);
        bool upgradeOk = ReputationManager.Instance.CanUpgradeWeapon;

        options.Add(new ReputationUI.Option(KeyCode.Y,
            "Healing Flask - " + flaskCost + (flaskStatus != null ? " (" + flaskStatus + ")" : ""),
            () => BuyFlask(flaskCost), flaskOk && Wallet.CanAfford(flaskCost)));

        options.Add(new ReputationUI.Option(KeyCode.U,
            upgradeOk ? "Upgrade Weapon Lv" + level + " > " + (level + 1) + " - " + upgradeCost : "Weapon fully upgraded",
            () => BuyUpgrade(upgradeCost), upgradeOk && Wallet.CanAfford(upgradeCost)));

        options.Add(new ReputationUI.Option(KeyCode.N, "Leave", null));

        string discount = mult < 1f ? "  (Your reputation gets you a discount.)" : mult > 1f ? "  (Prices are higher for people like you.)" : "";
        string body = (lastMessage ?? greeting) + discount + "\nYou have " + Wallet.Coins + " " + Wallet.CurrencyName + ".";
        ReputationUI.OpenDialogue(shopName, body, options, transform, talkRange + 3f);
    }

    private static int Price(int basePrice, float mult)
    {
        return Mathf.Max(1, Mathf.RoundToInt(basePrice * mult));
    }

    // ---------------- flask ----------------

    private HealingFlaskSystem PlayerFlask()
    {
        Transform player = NPCReputation.FindPlayer();
        return player != null ? player.GetComponent<HealingFlaskSystem>() : null;
    }

    private bool CanBuyFlask(out string status)
    {
        status = null;
        var flask = PlayerFlask();
        if (flask == null) { status = "no flask"; return false; }
        if (!flask.HasFlask()) return true; // buying gives the bottle (full)

        var maxField = typeof(HealingFlaskSystem).GetField("maxFlasks", Flags);
        int max = maxField != null ? (int)maxField.GetValue(flask) : 3;
        if (flask.GetCurrentFlasks() >= max) { status = "full"; return false; }
        status = flask.GetCurrentFlasks() + "/" + max;
        return true;
    }

    private void BuyFlask(int cost)
    {
        var flask = PlayerFlask();
        if (flask == null || !Wallet.TrySpend(cost)) { OpenShop(); return; }

        if (!flask.HasFlask())
        {
            flask.PickUpFlask();
        }
        else
        {
            // +1 charge (HealingFlaskSystem keeps the count private, so set it directly)
            var current = typeof(HealingFlaskSystem).GetField("currentFlasks", Flags);
            var updateUI = typeof(HealingFlaskSystem).GetMethod("UpdateFlaskUI", Flags);
            if (current != null) current.SetValue(flask, (int)current.GetValue(flask) + 1);
            if (updateUI != null) updateUI.Invoke(flask, null);
        }

        PickupNotice.Show("Bought a Healing Flask");
        lastMessage = "Drink it before you need it, not after.";
        OpenShop();
    }

    // ---------------- weapon ----------------

    private void BuyUpgrade(int cost)
    {
        if (!ReputationManager.Instance.CanUpgradeWeapon || !Wallet.TrySpend(cost)) { OpenShop(); return; }

        ReputationManager.Instance.UpgradeWeapon();
        int pct = Mathf.RoundToInt(ReputationManager.Instance.WeaponLevel * ReputationManager.Instance.Config.damagePerLevel * 100f);
        PickupNotice.Show("Weapon upgraded to Lv" + ReputationManager.Instance.WeaponLevel + "  (+" + pct + "% damage)");
        lastMessage = "There. That edge will bite deeper now.";
        OpenShop();
    }

    // ---------------- marker ----------------

    private void OnGUI()
    {
        if (PauseMenu.IsPaused) return;
        Camera cam = Camera.main;
        Transform player = NPCReputation.FindPlayer();
        if (cam == null || player == null || Vector3.Distance(player.position, transform.position) > 30f) return;

        Vector3 sp = cam.WorldToScreenPoint(transform.position + Vector3.up * markerHeight);
        if (sp.z <= 0f) return;

        float s = Screen.height / 1080f;
        if (markerStyle == null) markerStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        markerStyle.fontSize = Mathf.RoundToInt(24 * s);

        Rect r = new Rect(sp.x - 100 * s, Screen.height - sp.y - 20 * s, 200 * s, 40 * s);
        GUI.color = Color.black;
        GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), shopName.ToUpper(), markerStyle);
        GUI.color = new Color(0.95f, 0.78f, 0.30f);
        GUI.Label(r, shopName.ToUpper(), markerStyle);
        GUI.color = Color.white;
    }
}
