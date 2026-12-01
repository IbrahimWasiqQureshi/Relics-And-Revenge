using UnityEngine;

// =====================================================================
// Checkpoint  =  walk through it to set your respawn point + auto-save
//
// Put on any object with a collider (e.g. a cube). The collider becomes
// a trigger and the cube is invisible while playing (still visible in
// the editor so you can place it).
//   - reaching it: "CHECKPOINT REACHED / Game auto-saved"
//   - refills your healing flasks every time you pass
//   - you respawn here when you die
// =====================================================================

[RequireComponent(typeof(Collider))]
public class Checkpoint : MonoBehaviour
{
    [Header("Checkpoint")]
    [Tooltip("Where you respawn. Empty = this object's position.")]
    [SerializeField] private Transform respawnPoint;
    [Tooltip("Hide the cube while playing.")]
    [SerializeField] private bool hideWhilePlaying = true;
    [SerializeField] private bool refillFlasks = true;

    [Header("Message")]
    [SerializeField] private string title = "CHECKPOINT REACHED";
    [SerializeField] private string subtitle = "Game auto-saved";

    private string id;

    private void Awake()
    {
        Vector3 p = transform.position;
        id = gameObject.scene.name + "/" + name + "@" + Mathf.RoundToInt(p.x) + "," + Mathf.RoundToInt(p.y) + "," + Mathf.RoundToInt(p.z);

        foreach (Collider c in GetComponents<Collider>()) c.isTrigger = true;

        if (hideWhilePlaying)
            foreach (Renderer r in GetComponentsInChildren<Renderer>()) r.enabled = false;
    }

    private void OnTriggerEnter(Collider other)
    {
        Transform root = other.attachedRigidbody != null ? other.attachedRigidbody.transform : other.transform.root;
        if (!root.CompareTag("Player") && !other.CompareTag("Player"))
            return;

        GameObject player = root.CompareTag("Player") ? root.gameObject : other.gameObject;
        Activate(player);
    }

    private void Activate(GameObject player)
    {
        if (refillFlasks)
        {
            HealingFlaskSystem flask = player.GetComponentInParent<HealingFlaskSystem>();
            if (flask != null) flask.RefillFlask();
        }

        if (CheckpointManager.Instance == null)
            return;

        Transform at = respawnPoint != null ? respawnPoint : transform;
        Quaternion facing = respawnPoint != null ? respawnPoint.rotation : player.transform.rotation;
        bool isNew = CheckpointManager.Instance.ReachCheckpoint(id, at.position, facing);

        if (isNew)
            ChronisHUD.Flash(title, subtitle);
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = new Color(0.95f, 0.78f, 0.3f, 0.6f);
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.DrawWireCube(Vector3.zero, Vector3.one);
    }
}