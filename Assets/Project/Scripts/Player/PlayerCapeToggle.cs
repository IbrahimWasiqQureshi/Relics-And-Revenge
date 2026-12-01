using UnityEngine;

// =====================================================================
// PlayerCapeToggle  =  turns the cape on / off without touching anything
// else on the player.
//
//   Show Cape ON   -> cape visible + swinging, the sword on the back is
//                     pushed out a few cm so it lies ON TOP of the cape
//   Show Cape OFF  -> cape hidden, sword back at its exact original spot
//                     (the player looks exactly like before the cape)
//
// Works in the editor (just tick / untick) and while playing.
// Optional: set a Toggle Key to switch it in-game.
// =====================================================================

[ExecuteAlways]
public class PlayerCapeToggle : MonoBehaviour
{
    [Header("Cape")]
    [Tooltip("Untick to go back to the original look (no cape, sword in its original place).")]
    [SerializeField] private bool showCape = true;

    [Tooltip("The cape object (child of the player).")]
    [SerializeField] private GameObject cape;

    [Tooltip("Press this key in-game to show / hide the cape. None = off.")]
    [SerializeField] private KeyCode toggleKey = KeyCode.None;

    [Header("Sword on the back")]
    [Tooltip("The sheathed sword on the back (PlayerController > Sword On Shoulder).")]
    [SerializeField] private Transform swordOnShoulder;

    [Tooltip("How far (metres) the back sword is pushed away from the body while the cape is on, so it sits on top of the cape.")]
    [SerializeField] private float swordLiftFromBack = 0.075f;

    [Tooltip("Direction 'away from the back', in the sword's parent bone space. Set automatically.")]
    [SerializeField, HideInInspector] private Vector3 backDirectionLocal;

    [Tooltip("The sword's original position (no cape). Captured automatically the first time.")]
    [SerializeField, HideInInspector] private Vector3 originalSwordLocalPosition;

    [SerializeField, HideInInspector] private bool originalCaptured;

    public bool ShowCape
    {
        get { return showCape; }
        set { showCape = value; Apply(); }
    }

    private void OnEnable()
    {
        CaptureIfNeeded();
        Apply();
    }

    private void OnDisable()
    {
        // Component removed / disabled -> leave the player in its original state.
        RestoreSword();
    }

    private void OnValidate()
    {
#if UNITY_EDITOR
        // SetActive is not allowed directly inside OnValidate.
        UnityEditor.EditorApplication.delayCall += () =>
        {
            if (this != null)
            {
                CaptureIfNeeded();
                Apply();
            }
        };
#endif
    }

    private void Update()
    {
        if (Application.isPlaying && toggleKey != KeyCode.None && Input.GetKeyDown(toggleKey))
            ShowCape = !showCape;
    }

    // ---------------------------------------------------------------

    private void CaptureIfNeeded()
    {
        if (swordOnShoulder == null || originalCaptured)
            return;

        originalSwordLocalPosition = swordOnShoulder.localPosition;

        // "Away from the back" = the player's backward direction, stored in
        // the bone's own space so it follows the body when it bends.
        if (swordOnShoulder.parent != null)
            backDirectionLocal = swordOnShoulder.parent.InverseTransformDirection(-transform.forward).normalized;
        else
            backDirectionLocal = -Vector3.forward;

        originalCaptured = true;
    }

    private void Apply()
    {
        if (cape != null && cape.activeSelf != showCape)
            cape.SetActive(showCape);

        if (swordOnShoulder == null || !originalCaptured)
            return;

        float scale = swordOnShoulder.parent != null ? Mathf.Max(0.0001f, swordOnShoulder.parent.lossyScale.x) : 1f;

        swordOnShoulder.localPosition = showCape
            ? originalSwordLocalPosition + backDirectionLocal * (swordLiftFromBack / scale)
            : originalSwordLocalPosition;
    }

    private void RestoreSword()
    {
        if (swordOnShoulder != null && originalCaptured)
            swordOnShoulder.localPosition = originalSwordLocalPosition;
    }

    [ContextMenu("Re-capture original sword position (do this with the cape OFF)")]
    private void Recapture()
    {
        originalCaptured = false;
        CaptureIfNeeded();
        Apply();
    }
}
