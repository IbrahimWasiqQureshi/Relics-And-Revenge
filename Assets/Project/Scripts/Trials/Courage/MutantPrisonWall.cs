using System.Collections;
using UnityEngine;
using UnityEngine.Events;

// =====================================================================
// MutantPrisonWall  =  the wall that keeps the Mutant locked in its cell
//
// Call Open() (e.g. from Trial of Mind's "On Solved" event, or from the
// end of a cutscene) and the wall grinds down into the floor with shaking,
// dust and a rumble. When it is fully down, "On Opened" is called -
// hook the Trial of Courage (or a cutscene / dialogue) to it.
//
// This script only controls the wall. It does not know about trials,
// so you can put any dialogue or cutscene before or after it.
//
// Right-click the component header > "Open now (test)".
// =====================================================================

public class MutantPrisonWall : MonoBehaviour
{
    [Header("The wall that sinks")]
    [Tooltip("The wall object. Leave empty to use this object.")]
    [SerializeField] private Transform wall;

    [Tooltip("Other pieces that sink together with the wall (e.g. the railing in front of it).")]
    [SerializeField] private Transform[] alsoSink;

    [Tooltip("How far down the wall sinks (metres). A bit more than its height.")]
    [SerializeField] private float sinkDistance = 3.9f;

    [Tooltip("How long the wall takes to go down (seconds).")]
    [SerializeField] private float sinkSeconds = 3.5f;

    [Tooltip("Pause before the wall starts moving (seconds) - the rumble starts first.")]
    [SerializeField] private float startDelay = 0.6f;

    [Tooltip("How much the wall trembles while it sinks (metres).")]
    [SerializeField] private float shakeAmount = 0.03f;

    [Header("Effects")]
    [Tooltip("Dust effect spawned along the bottom of the wall (optional).")]
    [SerializeField] private GameObject dustEffect;

    [Tooltip("How many dust puffs along the wall.")]
    [SerializeField] private int dustPuffs = 3;

    [Tooltip("Size of each dust puff (1 = prefab size).")]
    [SerializeField] private float dustScale = 0.6f;

    [Tooltip("Camera shake strength while the wall moves.")]
    [SerializeField] private float cameraShakePower = 0.6f;

    [Tooltip("Stone grinding sound while the wall sinks (optional).")]
    [SerializeField] private AudioClip rumbleSound;

    [Header("Ancient Voice (leave empty for none)")]
    [SerializeField] private string openLine = "Something stirs behind the stone...";

    [Header("Events")]
    [Tooltip("Called the moment the wall starts to open.")]
    [SerializeField] private UnityEvent onOpenStarted;

    [Tooltip("Called when the wall is fully down. Hook Trial of Courage / a cutscene here.")]
    [SerializeField] private UnityEvent onOpened;

    private bool opening;
    private bool opened;
    private Vector3 closedPosition;
    private Vector3[] extraClosed;

    public bool IsOpen { get { return opened; } }
    public bool IsOpening { get { return opening; } }

    private void Awake()
    {
        if (wall == null)
            wall = transform;

        closedPosition = wall.position;

        extraClosed = new Vector3[alsoSink != null ? alsoSink.Length : 0];

        for (int i = 0; i < extraClosed.Length; i++)
            extraClosed[i] = alsoSink[i] != null ? alsoSink[i].position : Vector3.zero;
    }

    private void MoveAll(float eased, Vector3 shake)
    {
        wall.position = closedPosition + Vector3.down * sinkDistance * eased + shake;

        for (int i = 0; i < extraClosed.Length; i++)
        {
            if (alsoSink[i] != null)
                alsoSink[i].position = extraClosed[i] + Vector3.down * sinkDistance * eased + shake;
        }
    }

    private void HideAll()
    {
        wall.gameObject.SetActive(false);

        if (alsoSink == null)
            return;

        foreach (Transform t in alsoSink)
        {
            if (t != null)
                t.gameObject.SetActive(false);
        }
    }

    /// Opens the wall with the full animation.
    [ContextMenu("Open now (test)")]
    public void Open()
    {
        if (!Application.isPlaying || opening || opened)
            return;

        StartCoroutine(OpenRoutine());
    }

    /// Opens the wall instantly (no animation). Still calls the events.
    public void OpenInstant()
    {
        if (opened)
            return;

        StopAllCoroutines();

        opening = false;
        opened = true;

        if (onOpenStarted != null)
            onOpenStarted.Invoke();

        MoveAll(1f, Vector3.zero);
        HideAll();

        if (onOpened != null)
            onOpened.Invoke();
    }

    private IEnumerator OpenRoutine()
    {
        opening = true;

        if (onOpenStarted != null)
            onOpenStarted.Invoke();

        if (!string.IsNullOrEmpty(openLine))
            AncientVoice.Say(openLine, 4f);

        AudioSource source = GetComponent<AudioSource>();

        if (source == null)
        {
            source = gameObject.AddComponent<AudioSource>();
            source.spatialBlend = 1f;
            source.maxDistance = 40f;
            source.rolloffMode = AudioRolloffMode.Linear;
        }

        if (rumbleSound != null)
            source.PlayOneShot(rumbleSound, 1f);

        SpawnDust();

        if (CameraShake.Instance != null)
            CameraShake.Instance.Shake(cameraShakePower * 0.5f, startDelay);

        yield return new WaitForSeconds(startDelay);

        if (CameraShake.Instance != null)
            CameraShake.Instance.Shake(cameraShakePower, sinkSeconds);

        float t = 0f;

        while (t < 1f)
        {
            t += Time.deltaTime / Mathf.Max(0.1f, sinkSeconds);

            float eased = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));

            Vector3 shake = new Vector3(
                Mathf.Sin(Time.time * 61f) * shakeAmount,
                0f,
                Mathf.Cos(Time.time * 47f) * shakeAmount) * (1f - eased);

            MoveAll(eased, shake);

            yield return null;
        }

        MoveAll(1f, Vector3.zero);
        HideAll();

        opening = false;
        opened = true;

        if (onOpened != null)
            onOpened.Invoke();
    }

    private void SpawnDust()
    {
        if (dustEffect == null)
            return;

        Renderer r = wall.GetComponentInChildren<Renderer>();
        Bounds b = r != null ? r.bounds : new Bounds(wall.position, Vector3.one * 4f);

        int count = Mathf.Max(1, dustPuffs);

        for (int i = 0; i < count; i++)
        {
            float f = count == 1 ? 0.5f : i / (float)(count - 1);

            Vector3 p = new Vector3(
                Mathf.Lerp(b.min.x, b.max.x, f),
                b.min.y + 0.05f,
                Mathf.Lerp(b.min.z, b.max.z, f));

            MutantBossAI.SpawnScaled(dustEffect, p, startDelay + sinkSeconds + 3f, dustScale);
        }
    }
}
