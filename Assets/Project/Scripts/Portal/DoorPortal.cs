using System.Reflection;
using UnityEngine;

// =====================================================================
// DoorPortal  (sits on the portal trigger in the doorway)
//
// 1) Waits until your DoorLock has opened the door (it reads the private "opened" flag of DoorLock,
//    DoorLock itself is not changed).
// 2) Then a portal of light fades in: a white doorway, a halo and rays fanning out into the hall.
// 3) When the Player walks into the light, SceneTransition loads the target scene and puts the
//    Player on the spawn object there.
// =====================================================================

[RequireComponent(typeof(BoxCollider))]
public class DoorPortal : MonoBehaviour
{
    [Header("Door")]
    [SerializeField] private DoorLock door;

    [Header("Portal visuals (all hidden until the door opens)")]
    [SerializeField] private Renderer coreRenderer;
    [SerializeField] private Renderer[] glowRenderers;
    [SerializeField] private Light[] lights;
    [SerializeField] private float[] lightTargetIntensity;

    [Header("Where the light leads")]
    [SerializeField] private string targetScene = "Demo Red";
    [Tooltip("The object in the target scene where the Player appears (for Demo Red: the Cube).")]
    [SerializeField] private string spawnObjectName = "Cube";

    [Tooltip("If the spawn object is not found in the target scene (for example it was never saved there), the Player is put here instead.")]
    [SerializeField] private bool useFallbackSpawn = true;
    [SerializeField] private Vector3 fallbackSpawnPosition = new Vector3(-21.63f, -9.26f, -27.45f);
    [SerializeField] private float fallbackSpawnYaw = 0f;

    [Header("Look")]
    [SerializeField] private float fadeInSeconds = 1.6f;
    [SerializeField] private float coreStrength = 3f;
    [SerializeField] private float glowStrength = 1f;
    [SerializeField] private float pulse = 0.1f;

    private static readonly int TintId = Shader.PropertyToID("_TintColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    private FieldInfo openedField;
    private MaterialPropertyBlock block;
    private bool active;
    private bool triggered;
    private float startTime;
    private float progress;


    private void Awake()
    {
        block = new MaterialPropertyBlock();

        if (door != null)
            openedField = typeof(DoorLock).GetField("opened", BindingFlags.Instance | BindingFlags.NonPublic);

        GetComponent<BoxCollider>().isTrigger = true;

        SetPreview(0f);
    }

    private void Update()
    {
        if (!active)
        {
            if (DoorIsOpen())
            {
                active = true;

                startTime = Time.time;
            }

            return;
        }

        float k = Mathf.Clamp01((Time.time - startTime) / Mathf.Max(0.1f, fadeInSeconds));

        k = k * k * (3f - 2f * k);

        progress = k;

        float wobble = 1f + pulse * 2f * (Mathf.PerlinNoise(Time.time * 2.1f, 0.71f) - 0.5f);

        ApplyIntensity(k * wobble);
    }


    private bool DoorIsOpen()
    {
        if (door == null)
            return false;

        if (openedField != null)
            return (bool)openedField.GetValue(door);

        return false;
    }


[Tooltip("Quest Journal event sent when the player goes through this portal.")]
    [SerializeField] private string questEvent = "enter_portal";

    
private void OnTriggerEnter(Collider other)
    {
        TryEnter(other);
    }

// If the Player is already inside the light when the portal becomes ready (it walked in while the
    // portal was still fading in), OnTriggerEnter would never fire again. Staying inside counts too.
    private void OnTriggerStay(Collider other)
    {
        TryEnter(other);
    }

    private void TryEnter(Collider other)
    {
        if (!active || triggered || progress < 0.35f)
            return;

        // the Player (or any part of it) is in the light
        if (!other.CompareTag("Player") && !other.transform.root.CompareTag("Player"))
            return;

        triggered = true;

        // quest journal: leaving through the portal (completes e.g. Chapter I)
        Chapters.Notify(questEvent);

        if (useFallbackSpawn)
            SceneTransition.GoTo(targetScene, spawnObjectName, fallbackSpawnPosition, fallbackSpawnYaw);
        else
            SceneTransition.GoTo(targetScene, spawnObjectName);
    }



    /// Shows the portal at a fixed brightness without playing the game (0 = off, 1 = full).
    public void SetPreview(float value)
    {
        if (block == null)
            block = new MaterialPropertyBlock();

        ApplyIntensity(value);
    }


    private void ApplyIntensity(float value)
    {
        bool on = value > 0.001f;

        if (coreRenderer != null)
        {
            coreRenderer.enabled = on;

            if (on)
                Tint(coreRenderer, 0.5f * value * coreStrength);
        }

        if (glowRenderers != null)
        {
            foreach (Renderer r in glowRenderers)
            {
                if (r == null)
                    continue;

                r.enabled = on;

                if (on)
                    Tint(r, 0.5f * value * glowStrength);
            }
        }

        if (lights != null)
        {
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i] == null)
                    continue;

                lights[i].enabled = on;

                float target = (lightTargetIntensity != null && i < lightTargetIntensity.Length) ? lightTargetIntensity[i] : 4f;

                lights[i].intensity = target * value;
            }
        }
    }


    private void Tint(Renderer r, float alpha)
    {
        r.GetPropertyBlock(block);

        block.SetColor(TintId, new Color(0.5f, 0.5f, 0.5f, alpha));
        block.SetColor(ColorId, new Color(0.5f, 0.5f, 0.5f, alpha));

        r.SetPropertyBlock(block);
    }
}
