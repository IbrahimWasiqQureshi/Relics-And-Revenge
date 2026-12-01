using System.Collections.Generic;
using UnityEngine;

// =====================================================================
// MerchantShop  =  the merchant behind the stall
//
//  - idles; when you come close he greets you (talking animation)
//  - press E near him: the shop window opens (ShopUI) and he talks
//  - buy with Chronis (for now: Healing Flask; add more items to the list)
//  - he can be killed (3 sword hits by default). A dead merchant sells
//    nothing - the shop is gone for good (this play session).
//
// Needs: Animator with the "Merchant" controller (bool Talking, trigger Die),
// a collider, tag "Enemy" so your sword hits him (he is not an enemy AI).
// =====================================================================

public class MerchantShop : MonoBehaviour, IDamageable
{
    [Header("Shop")]
    [SerializeField] private string merchantName = "Merchant";
    [SerializeField] private List<ShopItem> items = new List<ShopItem>();
    [SerializeField] private KeyCode talkKey = KeyCode.E;
    [Tooltip("Measured from this point (e.g. the front of the counter). Empty = the merchant.")]
    [SerializeField] private Transform interactPoint;
    [SerializeField] private float interactRange = 2.6f;

    [Header("Lines")]
    [SerializeField] private string[] greetings =
    {
        "Ah, a customer. Coin speaks louder than prayers here.",
        "Potions keep a body breathing. Chronis keep me breathing.",
        "Back again? The road's been cruel to you, I see."
    };
    [SerializeField] private string hurtLine = "Hey! Put that blade away!";
    [SerializeField] private string greetWhenNear = "Come, come... take a look.";
    [SerializeField] private float greetDistance = 7f;

    [Header("Health")]
    [SerializeField] private int maxHealth = 60;
    [Tooltip("Seconds the body stays before it is hidden. 0 = stays.")]
    [SerializeField] private float removeBodyAfter = 0f;

    [Header("UI fonts (same as the inventory)")]
    [SerializeField] private TMPro.TMP_FontAsset titleFont;
    [SerializeField] private TMPro.TMP_FontAsset bodyFont;
    [SerializeField] private Sprite chronisIcon;

    public string MerchantName { get { return merchantName; } }
    public IList<ShopItem> Items { get { return items; } }
    public bool IsDead { get; private set; }
    public TMPro.TMP_FontAsset TitleFont { get { return titleFont; } }
    public TMPro.TMP_FontAsset BodyFont { get { return bodyFont; } }
    public Sprite ChronisIcon { get { return chronisIcon; } }

    private Animator animator;
    private int health;
    private bool greeted;
    private float talkUntil;

    private static readonly int TalkingHash = Animator.StringToHash("Talking");
    private static readonly int DieHash = Animator.StringToHash("Die");

    private void Awake()
    {
        animator = GetComponentInChildren<Animator>();
        if (animator != null) animator.updateMode = AnimatorUpdateMode.UnscaledTime; // keeps talking while the shop pauses time
        health = maxHealth;
    }

    private void Update()
    {
        if (IsDead) return;

        Transform player = FindPlayer();
        float distance = player != null ? FlatDistance(player.position, Point) : float.MaxValue;

        // greet once when the player walks up
        if (!greeted && distance < greetDistance)
        {
            greeted = true;
            Talk(2.5f);
            AncientVoice.Say(greetWhenNear, 3.5f);
        }
        if (distance > greetDistance + 5f) greeted = false;

        if (animator != null) animator.SetBool(TalkingHash, Time.unscaledTime < talkUntil || ShopUI.IsOpenFor(this));

        if (ShopUI.IsOpen || PauseMenu.IsPaused || player == null) return;
        if (distance > interactRange) return;

        GamePrompt.Show("Press " + talkKey + " to trade with the " + merchantName.ToLower());
        if (GameInput.Down(talkKey, Act.Interact)) OpenShop();
    }

    private Vector3 Point { get { return interactPoint != null ? interactPoint.position : transform.position; } }

    public void OpenShop()
    {
        if (IsDead) return;
        string line = greetings != null && greetings.Length > 0 ? greetings[Random.Range(0, greetings.Length)] : "";
        ShopUI.Open(this, line);
    }

    public void Talk(float seconds)
    {
        talkUntil = Mathf.Max(talkUntil, Time.unscaledTime + seconds);
    }

    // =================================================================
    // BUYING
    // =================================================================

    /// Why this can't be bought right now (null = it can).
    public string CannotBuyReason(ShopItem entry)
    {
        if (IsDead) return "The merchant is dead";
        if (entry.stock == 0) return "Sold out";
        if (entry.kind == ShopItemKind.FlaskCapacity && PlayerFlask() == null) return "No flask";
        if (entry.kind == ShopItemKind.HealingFlask)
        {
            var flask = PlayerFlask();
            if (flask == null) return "No flask";
            if (flask.HasFlask() && flask.GetCurrentFlasks() >= MaxFlasks(flask)) return "Flasks are full";
        }
        if (!Chronis.CanAfford(entry.price)) return "Not enough Chronis";
        return null;
    }

    /// Owned text for a line, e.g. "2 / 3".
    public string OwnedText(ShopItem entry)
    {
        if (entry.kind == ShopItemKind.HealingFlask)
        {
            var flask = PlayerFlask();
            if (flask == null) return "";
            int have = flask.HasFlask() ? flask.GetCurrentFlasks() : 0;
            return "Carried  " + have + " / " + MaxFlasks(flask);
        }
        if (entry.kind == ShopItemKind.FlaskCapacity)
        {
            var flask = PlayerFlask();
            return flask != null ? "Capacity  " + MaxFlasks(flask) : "";
        }
        if (entry.item != null) return "Carried  " + PlayerInventory.Instance.GetCount(entry.item);
        return "";
    }

    /// Returns a message for the shop window.
    public string Buy(ShopItem entry)
    {
        string reason = CannotBuyReason(entry);
        if (reason != null) return reason;
        if (!Chronis.TrySpend(entry.price)) return "Not enough Chronis";

        if (entry.kind == ShopItemKind.HealingFlask)
        {
            var flask = PlayerFlask();
            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            var current = typeof(HealingFlaskSystem).GetField("currentFlasks", flags);
            var updateUI = typeof(HealingFlaskSystem).GetMethod("UpdateFlaskUI", flags);
            if (!flask.HasFlask())
            {
                flask.PickUpFlask();
                if (current != null) current.SetValue(flask, 1);
            }
            else if (current != null)
            {
                current.SetValue(flask, flask.GetCurrentFlasks() + 1);
            }
            if (updateUI != null) updateUI.Invoke(flask, null);
        }
        else if (entry.kind == ShopItemKind.FlaskCapacity)
        {
            PlayerFlask().IncreaseMaxFlasks(1);
            if (CheckpointManager.Instance != null) CheckpointManager.Instance.SaveUpgrades();
        }
        else if (entry.item != null)
        {
            PlayerInventory.Instance.Add(entry.item, 1);
        }

        if (entry.stock > 0) entry.stock--;
        Talk(1.5f);
        if (entry.kind == ShopItemKind.FlaskCapacity)
            return "Flask capacity is now " + MaxFlasks(PlayerFlask()) + ".";
        return "Bought " + entry.DisplayName + ".";
    }

    // =================================================================
    // GETTING HURT / DYING
    // =================================================================

    public void TakeDamage(int damage)
    {
        if (IsDead) return;
        health -= damage;

        if (ShopUI.IsOpenFor(this)) ShopUI.Close();

        if (health <= 0) { Die(); return; }

        Talk(1.5f);
        AncientVoice.Say(hurtLine, 2.5f);
    }

    private void Die()
    {
        IsDead = true;
        if (ShopUI.IsOpenFor(this)) ShopUI.Close();

        if (animator != null)
        {
            animator.SetBool(TalkingHash, false);
            animator.SetTrigger(DieHash);
        }

        // no more hits, no more trading
        foreach (var c in GetComponents<Collider>()) c.enabled = false;
        gameObject.tag = "Untagged";
        PickupNotice.Show("The merchant is dead. No one will trade with you here.");

        if (removeBodyAfter > 0f) Destroy(gameObject, removeBodyAfter);
    }

    // =================================================================

    private static Transform FindPlayer()
    {
        GameObject p = GameObject.FindGameObjectWithTag("Player");
        return p != null ? p.transform : null;
    }

    public static HealingFlaskSystem PlayerFlask()
    {
        Transform p = FindPlayer();
        return p != null ? p.GetComponent<HealingFlaskSystem>() : null;
    }

    public static int MaxFlasks(HealingFlaskSystem flask)
    {
        var f = typeof(HealingFlaskSystem).GetField("maxFlasks", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        return flask != null ? flask.GetMaxFlasks() : 3;
    }

    private static float FlatDistance(Vector3 a, Vector3 b)
    {
        a.y = 0f; b.y = 0f;
        return Vector3.Distance(a, b);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.8f, 0.3f, 0.7f);
        Gizmos.DrawWireSphere(Point, interactRange);
    }
}
