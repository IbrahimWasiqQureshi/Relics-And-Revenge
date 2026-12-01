using UnityEngine;
using UnityEngine.UI;

// =====================================================================
// PlayerVitalsHUD  =  the red health bar and the gold stamina bar
// (top left of the Gameplay HUD).
//
// Each bar has:
//   Fill    what you have now
//   Trail   a lighter piece that waits a moment, then slides down, so you
//           see how much a hit / an action just took
//
// Finds the player by itself (tag "Player"). Colours are set here.
// =====================================================================

public class PlayerVitalsHUD : MonoBehaviour
{
    [System.Serializable]
    public class Bar
    {
        public RectTransform fill;
        public RectTransform trail;
        public Image fillImage;
        public Image trailImage;
        public Color color = Color.red;
        public Color trailColor = new Color(0.86f, 0.66f, 0.42f, 0.9f);

        [System.NonSerialized] public float shownValue = 1f;
        [System.NonSerialized] public float trailValue = 1f;
        [System.NonSerialized] public float holdUntil;
    }

    [SerializeField] private PlayerHealth health;
    [SerializeField] private PlayerStamina stamina;

    [Header("Bars")]
    [SerializeField] private Bar healthBar = new Bar { color = new Color(0.60f, 0.10f, 0.10f, 1f) };
    [SerializeField] private Bar staminaBar = new Bar { color = new Color(0.76f, 0.60f, 0.30f, 1f), trailColor = new Color(0.98f, 0.90f, 0.66f, 0.85f) };

    [Header("Stamina warnings")]
    [SerializeField] private Color staminaLowColor = new Color(0.78f, 0.42f, 0.18f, 1f);
    [SerializeField] private float staminaLowThreshold = 0.25f;
    [SerializeField] private Color flashColor = new Color(0.95f, 0.25f, 0.18f, 1f);
    [SerializeField] private float flashTime = 0.35f;

    [Header("Health warning")]
    [Tooltip("Below this (0-1) the health bar pulses.")]
    [SerializeField] private float lowHealthThreshold = 0.25f;

    [Header("Timing")]
    [Tooltip("How fast the red fill follows the real health (bar widths per second).")]
    [SerializeField] private float healthFillSpeed = 2.5f;
    [SerializeField] private float trailDelay = 0.5f;
    [SerializeField] private float trailSpeed = 0.7f;

    private float flashUntil;

    private void Start()
    {
        FindPlayer();

        if (healthBar.trailImage != null) healthBar.trailImage.color = healthBar.trailColor;
        if (staminaBar.trailImage != null) staminaBar.trailImage.color = staminaBar.trailColor;

        Apply(healthBar);
        Apply(staminaBar);
    }

    private void OnDestroy()
    {
        if (stamina != null)
            stamina.NotEnough -= OnNotEnough;
    }

    private void FindPlayer()
    {
        GameObject player = GameObject.FindWithTag("Player");
        if (player == null) return;

        if (health == null) health = player.GetComponent<PlayerHealth>();

        if (stamina == null)
        {
            stamina = player.GetComponent<PlayerStamina>();
            if (stamina != null) stamina.NotEnough += OnNotEnough;
        }
    }

    private void OnNotEnough()
    {
        flashUntil = Time.unscaledTime + flashTime;
    }

    private void Update()
    {
        if (health == null || stamina == null)
            FindPlayer();

        // ---- health
        if (health != null && health.MaxHealth > 0)
        {
            float target = Mathf.Clamp01(health.CurrentHealth / (float)health.MaxHealth);
            float shown = Mathf.MoveTowards(healthBar.shownValue, target, healthFillSpeed * Time.deltaTime);
            Step(healthBar, target, shown);

            if (healthBar.fillImage != null)
            {
                Color c = healthBar.color;

                if (target <= lowHealthThreshold && target > 0f)
                    c = Color.Lerp(c, new Color(0.92f, 0.22f, 0.16f, 1f), (Mathf.Sin(Time.time * 6f) + 1f) * 0.25f);

                healthBar.fillImage.color = c;
            }
        }

        // ---- stamina
        if (stamina != null)
        {
            float target = stamina.Normalized;
            Step(staminaBar, target, target);

            if (staminaBar.fillImage != null)
            {
                bool flashing = Time.unscaledTime < flashUntil && Mathf.Repeat(Time.unscaledTime * 12f, 1f) < 0.5f;
                staminaBar.fillImage.color = flashing ? flashColor : (target < staminaLowThreshold ? staminaLowColor : staminaBar.color);
            }
        }
    }

    private void Step(Bar bar, float target, float shown)
    {
        // went down: the trail waits a moment before following
        if (target < bar.shownValue - 0.001f)
            bar.holdUntil = Time.time + trailDelay;

        bar.shownValue = shown;

        if (bar.trailValue < bar.shownValue)
            bar.trailValue = bar.shownValue;
        else if (Time.time >= bar.holdUntil)
            bar.trailValue = Mathf.MoveTowards(bar.trailValue, bar.shownValue, trailSpeed * Time.deltaTime);

        Apply(bar);
    }

    private static void Apply(Bar bar)
    {
        if (bar.fill != null) bar.fill.anchorMax = new Vector2(bar.shownValue, 1f);
        if (bar.trail != null) bar.trail.anchorMax = new Vector2(bar.trailValue, 1f);
    }
}
