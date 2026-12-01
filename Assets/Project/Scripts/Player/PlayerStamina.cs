using System;
using UnityEngine;

// =====================================================================
// PlayerStamina  =  souls-like stamina (the yellow bar under the health bar)
//
// Every action costs stamina; it comes back on its own a moment after
// you stop spending it.
//
//   Light attack 15   Heavy attack 25   Dodge 20   Jump 10   Kick 10
//   Sprinting        drains every second while you run
//   Blocking a hit   costs stamina (with 0 stamina the guard breaks)
//
// Run it empty while sprinting and you can't sprint again until the bar
// refills a little ("Sprint Resume At").
//
// Other scripts:   stamina.TrySpend(cost)   (false = not enough stamina)
// =====================================================================

public class PlayerStamina : MonoBehaviour
{
    [Header("Stamina")]
    [SerializeField] private float maxStamina = 100f;
    [Tooltip("Stamina regained per second.")]
    [SerializeField] private float regenPerSecond = 40f;
    [Tooltip("Seconds after the last use before it starts coming back.")]
    [SerializeField] private float regenDelay = 0.8f;
    [Tooltip("Regen speed while holding the shield up (0.4 = 40%).")]
    [SerializeField] private float regenWhileBlocking = 0.4f;

    [Header("Costs")]
    public float lightAttackCost = 15f;
    public float heavyAttackCost = 25f;
    public float dodgeCost = 20f;
    public float jumpCost = 10f;
    public float kickCost = 10f;
    [Tooltip("Stamina per second while sprinting.")]
    public float sprintCostPerSecond = 14f;
    [Tooltip("Stamina lost when the shield blocks a hit.")]
    public float blockHitCost = 15f;

    [Header("Rules")]
    [Tooltip("ON (souls-like): an action is allowed while you have ANY stamina, and can take it down to 0.\nOFF: you need the full cost.")]
    [SerializeField] private bool allowWithAnyStamina = true;
    [Tooltip("After running out while sprinting, sprinting comes back at this much stamina.")]
    [SerializeField] private float sprintResumeAt = 25f;
    [Tooltip("With 0 stamina, a blocked hit breaks the guard and hurts.")]
    [SerializeField] private bool guardBreakWhenEmpty = true;

    [Header("Debug")]
    [SerializeField] private bool infiniteStamina = false;

    private float current;
    private float lastUseTime = -10f;
    private bool exhausted;

    private PlayerController playerController;
    private StarterAssets.StarterAssetsInputs inputs;
    private StarterAssets.ThirdPersonController movement;
    private CharacterController characterController;

    /// Stamina changed (current, max).
    public event Action<float, float> Changed;
    /// Tried an action without enough stamina (the bar flashes).
    public event Action NotEnough;

    public float Current { get { return current; } }
    public float Max { get { return maxStamina; } }
    public float Normalized { get { return maxStamina > 0f ? current / maxStamina : 0f; } }
    public bool GuardBreakWhenEmpty { get { return guardBreakWhenEmpty; } }
    public bool IsEmpty { get { return current <= 0.01f; } }

    /// True while sprinting is allowed (not out of breath).
    public bool CanSprint { get { return infiniteStamina || (!exhausted && current > 0.01f); } }

    public bool IsSprinting { get; private set; }

    private void Awake()
    {
        current = maxStamina;

        playerController = GetComponent<PlayerController>();
        inputs = GetComponent<StarterAssets.StarterAssetsInputs>();
        movement = GetComponent<StarterAssets.ThirdPersonController>();
        characterController = GetComponent<CharacterController>();
    }

    private void Update()
    {
        if (Time.deltaTime <= 0f)
            return;

        // ---- sprint drain
        IsSprinting = DetectSprinting();

        if (IsSprinting)
        {
            Spend(sprintCostPerSecond * Time.deltaTime);

            if (IsEmpty)
                exhausted = true;
        }

        // ---- regen
        if (!IsSprinting && Time.time - lastUseTime >= regenDelay && current < maxStamina)
        {
            float rate = regenPerSecond;

            if (playerController != null && playerController.isBlocking)
                rate *= regenWhileBlocking;

            SetCurrent(current + rate * Time.deltaTime);
        }

        if (exhausted && current >= sprintResumeAt)
            exhausted = false;
    }

    private bool DetectSprinting()
    {
        if (inputs == null || !inputs.sprint || inputs.move.sqrMagnitude < 0.01f)
            return false;

        if (movement != null && !movement.enabled)
            return false;

        if (playerController != null && (playerController.isDodging || playerController.isAttacking))
            return false;

        if (!CanSprint)
            return false;

        // only while really running faster than walking
        if (characterController != null && movement != null)
        {
            Vector3 v = characterController.velocity;
            v.y = 0f;
            return v.magnitude > movement.MoveSpeed + 0.3f;
        }

        return true;
    }

    // =================================================================
    // PUBLIC
    // =================================================================

    /// Is there enough stamina for this cost?
    public bool Has(float cost)
    {
        if (infiniteStamina) return true;
        return allowWithAnyStamina ? current > 0.01f : current >= cost;
    }

    /// Spends the cost if possible. Returns false (and flashes the bar) if not.
    public bool TrySpend(float cost)
    {
        if (!Has(cost))
        {
            if (NotEnough != null) NotEnough();
            return false;
        }

        Spend(cost);
        return true;
    }

    /// Takes stamina away (never below 0).
    public void Spend(float amount)
    {
        if (amount <= 0f)
            return;

        lastUseTime = Time.time;

        if (!infiniteStamina)
            SetCurrent(current - amount);
    }

    public void Refill()
    {
        exhausted = false;
        SetCurrent(maxStamina);
    }

    public void SetMax(float newMax, bool refill)
    {
        maxStamina = Mathf.Max(1f, newMax);
        SetCurrent(refill ? maxStamina : Mathf.Min(current, maxStamina));
    }

    private void SetCurrent(float value)
    {
        float clamped = Mathf.Clamp(value, 0f, maxStamina);

        if (Mathf.Approximately(clamped, current))
            return;

        current = clamped;

        if (Changed != null)
            Changed(current, maxStamina);
    }
}
