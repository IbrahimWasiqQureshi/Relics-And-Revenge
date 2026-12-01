using UnityEngine;

// =====================================================================
// QuestEventZone  =  walk into this trigger -> Chapters.Notify(eventId)
// (e.g. "reach_temple"). The collider is made a trigger and the object is
// invisible while playing.
// =====================================================================

[RequireComponent(typeof(Collider))]
public class QuestEventZone : MonoBehaviour
{
    public string eventId = "reach_temple";

    private void Awake()
    {
        foreach (Collider c in GetComponents<Collider>()) c.isTrigger = true;
        foreach (Renderer r in GetComponentsInChildren<Renderer>()) r.enabled = false;
    }

    private void OnTriggerEnter(Collider other)
    {
        Transform root = other.attachedRigidbody != null ? other.attachedRigidbody.transform : other.transform.root;
        if (root.CompareTag("Player") || other.CompareTag("Player"))
            Chapters.Notify(eventId);
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = new Color(0.4f, 0.8f, 1f, 0.5f);
        Gizmos.matrix = transform.localToWorldMatrix;
        BoxCollider box = GetComponent<BoxCollider>();
        if (box != null) Gizmos.DrawWireCube(box.center, box.size);
        else Gizmos.DrawWireCube(Vector3.zero, Vector3.one);
    }
}
