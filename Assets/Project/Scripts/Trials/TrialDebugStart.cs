using System.Collections;
using UnityEngine;

// =====================================================================
// TrialDebugStart  =  choose which trial you start at (for testing)
//
//   Trial Of Mind     -> normal game: play the puzzle, then the prison
//                        wall opens and Trial of Courage begins.
//   Trial Of Courage  -> skips the puzzle: Trial of Mind counts as done,
//                        the player is moved to "Courage Player Start",
//                        the prison wall opens and the Mutant fight begins.
//
// Set it back to "Trial Of Mind" (or switch this component off) for the
// real game.
// =====================================================================

public class TrialDebugStart : MonoBehaviour
{
    public enum TrialToPlay { TrialOfMind, TrialOfCourage }

    [Header("Which trial do I start at?")]
    [SerializeField] private TrialToPlay startAt = TrialToPlay.TrialOfMind;

    [Header("Trial of Courage start options")]
    [Tooltip("Where the player is placed when starting at Trial of Courage (optional).")]
    [SerializeField] private Transform couragePlayerStart;

    [Tooltip("ON = the prison wall drops instantly. OFF = you see the full wall animation.")]
    [SerializeField] private bool openWallInstantly = false;

    [Tooltip("Counts Trial of Mind as done (so the Time Gate path still opens after the Mutant).")]
    [SerializeField] private bool countTrialOfMindAsDone = true;

    [Header("References")]
    [SerializeField] private BrickSymbolPuzzle trialOfMind;
    [SerializeField] private MutantPrisonWall prisonWall;
    [SerializeField] private TrialOfCourage trialOfCourage;
    [SerializeField] private HiddenAreaReveal hiddenArea;

    private IEnumerator Start()
    {
        if (startAt == TrialToPlay.TrialOfMind)
            yield break;

        // let every other script finish its own Start first
        yield return null;

        Debug.Log("TrialDebugStart: starting at " + startAt);

        if (trialOfMind != null)
            trialOfMind.enabled = false;

        if (countTrialOfMindAsDone && hiddenArea != null)
            hiddenArea.CompleteTrial();

        MovePlayer();

        if (prisonWall != null)
        {
            // the wall's "On Opened" event starts the Trial of Courage
            if (openWallInstantly)
                prisonWall.OpenInstant();
            else
                prisonWall.Open();
        }
        else if (trialOfCourage != null)
        {
            trialOfCourage.BeginTrial();
        }
    }

    private void MovePlayer()
    {
        if (couragePlayerStart == null)
            return;

        GameObject player = GameObject.FindWithTag("Player");

        if (player == null)
            return;

        CharacterController cc = player.GetComponent<CharacterController>();

        if (cc != null)
            cc.enabled = false;

        player.transform.SetPositionAndRotation(
            couragePlayerStart.position,
            Quaternion.Euler(0f, couragePlayerStart.eulerAngles.y, 0f));

        if (cc != null)
            cc.enabled = true;

        Physics.SyncTransforms();
    }
}
