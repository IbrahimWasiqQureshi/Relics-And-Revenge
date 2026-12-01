using UnityEngine;

public class KeyPickup : MonoBehaviour
{
    public static bool HasKey;

    [SerializeField] private KeyCode pickupKey = KeyCode.G;
    [SerializeField] private float pickupRange = 3f;
    [SerializeField] private float rotateSpeed = 90f;
    [SerializeField] private string promptText = "Press G to pick up the magical key";

    private BossHealth boss;
    private LordCommanderBoss lordCommander;
    private Renderer[] renderers;
    private Transform player;
    private bool dropped;

    private void Awake()
    {
        HasKey = false;
        boss = GetComponentInParent<BossHealth>();
        lordCommander = GetComponentInParent<LordCommanderBoss>();
        renderers = GetComponentsInChildren<Renderer>();
    }

    private void Update()
    {
        if (!dropped)
        {
            if ((boss != null && boss.IsDead) || (lordCommander != null && lordCommander.IsDead))
            {
                Drop();
            }
            return;
        }

        transform.Rotate(0f, rotateSpeed * Time.deltaTime, 0f, Space.World);

        if (player == null)
        {
            GameObject p = GameObject.FindWithTag("Player");
            if (p != null) player = p.transform;
            else return;
        }

        float distance = Vector3.Distance(player.position, transform.position);

        if (distance <= pickupRange)
        {
            GamePrompt.Show(promptText);

            if (GameInput.Down(pickupKey, Act.Interact))
            {
                HasKey = true;

                // INVENTORY: the key goes into the satchel
                InventorySettings s = PlayerInventory.Instance.Settings;
                if (s != null && s.magicalKey != null)
                {
                    PlayerInventory.Instance.Add(s.magicalKey, 1);
                    PickupNotice.Show(s.magicalKey, 1);
                }

                Destroy(gameObject);
            }
        }
    }

    /// True if the key was picked up (also counts a key carried in the inventory).
    public static bool PlayerHasKey()
    {
        if (HasKey)
            return true;

        InventorySettings s = PlayerInventory.Instance.Settings;
        return s != null && s.magicalKey != null && PlayerInventory.Instance.Has(s.magicalKey);
    }

    private void Drop()
    {
        dropped = true;
        transform.SetParent(null);
        SetVisible(true);
    }

    private void SetVisible(bool visible)
    {
        foreach (Renderer r in renderers)
        {
            r.enabled = visible;
        }
    }
}
