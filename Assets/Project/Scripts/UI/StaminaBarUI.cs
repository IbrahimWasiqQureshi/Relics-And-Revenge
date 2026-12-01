using UnityEngine;
using UnityEngine.UI;

// =====================================================================
// StaminaBarUI  =  the stamina bar under the player's health bar
//
//   Fill    the current stamina (moves instantly)
//   Trail   a lighter piece that catches up a moment later, so you see
//           how much an action just cost (like souls games)
//   Flash   the bar blinks when you try something without stamina
//
// Finds the player's PlayerStamina by itself (tag "Player").
// =====================================================================

public class StaminaBarUI : MonoBehaviour
{
    [SerializeField] private PlayerStamina stamina;

    [Header("Parts")]
    [Tooltip("The fill (a Slider works too: leave Fill empty and set Slider).")]
    [SerializeField] private Slider slider;
    [Tooltip("RectTransform stretched over the bar; its right edge follows the trail.")]
    [SerializeField] private RectTransform trail;
    [SerializeField] private Image fillImage;
    [SerializeField] private Image trailImage;

    [Header("Look")]
    [SerializeField] private Color fillColor = new Color(0.86f, 0.70f, 0.22f, 1f);
    [SerializeField] private Color lowColor = new Color(0.86f, 0.42f, 0.16f, 1f);
    [Tooltip("Below this (0-1) the fill turns to Low Color.")]
    [SerializeField] private float lowThreshold = 0.25f;
    [SerializeField] private Color trailColor = new Color(1f, 0.93f, 0.70f, 0.85f);
    [SerializeField] private Color flashColor = new Color(1f, 0.25f, 0.18f, 1f);

    [Header("Timing")]
    [SerializeField] private float trailDelay = 0.45f;
    [SerializeField] private float trailSpeed = 0.9f;
    [SerializeField] private float flashTime = 0.35f;

    private float shown = 1f;
    private float trailValue = 1f;
    private float trailHoldUntil;
    private float flashUntil;

    private void Start()
    {
        FindStamina();

        if (trailImage != null)
            trailImage.color = trailColor;
    }

    private void OnDestroy()
    {
        if (stamina != null)
            stamina.NotEnough -= OnNotEnough;
    }

    private void FindStamina()
    {
        if (stamina == null)
        {
            GameObject player = GameObject.FindWithTag("Player");
            if (player != null) stamina = player.GetComponent<PlayerStamina>();
        }

        if (stamina != null)
        {
            stamina.NotEnough -= OnNotEnough;
            stamina.NotEnough += OnNotEnough;
            shown = trailValue = stamina.Normalized;
        }
    }

    private void OnNotEnough()
    {
        flashUntil = Time.unscaledTime + flashTime;
    }

    private void Update()
    {
        if (stamina == null)
        {
            FindStamina();
            if (stamina == null) return;
        }

        float target = stamina.Normalized;

        // spent stamina: the trail waits, then slides down
        if (target < shown - 0.001f)
            trailHoldUntil = Time.time + trailDelay;

        shown = target;

        if (trailValue < shown)
            trailValue = shown;
        else if (Time.time >= trailHoldUntil)
            trailValue = Mathf.MoveTowards(trailValue, shown, trailSpeed * Time.deltaTime);

        if (slider != null)
        {
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = shown;
        }

        if (trail != null)
            trail.anchorMax = new Vector2(trailValue, trail.anchorMax.y);

        if (fillImage != null)
        {
            Color baseColor = shown < lowThreshold ? lowColor : fillColor;
            bool flashing = Time.unscaledTime < flashUntil && Mathf.Repeat(Time.unscaledTime * 12f, 1f) < 0.5f;
            fillImage.color = flashing ? flashColor : baseColor;

            // empty bar flashes its background piece instead
            if (flashing && shown <= 0.01f && trailImage != null)
                trailImage.color = flashColor;
            else if (trailImage != null)
                trailImage.color = trailColor;
        }
    }
}
