using UnityEngine;

// =====================================================================
// SwordSwapBlend  (Player 2)
//
// The Equip animation swaps the sword on the shoulder for the sword in the hand at ONE moment
// (the ActiveWeapon event, Swap Time seconds into the clip). Two different objects, so if they are not in
// exactly the same place at that moment you see a "pop".
//
// This makes the shoulder sword
//   - rest on the back (REST placement) all the time, and
//   - glide to the exact hand-sword placement (SWAP placement) during the Equip animation, so at the
//     swap moment the two swords are identical (same position, rotation and size), and
//   - glide back to REST after sheathing.
//
// To change the placements (right-click the component header):
//   "Remember the current shoulder sword placement as REST"
//   "Recalculate SWAP from the hand sword"  <- do this after you move/resize the sword in the hand
//
// PlayerController, PlayerHealth and Player 1 are not touched.
// =====================================================================

public class SwordSwapBlend : MonoBehaviour
{
    [SerializeField] private Animator animator;

    [Tooltip("The sword on the shoulder / back (the one that is visible while the sword is sheathed).")]
    [SerializeField] private Transform shoulderSword;

    [Tooltip("The sword in the hand (only needed for 'Recalculate SWAP').")]
    [SerializeField] private Transform handSword;

    [Tooltip("The Equip animation clip (only needed for 'Recalculate SWAP').")]
    [SerializeField] private AnimationClip equipClip;

    [Header("Equip animation")]
    [SerializeField] private string equipStateName = "Equip";
    [SerializeField] private float clipLength = 1.683f;
    [Tooltip("Seconds into the clip where the ActiveWeapon event fires.")]
    [SerializeField] private float swapTime = 0.75f;

    [Header("Resting on the back (local to the shoulder sword's parent)")]
    [SerializeField] private Vector3 restPosition;
    [SerializeField] private Quaternion restRotation = Quaternion.identity;
    [SerializeField] private float restScale = 1f;

    [Header("At the swap moment = exactly the sword in the hand")]
    [SerializeField] private Vector3 swapPosition;
    [SerializeField] private Quaternion swapRotation = Quaternion.identity;
    [SerializeField] private float swapScale = 1f;

    private int equipHash;

    private void Awake()
    {
        equipHash = Animator.StringToHash(equipStateName);
    }

    private void LateUpdate()
    {
        if (animator == null || shoulderSword == null)
            return;

        float weight = 0f;

        // only matters while the shoulder sword is visible: before the swap when drawing, after the swap when sheathing
        if (shoulderSword.gameObject.activeSelf)
        {
            AnimatorStateInfo state = animator.IsInTransition(0) ? animator.GetNextAnimatorStateInfo(0) : animator.GetCurrentAnimatorStateInfo(0);

            if (state.shortNameHash == equipHash)
            {
                float clipTime = Mathf.Clamp(state.normalizedTime, 0f, 1f) * clipLength;

                if (clipTime <= swapTime)
                    weight = Smooth(clipTime / Mathf.Max(0.0001f, swapTime));                                 // drawing: back -> hand
                else
                    weight = 1f - Smooth((clipTime - swapTime) / Mathf.Max(0.0001f, clipLength - swapTime));  // sheathing: hand -> back
            }
        }

        shoulderSword.localPosition = Vector3.Lerp(restPosition, swapPosition, weight);
        shoulderSword.localRotation = Quaternion.Slerp(restRotation, swapRotation, weight);
        shoulderSword.localScale = Vector3.one * Mathf.Lerp(restScale, swapScale, weight);
    }

    private static float Smooth(float t)
    {
        t = Mathf.Clamp01(t);

        return t * t * (3f - 2f * t);
    }


#if UNITY_EDITOR
    [ContextMenu("Remember the current shoulder sword placement as REST")]
    private void RememberRest()
    {
        if (shoulderSword == null)
            return;

        restPosition = shoulderSword.localPosition;
        restRotation = shoulderSword.localRotation;
        restScale = shoulderSword.localScale.x;

        UnityEditor.EditorUtility.SetDirty(this);
    }

    [ContextMenu("Recalculate SWAP from the hand sword")]
    private void RecalculateSwap()
    {
        if (animator == null || shoulderSword == null || handSword == null || equipClip == null)
        {
            Debug.LogError("SwordSwapBlend: assign Animator, Shoulder Sword, Hand Sword and Equip Clip first.", this);

            return;
        }

        UnityEditor.AnimationMode.StartAnimationMode();

        try
        {
            // freeze the character at the swap moment of the Equip animation
            UnityEditor.AnimationMode.BeginSampling();
            UnityEditor.AnimationMode.SampleAnimationClip(animator.gameObject, equipClip, swapTime);
            UnityEditor.AnimationMode.EndSampling();

            Transform parent = shoulderSword.parent;

            swapPosition = parent.InverseTransformPoint(handSword.position);
            swapRotation = Quaternion.Inverse(parent.rotation) * handSword.rotation;
            swapScale = handSword.lossyScale.x / parent.lossyScale.x;
        }
        finally
        {
            UnityEditor.AnimationMode.StopAnimationMode();
        }

        UnityEditor.EditorUtility.SetDirty(this);
    }
#endif
}
