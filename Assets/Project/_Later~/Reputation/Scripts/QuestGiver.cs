using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// =====================================================================
// QuestGiver  =  makes a villager offer a side quest
//
// Put on a villager that has NPCReputation. Drag a QuestData asset in.
//   - a gold "!" floats over its head while it has a quest for you
//   - walk up and press [T] to talk, [Y] accept / [N] decline
//   - Defend quest: raiders appear around the villager - kill them all
//   - Fetch quest: find the item (an ItemPickup in the world), come back, [T] -> [Y] give
// Accept + finish = coins + reputation, and the villager becomes your ally.
// Decline = small penalty. Accept + fail (timer / villager dies) = bigger penalty.
// =====================================================================

[RequireComponent(typeof(NPCReputation))]
public class QuestGiver : MonoBehaviour
{
    [SerializeField] private QuestData quest;

    [Header("Talking")]
    [SerializeField] private KeyCode talkKey = KeyCode.T;
    [SerializeField] private float talkRange = 3f;
    [SerializeField] private float headHeight = 2.2f;

    [Header("Defend quest")]
    [Tooltip("The raider prefab (e.g. Castle Guard).")]
    [SerializeField] private GameObject raiderPrefab;
    [Tooltip("Optional exact spawn spots. If empty, raiders appear in a circle around the Raid Center.")]
    [SerializeField] private Transform[] raiderSpawnPoints;
    [Tooltip("The house being raided. If empty, the villager's position when you accept.")]
    [SerializeField] private Transform raidCenter;
    [SerializeField] private float spawnDistance = 10f;

    private NPCReputation rep;
    private NavMeshAgent agent;
    private readonly List<GameObject> raiders = new List<GameObject>();
    private float acceptedTime;
    private bool talking;
    private GUIStyle markerStyle;

    public QuestData Quest { get { return quest; } }
    private QuestState State { get { return quest == null ? QuestState.NotStarted : ReputationManager.Instance.GetQuestState(quest.id); } }
    private string Name { get { return rep.DisplayName; } }

    private const System.Reflection.BindingFlags Flags =
        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;

    private void Awake()
    {
        rep = GetComponent<NPCReputation>();
        agent = GetComponent<NavMeshAgent>();
    }

    private void Start()
    {
        if (quest == null) { enabled = false; return; }

        // quest was active when the game was saved -> continue it
        if (State == QuestState.Active) BeginQuest(false);
    }

    private void OnDisable()
    {
        if (quest != null) ReputationUI.ClearObjective(quest.id);
    }

    // =================================================================

    private void Update()
    {
        if (quest == null || PauseMenu.IsPaused) return;

        if (State == QuestState.Active) TickActiveQuest();

        if (rep.IsDead) return;

        // resume walking after a conversation
        if (talking && !ReputationUI.DialogueOpen)
        {
            talking = false;
            if (agent != null && agent.isOnNavMesh && rep.Controller.enabled) agent.isStopped = false;
        }

        Transform player = NPCReputation.FindPlayer();
        if (player == null || ReputationUI.DialogueOpen) return;
        if (Vector3.Distance(player.position, transform.position) > talkRange) return;

        GamePrompt.Show("Press " + talkKey + " to talk to " + Name);
        if (Input.GetKeyDown(talkKey)) Talk(player);
    }

    private void Talk(Transform player)
    {
        talking = true;
        if (agent != null && agent.isOnNavMesh) agent.isStopped = true;
        Vector3 look = player.position - transform.position; look.y = 0f;
        if (look.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(look);

        var options = new List<ReputationUI.Option>();
        string text;

        switch (State)
        {
            case QuestState.NotStarted:
                text = quest.offerText;
                options.Add(new ReputationUI.Option(KeyCode.Y, "Accept", Accept));
                options.Add(new ReputationUI.Option(KeyCode.N, "Decline", Decline));
                break;

            case QuestState.Active:
                if (quest.type == QuestType.Fetch && HasFetchItems())
                {
                    text = quest.completeText;
                    options.Add(new ReputationUI.Option(KeyCode.Y, "Give " + quest.requiredItem.displayName, Complete));
                    options.Add(new ReputationUI.Option(KeyCode.N, "Not yet", null));
                }
                else
                {
                    text = quest.inProgressText;
                    options.Add(new ReputationUI.Option(KeyCode.N, "Leave", null));
                }
                break;

            case QuestState.Completed: text = quest.afterCompleteText; options.Add(new ReputationUI.Option(KeyCode.N, "Leave", null)); break;
            case QuestState.Declined: text = quest.declineReply; options.Add(new ReputationUI.Option(KeyCode.N, "Leave", null)); break;
            default: text = quest.failText; options.Add(new ReputationUI.Option(KeyCode.N, "Leave", null)); break;
        }

        ReputationUI.OpenDialogue(Name, text, options, transform, talkRange + 3f);
    }

    // =================================================================

    private void Accept()
    {
        ReputationManager.Instance.SetQuestState(quest.id, QuestState.Active);
        PickupNotice.Show("Quest started: " + quest.title);
        ReputationUI.OpenDialogue(Name, quest.acceptReply,
            new List<ReputationUI.Option> { new ReputationUI.Option(KeyCode.N, "Go", null) }, transform, talkRange + 3f);
        BeginQuest(true);
    }

    private void Decline()
    {
        ReputationManager.Instance.SetQuestState(quest.id, QuestState.Declined);
        ReputationManager.Instance.Add(quest.declinePenalty, "Refused to help " + Name);
        ReputationUI.OpenDialogue(Name, quest.declineReply,
            new List<ReputationUI.Option> { new ReputationUI.Option(KeyCode.N, "Leave", null) }, transform, talkRange + 3f);
    }

    private void BeginQuest(bool fresh)
    {
        acceptedTime = Time.time;
        if (quest.type == QuestType.Defend) SpawnRaiders();
        UpdateObjective();
    }

    private void TickActiveQuest()
    {
        // villager died while you were helping
        if (rep.IsDead) { Fail(Name + " was killed"); return; }

        if (quest.timeLimit > 0f && Time.time - acceptedTime > quest.timeLimit)
        {
            Fail("Out of time");
            return;
        }

        if (quest.type == QuestType.Defend && AliveRaiders() == 0 && raiders.Count > 0)
        {
            Complete();
            return;
        }

        UpdateObjective();
    }

    private void UpdateObjective()
    {
        string line;
        if (quest.type == QuestType.Defend)
            line = quest.title + ": defeat the raiders (" + (quest.raiderCount - AliveRaiders()) + "/" + quest.raiderCount + ")";
        else
        {
            int have = quest.requiredItem != null ? Mathf.Min(PlayerInventory.Instance.GetCount(quest.requiredItem), quest.requiredAmount) : 0;
            line = have >= quest.requiredAmount
                ? quest.title + ": return to " + Name
                : quest.title + ": find " + (quest.requiredItem != null ? quest.requiredItem.displayName : "the item") + " (" + have + "/" + quest.requiredAmount + ")";
        }

        if (quest.timeLimit > 0f)
            line += "  " + Mathf.CeilToInt(Mathf.Max(0f, quest.timeLimit - (Time.time - acceptedTime))) + "s";

        ReputationUI.SetObjective(quest.id, line);
    }

    private void Complete()
    {
        if (quest.type == QuestType.Fetch && quest.requiredItem != null)
            PlayerInventory.Instance.Remove(quest.requiredItem, quest.requiredAmount);

        ReputationManager.Instance.SetQuestState(quest.id, QuestState.Completed);
        ReputationManager.Instance.MarkNPCHelped(rep.Id);
        ReputationUI.ClearObjective(quest.id);

        PickupNotice.Show("Quest complete: " + quest.title);
        Wallet.Add(quest.rewardCoins);
        ReputationManager.Instance.Add(quest.rewardReputation, "Helped " + Name);

        Transform player = NPCReputation.FindPlayer();
        if (player != null && !rep.IsDead && Vector3.Distance(player.position, transform.position) < 15f)
            ReputationUI.OpenDialogue(Name, quest.completeText,
                new List<ReputationUI.Option> { new ReputationUI.Option(KeyCode.N, "You're welcome", null) }, transform, 18f);
    }

    private void Fail(string reason)
    {
        ReputationManager.Instance.SetQuestState(quest.id, QuestState.Failed);
        ReputationUI.ClearObjective(quest.id);
        PickupNotice.Show("Quest failed: " + quest.title + " (" + reason + ")");
        ReputationManager.Instance.Add(quest.failPenalty, "Failed " + Name);
    }

    // =================================================================
    // DEFEND
    // =================================================================

    private void SpawnRaiders()
    {
        raiders.Clear();
        if (raiderPrefab == null)
        {
            Debug.LogWarning(name + ": QuestGiver has no Raider Prefab.", this);
            return;
        }

        Vector3 center = raidCenter != null ? raidCenter.position : transform.position;

        for (int i = 0; i < quest.raiderCount; i++)
        {
            Vector3 pos;
            if (raiderSpawnPoints != null && raiderSpawnPoints.Length > 0 && raiderSpawnPoints[i % raiderSpawnPoints.Length] != null)
                pos = raiderSpawnPoints[i % raiderSpawnPoints.Length].position;
            else
            {
                float angle = (360f / quest.raiderCount) * i * Mathf.Deg2Rad;
                pos = center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * spawnDistance;
            }

            NavMeshHit hit;
            if (NavMesh.SamplePosition(pos, out hit, 6f, NavMesh.AllAreas)) pos = hit.position;

            Quaternion face = Quaternion.LookRotation(Vector3.ProjectOnPlane(center - pos, Vector3.up).normalized + Vector3.forward * 0.001f);
            GameObject raider = Instantiate(raiderPrefab, pos, face);
            raider.name = "Raider (" + Name + ") " + (i + 1);

            if (raider.GetComponent<EnemyDetectionIndicator>() == null)
                raider.AddComponent<EnemyDetectionIndicator>();

            raiders.Add(raider);
        }
    }

    private int AliveRaiders()
    {
        int alive = 0;
        foreach (GameObject r in raiders)
        {
            if (r == null) continue;
            if (!IsDeadObject(r)) alive++;
        }
        return alive;
    }

    private static bool IsDeadObject(GameObject go)
    {
        foreach (MonoBehaviour m in go.GetComponents<MonoBehaviour>())
        {
            if (m == null) continue;
            var f = m.GetType().GetField("isDead", Flags);
            if (f != null && f.FieldType == typeof(bool) && (bool)f.GetValue(m)) return true;
            var p = m.GetType().GetProperty("IsDead", Flags);
            if (p != null && p.PropertyType == typeof(bool) && (bool)p.GetValue(m)) return true;
        }
        return false;
    }

    // =================================================================
    // FETCH
    // =================================================================

    private bool HasFetchItems()
    {
        return quest.requiredItem != null && PlayerInventory.Instance.GetCount(quest.requiredItem) >= quest.requiredAmount;
    }

    // =================================================================
    // "!" / "?" over the head
    // =================================================================

    private void OnGUI()
    {
        if (quest == null || rep == null || rep.IsDead || PauseMenu.IsPaused) return;

        string mark = null;
        QuestState s = State;
        if (s == QuestState.NotStarted) mark = "!";
        else if (s == QuestState.Active && quest.type == QuestType.Fetch && HasFetchItems()) mark = "?";
        if (mark == null) return;

        Camera cam = Camera.main;
        if (cam == null) return;
        Transform player = NPCReputation.FindPlayer();
        if (player != null && Vector3.Distance(player.position, transform.position) > 40f) return;

        Vector3 sp = cam.WorldToScreenPoint(transform.position + Vector3.up * headHeight);
        if (sp.z <= 0f) return;

        float scale = Screen.height / 1080f;
        if (markerStyle == null)
        {
            markerStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        }
        markerStyle.fontSize = Mathf.RoundToInt(46 * scale);

        Rect r = new Rect(sp.x - 30 * scale, Screen.height - sp.y - 40 * scale, 60 * scale, 60 * scale);
        GUI.color = Color.black;
        GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), mark, markerStyle);
        GUI.color = new Color(0.95f, 0.78f, 0.30f);
        GUI.Label(r, mark, markerStyle);
        GUI.color = Color.white;
    }
}
