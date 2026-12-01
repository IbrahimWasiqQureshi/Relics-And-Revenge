using System.Collections;
using UnityEngine;
using UnityEngine.Events;

// =====================================================================
// BrickSymbolPuzzle  =  Trial of Mind
//
// A wall with 5 symbol bricks. All symbols are dark.
//
//   1. When the player walks up, the Ancient Voice speaks and the symbols glow ONE BY ONE in a secret order.
//   2. The player walks next to a brick, sees "Press G to push", and pushes the bricks in that order.
//   3. A right push: the brick sinks in and its symbol glows on the brick and on the wall.
//   4. A wrong push: ALL bricks pop out, everything goes dark, and the wall shows a NEW, DIFFERENT order.
//   5. All 5 right: every symbol glows, the Ancient Voice speaks, and "On Solved" is called.
//
// Works with Player 1 and Player 2 (it looks for the object tagged "Player").
// =====================================================================

public class BrickSymbolPuzzle : MonoBehaviour
{
    private enum Phase { Waiting, Showing, Playing, Failing, Solved }

    [Header("The 5 bricks, left to right")]
    [SerializeField] private PuzzleBrick[] bricks;

    [Header("Interaction")]
    [SerializeField] private KeyCode pushKey = KeyCode.G;
    [Tooltip("How close (metres) the player must stand to a brick to push it.")]
    [SerializeField] private float pushRange = 1.9f;
    [Tooltip("When the player comes this close (along the floor) to the wall OR to any of the bricks, the puzzle begins.")]
    [SerializeField] private float startRange = 7f;

    [Header("Timing (seconds)")]
    [SerializeField] private float showStepSeconds = 0.9f;
    [SerializeField] private float showGapSeconds = 0.35f;
    [SerializeField] private float failPauseSeconds = 1.8f;

    [Header("Ancient Voice")]
    [SerializeField] private string startLine = "Remember the order in which the symbols awaken...";
    [SerializeField] private string wrongLine = "The past rejects you. Watch again...";
    [SerializeField] private string solvedLine = "Wisdom opens the path that strength never can.";

    [Header("When the trial is solved")]
    [SerializeField] private UnityEvent onSolved;

    private static readonly Color Gold = new Color(1f, 0.78f, 0.35f);
    private static readonly Color Red = new Color(1f, 0.15f, 0.1f);
    private static readonly Color White = new Color(1f, 0.95f, 0.8f);

    private Phase phase = Phase.Waiting;
    private int[] order;
    private int[] lastOrder;
    private bool[] pushed;
    private int progress;
    private Transform player;
    private AudioSource audioSource;
    private AudioClip[] notes;
    private AudioClip buzz;
    private AudioClip rumble;
    private AudioClip pushThud;

    public bool IsSolved { get { return phase == Phase.Solved; } }

    private void Awake()
    {
        pushed = new bool[bricks != null ? bricks.Length : 0];

        audioSource = GetComponent<AudioSource>();

        if (audioSource == null)
            audioSource = gameObject.AddComponent<AudioSource>();

        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 1f;
        audioSource.maxDistance = 30f;
        audioSource.rolloffMode = AudioRolloffMode.Linear;

        // five notes (a pentatonic scale), a buzz, a stone thud and a rumble - made in code
        float[] freq = new float[] { 261.6f, 329.6f, 392.0f, 493.9f, 587.3f };

        notes = new AudioClip[freq.Length];

        for (int i = 0; i < freq.Length; i++)
            notes[i] = Tone("note" + i, freq[i], 1.1f, 3.2f);

        buzz = Noise("buzz", 0.55f, 85f, 0.9f);
        rumble = Noise("rumble", 2.2f, 45f, 0.5f);
        pushThud = Noise("thud", 0.25f, 60f, 8f);
    }

    private void Update()
    {
        if (bricks == null || bricks.Length == 0 || phase == Phase.Solved)
            return;

        if (player == null || !player.gameObject.activeInHierarchy)
        {
            GameObject found = GameObject.FindWithTag("Player");

            player = found != null ? found.transform : null;

            if (player == null)
                return;
        }

        if (phase == Phase.Waiting)
        {
            if (PlayerInStartRange())
                BeginRound(true);

            return;
        }

        if (phase != Phase.Playing)
            return;

        // (the player must be on the front side of each brick: checked per brick below)

        int best = -1;
        float bestDistance = pushRange;

        for (int i = 0; i < bricks.Length; i++)
        {
            if (pushed[i])
                continue;

            // each brick can be on its own wall: the player must stand on the front side of THAT brick
            if (Vector3.Dot(player.position - bricks[i].transform.position, bricks[i].transform.forward) <= 0f)
                continue;

            Vector3 a = player.position;
            Vector3 b = bricks[i].InteractPoint;

            a.y = 0f;
            b.y = 0f;

            float d = Vector3.Distance(a, b);

            if (d < bestDistance)
            {
                best = i;
                bestDistance = d;
            }
        }

        if (best < 0)
            return;

        GamePrompt.Show("Press " + pushKey + " to push");

        if (GameInput.Down(pushKey, Act.Interact))
            Push(best);
    }


    // ---------------------------------------------------------------
    // PUSHING
    // ---------------------------------------------------------------

    /// Pushes brick number "index" (0 = leftmost). Called by the G key, also usable from other scripts or tests.
    public void Push(int index)
    {
        if (phase != Phase.Playing || index < 0 || index >= bricks.Length || pushed[index])
            return;

        if (index == order[progress])
        {
            pushed[index] = true;

            progress++;

            bricks[index].PushIn();
            bricks[index].SetGlow(1f, Gold);

            Play(pushThud, 0.8f);
            Play(notes[index % notes.Length], 0.9f);

            if (progress >= bricks.Length)
                StartCoroutine(Solve());
        }
        else
        {
            StartCoroutine(Fail());
        }
    }


    // ---------------------------------------------------------------
    // THE ROUNDS
    // ---------------------------------------------------------------

    private void BeginRound(bool first)
    {
        order = NewOrder();

        for (int i = 0; i < pushed.Length; i++)
            pushed[i] = false;

        progress = 0;

        phase = Phase.Showing;

        StartCoroutine(ShowOrder(first));
    }

    private IEnumerator ShowOrder(bool first)
    {
        if (first)
            AncientVoice.Say(startLine, 5f);

        yield return new WaitForSeconds(first ? 2.4f : 0.6f);

        for (int step = 0; step < order.Length; step++)
        {
            PuzzleBrick brick = bricks[order[step]];

            brick.SetGlow(1f, Gold);

            Play(notes[order[step] % notes.Length], 1f);

            yield return new WaitForSeconds(showStepSeconds);

            brick.SetDark();

            yield return new WaitForSeconds(showGapSeconds);
        }

        phase = Phase.Playing;
    }

    private IEnumerator Fail()
    {
        phase = Phase.Failing;

        Play(buzz, 1f);

        foreach (PuzzleBrick brick in bricks)
            brick.SnapGlow(1f, Red);

        AncientVoice.Say(wrongLine, 4f);

        yield return new WaitForSeconds(0.45f);

        // everything comes out
        foreach (PuzzleBrick brick in bricks)
        {
            brick.SetDark();
            brick.PopOut();
        }

        Play(pushThud, 1f);

        yield return new WaitForSeconds(0.5f);

        foreach (PuzzleBrick brick in bricks)
            brick.ResetPosition();

        yield return new WaitForSeconds(failPauseSeconds);

        BeginRound(false);
    }

    private IEnumerator Solve()
    {
        phase = Phase.Solved;

        yield return new WaitForSeconds(0.6f);

        foreach (PuzzleBrick brick in bricks)
            brick.SetGlow(1f, White);

        Play(rumble, 1f);

        AncientVoice.Say(solvedLine, 6f);

        yield return new WaitForSeconds(2.5f);

        if (onSolved != null)
            onSolved.Invoke();
    }

    /// a random order that is different from the one before
    private int[] NewOrder()
    {
        int count = bricks.Length;

        int[] result = new int[count];

        for (int attempt = 0; attempt < 50; attempt++)
        {
            for (int i = 0; i < count; i++)
                result[i] = i;

            for (int i = count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);

                int swap = result[i];
                result[i] = result[j];
                result[j] = swap;
            }

            if (lastOrder == null || !SameOrder(result, lastOrder))
                break;
        }

        lastOrder = (int[])result.Clone();

        return result;
    }

    private static bool SameOrder(int[] a, int[] b)
    {
        for (int i = 0; i < a.Length; i++)
        {
            if (a[i] != b[i])
                return false;
        }

        return true;
    }

    /// Starts the trial right away (e.g. at the end of a cutscene / dialogue).
    [ContextMenu("Begin trial now")]
    public void BeginTrial()
    {
        if (Application.isPlaying && phase == Phase.Waiting && bricks != null && bricks.Length > 0)
            BeginRound(true);
    }

    // close to the wall, or to any brick (the bricks are spread over several rooms)
    private bool PlayerInStartRange()
    {
        if (FlatDistance(player.position, transform.position) <= startRange)
            return true;

        foreach (PuzzleBrick brick in bricks)
        {
            if (brick != null && FlatDistance(player.position, brick.transform.position) <= startRange)
                return true;
        }

        return false;
    }

    private static float FlatDistance(Vector3 a, Vector3 b)
    {
        a.y = 0f;
        b.y = 0f;

        return Vector3.Distance(a, b);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.8f, 0.2f, 0.6f);
        Gizmos.DrawWireSphere(new Vector3(transform.position.x, 0f, transform.position.z), startRange);

        if (bricks == null)
            return;

        foreach (PuzzleBrick brick in bricks)
        {
            if (brick != null)
                Gizmos.DrawWireSphere(brick.transform.position, startRange);
        }
    }

    [ContextMenu("Solve now (test)")]
    private void SolveNow()
    {
        if (Application.isPlaying && phase != Phase.Solved)
        {
            for (int i = 0; i < bricks.Length; i++)
            {
                pushed[i] = true;
                bricks[i].PushIn();
            }

            StartCoroutine(Solve());
        }
    }


    // ---------------------------------------------------------------
    // SOUNDS (generated, no audio files needed)
    // ---------------------------------------------------------------

    private void Play(AudioClip clip, float volume)
    {
        if (audioSource != null && clip != null)
            audioSource.PlayOneShot(clip, volume);
    }

    private static AudioClip Tone(string clipName, float frequency, float seconds, float decay)
    {
        int rate = 44100;
        int length = (int)(seconds * rate);

        float[] data = new float[length];

        for (int i = 0; i < length; i++)
        {
            float t = i / (float)rate;

            float envelope = Mathf.Exp(-decay * t) * Mathf.Clamp01(t * 200f);

            data[i] = (Mathf.Sin(2f * Mathf.PI * frequency * t) * 0.6f
                     + Mathf.Sin(4f * Mathf.PI * frequency * t) * 0.2f
                     + Mathf.Sin(6f * Mathf.PI * frequency * t) * 0.08f) * envelope * 0.6f;
        }

        AudioClip clip = AudioClip.Create(clipName, length, 1, rate, false);

        clip.SetData(data, 0);

        return clip;
    }

    private static AudioClip Noise(string clipName, float seconds, float frequency, float decay)
    {
        int rate = 44100;
        int length = (int)(seconds * rate);

        float[] data = new float[length];

        System.Random random = new System.Random(clipName.GetHashCode());

        for (int i = 0; i < length; i++)
        {
            float t = i / (float)rate;

            float envelope = Mathf.Exp(-decay * t) * Mathf.Clamp01(t * 100f);

            float saw = ((t * frequency) % 1f) * 2f - 1f;

            float grit = (float)(random.NextDouble() * 2.0 - 1.0);

            data[i] = (saw * 0.6f + grit * 0.4f) * envelope * 0.5f;
        }

        AudioClip clip = AudioClip.Create(clipName, length, 1, rate, false);

        clip.SetData(data, 0);

        return clip;
    }
}
