using UnityEngine;

// =====================================================================
// TempleRaysController
//
// Waits for the boss to die. Then the lattice cage "wakes up":
//   - light rays shine out of EVERY hole of the lattice (the rays are meshes built by the
//     Tools > Level 1 > Build temple rays + door portal tool)
//   - the lights inside the library fade in, so the holes really light up the hall
//
// It only READS BossHealth.IsDead (the same thing KeyPickup does). No other script is changed.
// =====================================================================

public class TempleRaysController : MonoBehaviour
{
    [SerializeField] private BossHealth boss;

    [Header("What fades in")]
    [SerializeField] private Renderer[] rayRenderers;
    [SerializeField] private Light[] lights;
    [SerializeField] private float[] lightTargetIntensity;

    [Header("Look")]
    [SerializeField] private float fadeInSeconds = 3.5f;
    [Tooltip("How bright the rays are (1 = normal).")]
    [SerializeField] private float rayStrength = 1f;
    [Tooltip("How much the rays shimmer.")]
    [SerializeField] private float shimmer = 0.12f;

    private static readonly int TintId = Shader.PropertyToID("_TintColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    private MaterialPropertyBlock block;
    private bool sawBoss;
    private bool revealed;
    private float revealTime;


    private void Awake()
    {
        block = new MaterialPropertyBlock();

        SetPreview(0f);
    }

    private void Update()
    {
        if (!revealed)
        {
            if (boss != null)
            {
                sawBoss = true;

                if (boss.IsDead)
                    Reveal();
            }
            else if (sawBoss)
            {
                // the boss object was destroyed after dying
                Reveal();
            }

            return;
        }

        float k = Mathf.Clamp01((Time.time - revealTime) / Mathf.Max(0.1f, fadeInSeconds));

        k = k * k * (3f - 2f * k);

        float noise = Mathf.PerlinNoise(Time.time * 1.3f, 0.37f) - 0.5f;

        ApplyIntensity(k * (1f + shimmer * 2f * noise));
    }


    public void Reveal()
    {
        if (revealed)
            return;

        revealed = true;

        revealTime = Time.time;
    }


    /// Shows the effect at a fixed brightness without playing the game (0 = off, 1 = full).
    /// Used by the builder tool to take preview pictures.
    public void SetPreview(float value)
    {
        if (block == null)
            block = new MaterialPropertyBlock();

        ApplyIntensity(value);
    }


    private void ApplyIntensity(float value)
    {
        bool on = value > 0.001f;

        if (rayRenderers != null)
        {
            foreach (Renderer r in rayRenderers)
            {
                if (r == null)
                    continue;

                r.enabled = on;

                if (!on)
                    continue;

                r.GetPropertyBlock(block);

                float a = 0.5f * value * rayStrength;

                block.SetColor(TintId, new Color(0.5f, 0.5f, 0.5f, a));
                block.SetColor(ColorId, new Color(0.5f, 0.5f, 0.5f, a));

                r.SetPropertyBlock(block);
            }
        }

        if (lights != null)
        {
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i] == null)
                    continue;

                lights[i].enabled = on;

                float target = (lightTargetIntensity != null && i < lightTargetIntensity.Length) ? lightTargetIntensity[i] : 2f;

                lights[i].intensity = target * value;
            }
        }
    }
}
