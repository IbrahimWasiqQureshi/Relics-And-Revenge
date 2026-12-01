using UnityEngine;
using UnityEngine.AI;

// =====================================================================
// NPCAlly  =  "if I help them, they help me in a fight"
//
// Put on a villager (with NPCReputation). Once you have completed this
// villager's quest, whenever an enemy near you is fighting you (red
// detection arc), the villager runs to you and throws you healing herbs.
// When the fight is over, it goes back to its normal walk.
// =====================================================================

[RequireComponent(typeof(NPCReputation))]
public class NPCAlly : MonoBehaviour
{
    [Tooltip("Only help after you've completed this villager's quest. Turn off to make it help always (for testing).")]
    [SerializeField] private bool onlyAfterHelped = true;
    [Tooltip("The villager comes to help if it is this close to you.")]
    [SerializeField] private float assistRange = 40f;
    [Tooltip("A fight counts if an alerted enemy is this close to you.")]
    [SerializeField] private float fightRange = 20f;
    [SerializeField] private float stayDistance = 3.5f;
    [SerializeField] private int healAmount = 15;
    [SerializeField] private float healInterval = 10f;

    private NPCReputation rep;
    private NavMeshAgent agent;
    private Animator animator;
    private bool assisting;
    private float lastFightTime = -999f;
    private float nextHeal;
    private float nextCheck;

    private void Awake()
    {
        rep = GetComponent<NPCReputation>();
        agent = GetComponent<NavMeshAgent>();
        animator = GetComponent<Animator>();
    }

    private void Update()
    {
        if (rep.IsDead)
        {
            if (assisting) StopAssisting();
            enabled = false;
            return;
        }

        if (Time.time >= nextCheck)
        {
            nextCheck = Time.time + 0.5f;
            if (IsHelper() && PlayerInFight()) lastFightTime = Time.time;
        }

        Transform player = NPCReputation.FindPlayer();
        bool inFight = Time.time - lastFightTime < 4f;
        bool close = player != null && Vector3.Distance(transform.position, player.position) <= assistRange;

        if (inFight && close)
        {
            if (!assisting) StartAssisting();
            FollowAndHeal(player);
        }
        else if (assisting)
        {
            StopAssisting();
        }
    }

    private bool IsHelper()
    {
        return !onlyAfterHelped || ReputationManager.Instance.IsNPCHelped(rep.Id);
    }

    private bool PlayerInFight()
    {
        Transform player = NPCReputation.FindPlayer();
        if (player == null) return false;

        foreach (var e in FindObjectsByType<EnemyDetectionIndicator>(FindObjectsSortMode.None))
            if (e.IsAlerted && !e.IsDeadOrDisabled && Vector3.Distance(e.transform.position, player.position) <= fightRange)
                return true;
        return false;
    }

    private void StartAssisting()
    {
        assisting = true;
        rep.Controller.enabled = false; // take over from the normal walking script
        if (agent != null) { agent.isStopped = false; agent.speed = 4f; }
        nextHeal = Time.time + 2f;
        PickupNotice.Show(rep.DisplayName + " is coming to help you!");
    }

    private void FollowAndHeal(Transform player)
    {
        if (agent == null || !agent.isOnNavMesh) return;

        Vector3 spot = player.position - player.forward * stayDistance;
        float distance = Vector3.Distance(transform.position, player.position);

        if (distance > stayDistance + 1f)
        {
            agent.isStopped = false;
            agent.SetDestination(spot);
            if (animator) animator.SetFloat("Speed", 2f);
        }
        else
        {
            agent.isStopped = true;
            if (animator) animator.SetFloat("Speed", 0f);
            Vector3 look = player.position - transform.position; look.y = 0f;
            if (look.sqrMagnitude > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(look), 6f * Time.deltaTime);

            if (Time.time >= nextHeal)
            {
                nextHeal = Time.time + healInterval;
                var health = player.GetComponent<PlayerHealth>();
                if (health != null && !health.IsDead() && !health.IsFullHealth())
                {
                    health.Heal(healAmount);
                    PickupNotice.Show(rep.DisplayName + " threw you a healing herb  +" + healAmount + " HP");
                }
            }
        }
    }

    private void StopAssisting()
    {
        assisting = false;
        if (agent != null && agent.isOnNavMesh) agent.isStopped = false;
        if (rep.Controller != null && !rep.Controller.IsDead())
        {
            rep.Controller.enabled = true;
            // resume the normal patrol
            var goTo = typeof(NPCController).GetMethod("GoToPoint",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            if (goTo != null) goTo.Invoke(rep.Controller, null);
        }
    }
}
