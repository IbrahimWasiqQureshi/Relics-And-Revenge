using System.Collections;
using UnityEngine;
using UnityEngine.Events;

// =====================================================================
// TrialOfCourage  =  the Mutant mini-boss fight
//
//   BeginTrial()      -> the Mutant wakes up (roar), the boss bar shows,
//                        the fight starts. Call it from the prison wall's
//                        "On Opened" event, or from the end of a cutscene.
//   Mutant dies       -> the Ancient Voice speaks, then "On Trial Completed"
//                        is called (hook the Hidden Area / a cutscene here).
//
// This script only runs the fight. It doesn't open walls or reveal areas
// itself - that is done through the events, so you can put dialogue and
// cutscenes in between.
//
// Right-click the component header > "Begin trial now (test)" /
// "Win trial now (test)".
// =====================================================================

public class TrialOfCourage : MonoBehaviour
{
    [Header("The boss")]
    [SerializeField] private MutantBossAI mutant;

    [Header("Ancient Voice (leave empty for none)")]
    [SerializeField] private string startLine = "Courage is not the absence of fear... Face the beast.";
    [SerializeField] private string winLine = "Your courage is proven. The path awaits.";

    [Tooltip("Seconds between the Mutant dying and 'On Trial Completed'.")]
    [SerializeField] private float completeDelay = 3f;

    [Header("Events")]
    [Tooltip("Called when the fight begins.")]
    [SerializeField] private UnityEvent onTrialStarted;

    [Tooltip("Called when the Mutant is defeated (after the delay). Hook Hidden Area Controller > CompleteTrial here.")]
    [SerializeField] private UnityEvent onTrialCompleted;

    private bool started;
    private bool completed;

    public bool IsStarted { get { return started; } }
    public bool IsCompleted { get { return completed; } }

    private void OnEnable()
    {
        if (mutant != null)
            mutant.Died += OnMutantDied;
    }

    private void OnDisable()
    {
        if (mutant != null)
            mutant.Died -= OnMutantDied;
    }

    [ContextMenu("Begin trial now (test)")]
    public void BeginTrial()
    {
        if (!Application.isPlaying || started)
            return;

        started = true;

        if (!string.IsNullOrEmpty(startLine))
            AncientVoice.Say(startLine, 4.5f);

        if (mutant != null)
            mutant.Awaken();
        else
            Debug.LogWarning("TrialOfCourage: no Mutant assigned.", this);

        if (onTrialStarted != null)
            onTrialStarted.Invoke();
    }

    [ContextMenu("Win trial now (test)")]
    private void WinNow()
    {
        if (!Application.isPlaying)
            return;

        if (!started)
            BeginTrial();

        if (mutant != null)
            mutant.Kill();
    }

    private void OnMutantDied()
    {
        if (completed)
            return;

        completed = true;

        StartCoroutine(CompleteRoutine());
    }

    private IEnumerator CompleteRoutine()
    {
        yield return new WaitForSeconds(completeDelay);

        if (!string.IsNullOrEmpty(winLine))
            AncientVoice.Say(winLine, 5f);

        if (onTrialCompleted != null)
            onTrialCompleted.Invoke();
    }
}
