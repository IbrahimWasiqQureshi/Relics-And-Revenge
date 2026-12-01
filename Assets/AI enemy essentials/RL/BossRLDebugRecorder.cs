using System.Collections.Generic;
using System.Text;
using UnityEngine;

// =====================================================================
// BossRLDebugRecorder  =  a flight recorder for the AI boss.
//
// It records, for every decision of the boss: what the boss saw (distance, what the
// player was doing) and what it chose. It also counts the hits the boss took, blocked and dodged.
// A small panel on screen shows the live values. Summary() explains what happened.
//
// The fight scene builder adds it to the boss. Remove it for the real game.
// =====================================================================

public class BossRLDebugRecorder : MonoBehaviour
{
    [SerializeField] private int maxRecords = 6000;
    [SerializeField] private bool showPanel = true;

    private BossRLAgent agent;
    private BossRL.BossControllerRL controller;
    private BossHealthRL health;

    private readonly List<BossDecision> records = new List<BossDecision>();
    private readonly List<int> states = new List<int>();

    private int hitsTaken;
    private int damageTaken;
    private int blockedHits;
    private int dodgedHits;

    private BossDecision last;
    private int lastState;
    private bool hasLast;


    private void Awake()
    {
        // This object lives on its OWN GameObject, so the recording survives when the boss dies.
        agent = GetComponent<BossRLAgent>();

        if (agent == null)
            agent = FindFirstObjectByType<BossRLAgent>();

        if (agent != null)
        {
            controller = agent.GetComponent<BossRL.BossControllerRL>();
            health = agent.GetComponent<BossHealthRL>();
        }
    }

    private void OnEnable()
    {
        if (agent != null)
            agent.DecisionMade += OnDecision;

        if (health != null)
        {
            health.Damaged += OnDamaged;
            health.Blocked += OnBlocked;
            health.HitDodged += OnDodged;
        }
    }

    private void OnDisable()
    {
        if (agent != null)
            agent.DecisionMade -= OnDecision;

        if (health != null)
        {
            health.Damaged -= OnDamaged;
            health.Blocked -= OnBlocked;
            health.HitDodged -= OnDodged;
        }
    }

    private void OnDecision(BossDecision decision)
    {
        int state = controller != null ? (int)controller.State : -1;

        last = decision;
        lastState = state;
        hasLast = true;

        if (records.Count >= maxRecords)
        {
            records.RemoveAt(0);
            states.RemoveAt(0);
        }

        records.Add(decision);
        states.Add(state);
    }

    private void OnDamaged(int amount)
    {
        hitsTaken++;
        damageTaken += amount;
    }

    private void OnBlocked()
    {
        blockedHits++;
    }

    private void OnDodged()
    {
        dodgedHits++;
    }

    [ContextMenu("Clear recording")]
    public void Clear()
    {
        records.Clear();
        states.Clear();
        hitsTaken = 0;
        damageTaken = 0;
        blockedHits = 0;
        dodgedHits = 0;
    }

    [ContextMenu("Log summary")]
    public void LogSummary()
    {
        Debug.Log(Summary());
    }


    // ---------------------------------------------------------------
    // SUMMARY
    // ---------------------------------------------------------------

    public string Summary()
    {
        StringBuilder sb = new StringBuilder();

        int n = records.Count;

        if (n == 0)
            return "No decisions recorded yet.";

        float seconds = records[n - 1].time - records[0].time;

        sb.AppendLine("DECISIONS: " + n + " over " + seconds.ToString("F1") + " s");
        sb.AppendLine("BOSS EVENTS: hits taken " + hitsTaken + " (" + damageTaken + " damage) | blocked " + blockedHits + " | dodged " + dodgedHits);

        // what state was the boss in when it had to decide?
        int[] stateCount = new int[16];

        for (int i = 0; i < n; i++)
            if (states[i] >= 0 && states[i] < stateCount.Length)
                stateCount[states[i]]++;

        sb.Append("BOSS STATE at decisions: ");

        for (int s = 0; s < stateCount.Length; s++)
            if (stateCount[s] > 0)
                sb.Append(((BossRL.BossState)s).ToString() + " " + Percent(stateCount[s], n) + "  ");

        sb.AppendLine();

        int couldAct = 0;
        int playerAttacking = 0;
        int playerBlocking = 0;
        int[] attackTypes = new int[6];
        int inReach = 0;
        float distanceSum = 0f;

        int actAndUnderAttack = 0;
        int dodgeReadyAndUnder = 0;
        int blockReadyAndUnder = 0;
        int chosenDodge = 0, chosenBlock = 0, chosenSwing = 0, chosenRun = 0, chosenNothing = 0;
        int startedDodge = 0, startedBlock = 0;
        int[] moveChosen = new int[5];

        for (int i = 0; i < n; i++)
        {
            BossDecision d = records[i];

            distanceSum += d.distance;

            if (d.distance <= 2.75f)
                inReach++;

            if (d.couldAct)
                couldAct++;

            if (d.opponentBlocking)
                playerBlocking++;

            if (d.opponentAttackType > 0)
            {
                playerAttacking++;

                if (d.opponentAttackType < attackTypes.Length)
                    attackTypes[d.opponentAttackType]++;
            }

            bool underAttack = d.opponentAttackType > 0 && d.distance <= 5.5f;

            if (d.couldAct && underAttack)
            {
                actAndUnderAttack++;

                if (d.dodgeReadyIn <= 0f)
                    dodgeReadyAndUnder++;

                if (d.blockReadyIn <= 0f)
                    blockReadyAndUnder++;

                if (d.combat == 6 || d.combat == 7)
                    chosenDodge++;
                else if (d.combat == 5)
                    chosenBlock++;
                else if (d.combat >= 1 && d.combat <= 3)
                    chosenSwing++;
                else if (d.combat == 4)
                    chosenRun++;
                else
                    chosenNothing++;

                if (d.started && (d.combat == 6 || d.combat == 7))
                    startedDodge++;

                if (d.started && d.combat == 5)
                    startedBlock++;
            }

            if (d.couldAct && d.move >= 0 && d.move < moveChosen.Length)
                moveChosen[d.move]++;
        }

        sb.AppendLine("PLAYER: attacking in " + Percent(playerAttacking, n) + " of decisions (type1 " + attackTypes[1] + ", type2 " + attackTypes[2] + ", type3 " + attackTypes[3] + ", kick " + attackTypes[4] + ") | blocking " + Percent(playerBlocking, n));
        sb.AppendLine("DISTANCE: average " + (distanceSum / n).ToString("F1") + " m | within sword reach in " + Percent(inReach, n));
        sb.AppendLine("BOSS COULD ACT (free to move/attack/dodge) in " + Percent(couldAct, n) + " of decisions");
        sb.AppendLine("WHEN FREE AND UNDER ATTACK: " + actAndUnderAttack + " decisions | dodge was ready in " + dodgeReadyAndUnder + " | block was ready in " + blockReadyAndUnder);
        sb.AppendLine("   it chose: dodge " + chosenDodge + " (really started " + startedDodge + ") | block " + chosenBlock + " (started " + startedBlock + ") | swing " + chosenSwing + " | run attack " + chosenRun + " | nothing " + chosenNothing);
        sb.AppendLine("MOVES when free: stand " + moveChosen[0] + " | advance " + moveChosen[1] + " | back " + moveChosen[2] + " | strafe L " + moveChosen[3] + " | strafe R " + moveChosen[4]);

        return sb.ToString();
    }

    private static string Percent(int part, int total)
    {
        if (total <= 0)
            return "0%";

        return Mathf.RoundToInt(100f * part / total) + "%";
    }


    // ---------------------------------------------------------------
    // PANEL
    // ---------------------------------------------------------------

    private void OnGUI()
    {
        if (!showPanel || !hasLast)
            return;

        string stateName = lastState >= 0 ? ((BossRL.BossState)lastState).ToString() : "?";

        string text =
            "BOSS AI DEBUG\n" +
            "player attack type: " + last.opponentAttackType + "   player blocking: " + last.opponentBlocking + "\n" +
            "boss state: " + stateName + "   free to act: " + last.couldAct + "\n" +
            "distance: " + last.distance.ToString("F1") + " m   dodge ready in: " + last.dodgeReadyIn.ToString("F1") + " s\n" +
            "last choice: move " + last.move + ", combat " + last.combat + "\n" +
            "hits taken " + hitsTaken + "   dodged " + dodgedHits + "   blocked " + blockedHits;

        GUI.Box(new Rect(10f, Screen.height - 120f, 380f, 110f), text);
    }
}
