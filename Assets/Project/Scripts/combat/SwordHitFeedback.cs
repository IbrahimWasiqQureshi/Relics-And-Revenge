using UnityEngine;

// =====================================================================
// SwordHitFeedback  =  how a landed hit FEELS (called by WeaponDamage)
//
//   - impact: a bright slash streak across the hit, hot sparks flying off
//     the blade, a short light flash (ImpactFX)
//   - the enemy's body briefly darkens red under the skin (subtle, not a
//     white cartoon flash) - optional
//   - hit stop: the game freezes for a few hundredths of a second
//   - camera shake
// Heavy attacks get a bigger version of everything.
// =====================================================================

public class SwordHitFeedback : MonoBehaviour
{
    [Header("Impact effect")]
    [SerializeField] private bool enableImpact = true;
    [SerializeField] private Color impactColor = new Color(1f, 0.72f, 0.42f);

    [Header("Body tint (subtle)")]
    [SerializeField] private bool enableHitFlash = false;
    [ColorUsage(false)]
    [SerializeField] private Color flashColor = new Color(0.55f, 0.08f, 0.05f);
    [SerializeField, Min(0f)] private float flashDuration = 0.07f;
    [Tooltip("Solid unlit material used for the tint.")]
    [SerializeField] private Material flashMaterial;

    [Header("Hit Stop")]
    [SerializeField] private bool enableHitStop = true;
    [SerializeField, Min(0f)] private float hitStopDuration = 0.07f;
    [SerializeField, Range(0f, 1f)] private float hitStopTimeScale = 0.05f;

    public void OnHit(GameObject target, Vector3 point, Vector3 attackerPos, bool heavy)
    {
        if (CameraShake.Instance != null)
        {
            if (heavy) CameraShake.Instance.Shake(CameraShake.Instance.onHit.x * 1.8f, CameraShake.Instance.onHit.y * 1.4f);
            else CameraShake.Instance.ShakeOnHit();
        }

        if (enableImpact)
        {
            Vector3 dir = point - attackerPos;
            dir.y = 0f;
            ImpactFX.Spawn(point, dir, impactColor, heavy ? 1.45f : 1f);
        }

        if (enableHitFlash && flashMaterial != null && target != null)
            HitFlashReceiver.Flash(target, flashMaterial, flashColor, flashDuration);

        if (enableHitStop)
            HitStopManager.Trigger(hitStopDuration * (heavy ? 1.6f : 1f), hitStopTimeScale);
    }
}
