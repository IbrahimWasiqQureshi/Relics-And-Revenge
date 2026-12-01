using UnityEngine;

// =====================================================================
// RelicCrystal  =  a relic crystal that floats, slowly turns and softly pulses
// (put it on the crystal object; the halo and light are optional extras)
// =====================================================================

public class RelicCrystal : MonoBehaviour
{
    [SerializeField] private float bobHeight = 0.12f;
    [SerializeField] private float bobSpeed = 1.1f;
    [SerializeField] private float spinDegreesPerSecond = 28f;

    [Header("Soft pulse (optional)")]
    [SerializeField] private Light glowLight;
    [SerializeField] private float lightBase = 1.6f;
    [SerializeField] private float lightPulse = 0.5f;

    private Vector3 basePosition;
    private float phase;

    private void Awake()
    {
        basePosition = transform.localPosition;

        phase = Random.value * 6.28f;
    }

    private void Update()
    {
        float t = Time.time * bobSpeed + phase;

        transform.localPosition = basePosition + Vector3.up * Mathf.Sin(t) * bobHeight;

        transform.Rotate(0f, spinDegreesPerSecond * Time.deltaTime, 0f, Space.World);

        if (glowLight != null)
            glowLight.intensity = lightBase + Mathf.Sin(t * 1.7f) * lightPulse;
    }
}
