using UnityEngine;

// =====================================================================
// MutantHitbox  =  an invisible damage box on one of the Mutant's fists.
// Switched on and off by MutantBossAI during the active frames of an
// attack (no animation events needed). It only reports the hit -
// MutantBossAI decides damage, knockback and effects.
// =====================================================================

[RequireComponent(typeof(Collider))]
public class MutantHitbox : MonoBehaviour
{
    [SerializeField] private string targetTag = "Player";

    private Collider sphere;
    private MutantBossAI owner;
    private bool hitThisSwing;
    private int damage;
    private float knockback;

    public bool IsActive { get { return sphere != null && sphere.enabled; } }

    private void Awake()
    {
        sphere = GetComponent<Collider>();
        sphere.isTrigger = true;
        sphere.enabled = false;

        // a kinematic body makes sure trigger events always fire,
        // even when the fist moves into a standing player
        Rigidbody body = GetComponent<Rigidbody>();

        if (body == null)
            body = gameObject.AddComponent<Rigidbody>();

        body.isKinematic = true;
        body.useGravity = false;
    }

    public void Init(MutantBossAI ai)
    {
        owner = ai;
    }

    public void Activate(int damageAmount, float knockbackDistance)
    {
        damage = damageAmount;
        knockback = knockbackDistance;
        hitThisSwing = false;
        sphere.enabled = true;
    }

    public void Deactivate()
    {
        if (sphere != null)
            sphere.enabled = false;
    }

    private void OnTriggerEnter(Collider other)
    {
        TryHit(other);
    }

    private void OnTriggerStay(Collider other)
    {
        // catches a player who was already touching the fist when it switched on
        TryHit(other);
    }

    private void TryHit(Collider other)
    {
        if (hitThisSwing || owner == null || !sphere.enabled)
            return;

        if (!other.CompareTag(targetTag))
            return;

        IDamageable target = other.GetComponentInParent<IDamageable>();

        if (target == null)
            return;

        hitThisSwing = true;

        owner.DeliverHit(target, other.transform, damage, knockback, transform.position);
    }
}
