using UnityEngine;
using UnityEngine.Events;

// =====================================================================
// ItemPickup  =  makes any object in the world pickable
//
// Put it on the object (a relic, a ring on the floor, a chest's loot ...),
// pick the Item asset and the amount. When the player is close and
// presses the key, the item goes into the PlayerInventory.
//
// No collider needed (it checks the distance to the player).
// =====================================================================

public class ItemPickup : MonoBehaviour
{
    [Header("What")]
    [SerializeField] private ItemData item;
    [SerializeField] private int amount = 1;

    [Header("How")]
    [SerializeField] private KeyCode pickupKey = KeyCode.R;
    [Tooltip("Pick up just by walking into it (no key).")]
    [SerializeField] private bool pickUpOnTouch = false;
    [SerializeField] private float range = 2.2f;
    [Tooltip("Measure the distance from this point instead of the object (optional).")]
    [SerializeField] private Transform center;
    [Tooltip("{0} = key, {1} = item name")]
    [SerializeField] private string promptText = "Press {0} to take {1}";

    [Header("After pick up")]
    [Tooltip("Objects to switch off (e.g. the relic's glow). The object itself is destroyed if 'Destroy Self' is on.")]
    [SerializeField] private GameObject[] hideOnPickup;
    [SerializeField] private bool destroySelf = true;
    [SerializeField] private UnityEvent onPickedUp;

    [Header("Idle motion (optional)")]
    [SerializeField] private Transform spinTarget;
    [SerializeField] private float spinSpeed = 0f;

    private Transform player;
    private bool taken;

    public ItemData Item { get { return item; } }

    private void Update()
    {
        if (taken || item == null)
            return;

        if (spinTarget != null && spinSpeed != 0f)
            spinTarget.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.World);

        if (PauseMenu.IsPaused)
            return;

        if (player == null)
        {
            GameObject p = GameObject.FindWithTag("Player");
            if (p == null) return;
            player = p.transform;
        }

        Vector3 from = center != null ? center.position : transform.position;
        Vector3 offset = player.position - from;
        offset.y = 0f;

        if (offset.magnitude > range)
            return;

        if (pickUpOnTouch)
        {
            PickUp();
            return;
        }

        GamePrompt.Show(string.Format(promptText, pickupKey, item.displayName));

        if (GameInput.Down(pickupKey, Act.Interact))
            PickUp();
    }

    public void PickUp()
    {
        if (taken || item == null)
            return;

        if (!PlayerInventory.Instance.Add(item, amount))
        {
            PickupNotice.Show("Your satchel is full");
            return;
        }

        taken = true;
        PickupNotice.Show(item, amount);

        if (hideOnPickup != null)
        {
            foreach (GameObject go in hideOnPickup)
            {
                if (go != null) go.SetActive(false);
            }
        }

        if (onPickedUp != null)
            onPickedUp.Invoke();

        if (destroySelf)
            Destroy(gameObject);
        else
            enabled = false;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.9f, 0.75f, 0.4f, 0.8f);
        Vector3 c = center != null ? center.position : transform.position;

        for (int i = 0; i < 32; i++)
        {
            float a = i / 32f * Mathf.PI * 2f, b = (i + 1) / 32f * Mathf.PI * 2f;
            Gizmos.DrawLine(c + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * range, c + new Vector3(Mathf.Cos(b), 0, Mathf.Sin(b)) * range);
        }
    }
}
