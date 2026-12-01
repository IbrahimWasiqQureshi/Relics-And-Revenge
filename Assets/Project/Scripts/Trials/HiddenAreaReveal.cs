using System.Collections;
using UnityEngine;

// =====================================================================
// HiddenAreaReveal  =  the hidden bridge, Time Gate and relics appear after the trials
//
// Each trial calls CompleteTrial() when it is finished (Trial of Mind: its "On Solved" event;
// Trial of Courage: when the Temple Guardian dies). When all required trials are done:
//   - the Ancient Voice speaks,
//   - the wall piece(s) that close the doorway SINK into the floor,
//   - the hidden area (bridge, platform, Time Gate, relics) becomes visible.
//
// Right-click the component > "Reveal now (test)" to see it without doing the trials.
// =====================================================================

public class HiddenAreaReveal : MonoBehaviour
{
    [Header("What appears")]
    [Tooltip("The whole hidden area. Keep it switched OFF in the scene: it is switched on during the reveal.")]
    [SerializeField] private GameObject hiddenArea;

    [Header("What opens the way (they sink into the floor)")]
    [SerializeField] private Transform[] sinkingPieces;
    [SerializeField] private float sinkDistance = 4.2f;
    [SerializeField] private float sinkSeconds = 4f;

    [Header("Trials")]
    [Tooltip("How many trials must be completed: 2 = Trial of Mind and Trial of Courage.")]
    [SerializeField] private int trialsRequired = 2;

    [SerializeField] private string revealLine = "The path to the Time Gate has opened...";

    private int completed;
    private bool revealed;

    public bool IsRevealed { get { return revealed; } }

    /// Call this when a trial is finished.
    public void CompleteTrial()
    {
        completed++;

        if (!revealed && completed >= trialsRequired)
            Reveal();
    }

    [ContextMenu("Reveal now (test)")]
    public void Reveal()
    {
        if (revealed)
            return;

        revealed = true;

        StartCoroutine(RevealRoutine());
    }

    private IEnumerator RevealRoutine()
    {
        AncientVoice.Say(revealLine, 5f);

        // the hidden area is behind the closed wall, so it can be switched on right away
        if (hiddenArea != null)
            hiddenArea.SetActive(true);

        AudioSource source = gameObject.GetComponent<AudioSource>();

        if (source == null)
        {
            source = gameObject.AddComponent<AudioSource>();

            source.spatialBlend = 1f;
            source.maxDistance = 40f;
            source.rolloffMode = AudioRolloffMode.Linear;
        }

        source.PlayOneShot(MakeRumble(sinkSeconds + 0.5f), 1f);

        Vector3[] start = new Vector3[sinkingPieces.Length];

        for (int i = 0; i < start.Length; i++)
            start[i] = sinkingPieces[i] != null ? sinkingPieces[i].position : Vector3.zero;

        float t = 0f;

        while (t < 1f)
        {
            t += Time.deltaTime / Mathf.Max(0.1f, sinkSeconds);

            float eased = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));

            for (int i = 0; i < sinkingPieces.Length; i++)
            {
                if (sinkingPieces[i] == null)
                    continue;

                // a little shaking while the stone grinds down
                Vector3 shake = new Vector3(Mathf.Sin(Time.time * 60f + i) * 0.015f, 0f, Mathf.Cos(Time.time * 53f + i) * 0.015f) * (1f - eased);

                sinkingPieces[i].position = start[i] + Vector3.down * sinkDistance * eased + shake;
            }

            yield return null;
        }

        // fully down: switch the pieces off so they do not hang under the bridge
        foreach (Transform piece in sinkingPieces)
        {
            if (piece != null)
                piece.gameObject.SetActive(false);
        }
    }

    private static AudioClip MakeRumble(float seconds)
    {
        int rate = 44100;
        int length = (int)(seconds * rate);

        float[] data = new float[length];

        System.Random random = new System.Random(7);

        float low = 0f;

        for (int i = 0; i < length; i++)
        {
            float t = i / (float)rate;

            float envelope = Mathf.Clamp01(t * 2f) * Mathf.Clamp01((seconds - t) * 2f);

            float noise = (float)(random.NextDouble() * 2.0 - 1.0);

            low += (noise - low) * 0.02f;

            data[i] = low * 6f * envelope;
        }

        AudioClip clip = AudioClip.Create("rumble", length, 1, rate, false);

        clip.SetData(data, 0);

        return clip;
    }
}
