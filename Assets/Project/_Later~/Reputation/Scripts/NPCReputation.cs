using System.Collections;
using UnityEngine;

// =====================================================================
// NPCReputation  =  put on every villager (next to NPCController)
//
//  - gives the villager a unique id + a name (used by quests and saving)
//  - hitting it  -> reputation penalty
//  - killing it  -> big penalty, it stays dead after reloading,
//                   and villagers who SEE it report you to the enemies
//  - when you are HATED, villagers who see you report you on their own
// =====================================================================

[RequireComponent(typeof(NPCController))]
public class NPCReputation : MonoBehaviour
{
    [Header("Identity")]
    [Tooltip("Unique id for saving. Filled in automatically - don't copy it to another NPC.")]
    [SerializeField] private string npcId;
    [SerializeField] private string displayName = "Villager";

    [Header("Witness")]
    [Tooltip("This villager reports crimes it sees, and reports you when you are Hated.")]
    [SerializeField] private bool canWitness = true;
    [SerializeField] private float eyeHeight = 1.6f;

    /// (victim, crime position). Fired when the player kills or attacks a villager.
    public static event System.Action<NPCReputation, Vector3> CrimeCommitted;

    private static float lastReportTime = -999f;

    public string Id { get { return npcId; } }
    public string DisplayName { get { return displayName; } }
    public NPCController Controller { get; private set; }
    public bool IsDead { get { return Controller == null || Controller.IsDead(); } }

    private float nextHatedCheck;
    private float lastHatedReport = -999f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatic()
    {
        CrimeCommitted = null;
        lastReportTime = -999f;
    }

    private void Reset()
    {
        if (string.IsNullOrEmpty(npcId)) npcId = System.Guid.NewGuid().ToString("N").Substring(0, 12);
    }

    private void Awake()
    {
        Controller = GetComponent<NPCController>();
    }

    private void OnEnable()
    {
        if (Controller == null) Controller = GetComponent<NPCController>();
        Controller.Hit += OnHit;
        Controller.Died += OnDied;
        CrimeCommitted += OnCrimeSeen;
    }

    private void OnDisable()
    {
        if (Controller != null)
        {
            Controller.Hit -= OnHit;
            Controller.Died -= OnDied;
        }
        CrimeCommitted -= OnCrimeSeen;
    }

    private void Start()
    {
        // killed in an earlier play session -> stays dead
        if (ReputationManager.Instance.IsNPCDead(npcId))
            Destroy(gameObject);
    }

    // ---------------- crimes against this NPC ----------------

    private void OnHit(NPCController npc, bool byPlayer)
    {
        if (!byPlayer) return;
        StartCoroutine(HitPenaltyNextFrame());
    }

    private IEnumerator HitPenaltyNextFrame()
    {
        yield return null; // if the hit killed it, the kill penalty is used instead
        if (Controller != null && !Controller.IsDead())
        {
            ReputationManager.Instance.Add(ReputationManager.Instance.Config.hitNPC, "Attacked " + displayName);
            if (CrimeCommitted != null) CrimeCommitted(this, transform.position);
        }
    }

    private void OnDied(NPCController npc, bool byPlayer)
    {
        if (!byPlayer) return;
        ReputationManager.Instance.Add(ReputationManager.Instance.Config.killNPC, "Killed " + displayName);
        ReputationManager.Instance.MarkNPCDead(npcId);
        if (CrimeCommitted != null) CrimeCommitted(this, transform.position);
    }

    // ---------------- witnessing ----------------

    private void OnCrimeSeen(NPCReputation victim, Vector3 crimePosition)
    {
        if (!canWitness || victim == this || IsDead) return;

        float range = ReputationManager.Instance.Config.witnessRange;
        if (Vector3.Distance(transform.position, crimePosition) > range) return;

        Transform player = FindPlayer();
        if (player == null || !CanSee(player)) return;

        StartCoroutine(ReportAfterDelay(1.5f, displayName + " saw everything and"));
    }

    private IEnumerator ReportAfterDelay(float delay, string who)
    {
        yield return new WaitForSeconds(delay);
        if (IsDead) yield break;

        // only one report every few seconds, so a crowd doesn't spam
        if (Time.time - lastReportTime < 3f) yield break;
        lastReportTime = Time.time;

        Transform player = FindPlayer();
        if (player != null)
        {
            int n = EnemyAlertSystem.ReportPlayer(player.position, displayName);
            if (n == 0) PickupNotice.Show(displayName + " is running to the guards...");
        }
        Flee();
    }

    private void Update()
    {
        if (!canWitness || IsDead || Time.time < nextHatedCheck) return;
        nextHatedCheck = Time.time + 1f;

        if (ReputationManager.Instance.CurrentTier != ReputationTier.Hated) return;
        float cooldown = ReputationManager.Instance.Config.hatedReportCooldown;
        if (Time.time - lastHatedReport < cooldown) return;

        Transform player = FindPlayer();
        if (player == null) return;
        if (Vector3.Distance(transform.position, player.position) > ReputationManager.Instance.Config.witnessRange) return;
        if (!CanSee(player)) return;

        lastHatedReport = Time.time;
        StartCoroutine(ReportAfterDelay(1f, displayName));
    }

    private bool CanSee(Transform player)
    {
        Vector3 eye = transform.position + Vector3.up * eyeHeight;
        Vector3 target = player.position + Vector3.up * 1.2f;
        RaycastHit hit;
        if (Physics.Linecast(eye, target, out hit, ~0, QueryTriggerInteraction.Ignore))
            return hit.transform.root == player.root || hit.transform.root == transform.root;
        return true;
    }

    private void Flee()
    {
        // NPCController already knows how to run away (its private RunToFarthestPoint)
        var m = typeof(NPCController).GetMethod("RunToFarthestPoint",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        if (m != null && Controller != null && Controller.enabled) m.Invoke(Controller, null);
    }

    public static Transform FindPlayer()
    {
        GameObject p = GameObject.FindGameObjectWithTag("Player");
        return p != null ? p.transform : null;
    }

    /// Used by the setup tool to give every NPC its own id and name.
    public void SetIdentity(string id, string name)
    {
        npcId = id;
        displayName = name;
    }
}
