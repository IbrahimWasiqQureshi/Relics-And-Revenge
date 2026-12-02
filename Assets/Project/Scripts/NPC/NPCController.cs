using UnityEngine;
using UnityEngine.AI;

// =====================================================================
// NPCController  =  a civilian walking between patrol points
//
//   - walks the patrol (Speed follows its real movement, no walking on
//     the spot), waits a moment at each point
//   - HIT: blood + impact, a big hit reaction (it stops for a moment),
//     a small push back, then it runs to the patrol point farthest away
//   - every new hit makes it run again; 'hitsToDie' hits kill it
//   - dead: collider and agent off, body stays a while, then removed
// Hits from the player's sword come from WeaponDamage (sweep, never
// missed); enemy weapons still hit through WeaponCollider.
// =====================================================================

public class NPCController : MonoBehaviour
{
    /// Fired when this NPC is hit. bool = hit by the player (not by an enemy).
    public event System.Action<NPCController, bool> Hit;
    /// Fired when this NPC dies. bool = killed by the player.
    public event System.Action<NPCController, bool> Died;

    [Header("Patrol Points")]
    [SerializeField] private Transform[] patrolPoints;

    [Header("Player Weapon Colliders")]
    [SerializeField] private WeaponCollider[] playerWeaponColliders;

    [Header("Enemy Weapon Colliders")]
    [SerializeField] private WeaponCollider[] enemyWeaponColliders;

    [Header("Movement")]
    [SerializeField] private float walkSpeed = 1.5f;
    [SerializeField] private float runSpeed = 4f;
    [SerializeField] private float waitTime = 1f;

    [Header("Combat")]
    [SerializeField] private int hitsToDie = 2;
    [SerializeField] private float destroyDelay = 15f;
    [Tooltip("How long the NPC is stunned by the hit reaction before running.")]
    [SerializeField] private float hitStunTime = 0.75f;
    [Tooltip("Two hits closer than this count as one (one swing touching twice).")]
    [SerializeField] private float hitCooldown = 0.25f;

    private NavMeshAgent agent;
    private Animator animator;

    private int currentPatrolPoint;
    private int hitCount;
    private float waitTimer;
    private float stunnedUntil;
    private float lastHitTime = -10f;

    private bool waiting;
    private bool running;
    private bool fleeing;
    private bool dead;

    private static readonly int SpeedHash = Animator.StringToHash("Speed");

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        animator = GetComponent<Animator>();

        agent.updatePosition = true;
        agent.updateRotation = true;
        agent.stoppingDistance = 0.1f;
        agent.autoBraking = true;

        if (animator != null) animator.applyRootMotion = false;
    }

    private void Start()
    {
        if (patrolPoints == null || patrolPoints.Length == 0) return;
        if (!agent.isOnNavMesh) return;
        GoToPoint();
    }

    private void Update()
    {
        if (dead || !agent.isOnNavMesh) return;

        // the walk / run animation follows how fast it really moves
        float v = agent.velocity.magnitude;
        float animSpeed = v < 0.08f ? 0f : (running && v > walkSpeed * 1.2f ? 2f : 1f);
        if (animator != null) animator.SetFloat(SpeedHash, animSpeed, 0.08f, Time.deltaTime);

        // hit reaction: stand still, then run
        if (Time.time < stunnedUntil) return;
        if (fleeing && agent.isStopped && !dead)
        {
            agent.isStopped = false;
            RunToFarthestPoint();
            return;
        }

        if (waiting)
        {
            waitTimer += Time.deltaTime;
            if (waitTimer >= waitTime)
            {
                waiting = false;
                waitTimer = 0f;
                MoveToNextPoint();
            }
            return;
        }

        if (!agent.pathPending && agent.hasPath && agent.remainingDistance <= agent.stoppingDistance + 0.15f)
            ReachedPoint();
        else if (!agent.pathPending && !agent.hasPath && patrolPoints != null && patrolPoints.Length > 0)
            GoToPoint();   // lost its path (pushed, blocked): carry on
    }

    private void GoToPoint()
    {
        if (patrolPoints == null || patrolPoints.Length == 0) return;
        if (currentPatrolPoint >= patrolPoints.Length) currentPatrolPoint = 0;

        Transform target = patrolPoints[currentPatrolPoint];
        if (target == null) { MoveToNextPointSkip(); return; }

        agent.speed = running ? runSpeed : walkSpeed;
        agent.isStopped = false;
        agent.SetDestination(target.position);
    }

    private void MoveToNextPointSkip()
    {
        for (int i = 0; i < patrolPoints.Length; i++)
        {
            currentPatrolPoint = (currentPatrolPoint + 1) % patrolPoints.Length;
            if (patrolPoints[currentPatrolPoint] != null) { GoToPoint(); return; }
        }
    }

    private void ReachedPoint()
    {
        agent.ResetPath();

        if (fleeing)
        {
            fleeing = false;
            running = false;
            agent.speed = walkSpeed;
        }

        waiting = true;
        waitTimer = 0f;
    }

    private void MoveToNextPoint()
    {
        if (patrolPoints == null || patrolPoints.Length == 0) return;
        currentPatrolPoint = (currentPatrolPoint + 1) % patrolPoints.Length;
        GoToPoint();
    }

    // ===============================================================
    // HITS
    // ===============================================================

    /// Hit by a weapon collider (enemy weapons, old setup).
    public void TakeHit(WeaponCollider weapon)
    {
        if (dead || !IsValidWeapon(weapon)) return;
        ReceiveHit(weapon.transform.root, IsPlayerWeapon(weapon));
    }

    /// Hit from WeaponDamage (the player's sword / kick).
    public void ReceiveHit(Transform attacker, bool byPlayer)
    {
        if (dead) return;
        if (Time.time - lastHitTime < hitCooldown) return;
        lastHitTime = Time.time;

        hitCount++;
        if (Hit != null) Hit(this, byPlayer);

        if (hitCount >= hitsToDie)
        {
            Die();
            if (Died != null) Died(this, byPlayer);
            return;
        }

        // hit reaction: turn to the blow, stop, play the reaction
        if (attacker != null)
        {
            Vector3 to = attacker.position - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(to);
        }
        waiting = false;
        fleeing = true;
        running = true;
        stunnedUntil = Time.time + hitStunTime;
        if (agent.isOnNavMesh) { agent.isStopped = true; agent.ResetPath(); agent.velocity = Vector3.zero; }

        if (animator != null)
        {
            animator.ResetTrigger("Hit");
            animator.SetTrigger("Hit");
        }
    }

    /// True if the weapon belongs to the player (listed, or on any object tagged Player, e.g. Player 2).
    private bool IsPlayerWeapon(WeaponCollider weapon)
    {
        if (weapon == null) return false;
        if (playerWeaponColliders != null)
            foreach (WeaponCollider w in playerWeaponColliders)
                if (w == weapon) return true;
        return weapon.transform.root.CompareTag("Player");
    }

    private bool IsValidWeapon(WeaponCollider weapon)
    {
        if (weapon == null) return false;
        if (weapon.transform.root.CompareTag("Player")) return true;
        if (playerWeaponColliders != null)
            foreach (WeaponCollider w in playerWeaponColliders)
                if (w == weapon) return true;
        if (enemyWeaponColliders != null)
            foreach (WeaponCollider w in enemyWeaponColliders)
                if (w == weapon) return true;
        return false;
    }

    private void RunToFarthestPoint()
    {
        if (patrolPoints == null || patrolPoints.Length == 0) { fleeing = false; running = false; return; }

        int farthestPoint = GetFarthestPoint();
        if (farthestPoint == -1) return;

        waiting = false;
        waitTimer = 0f;
        fleeing = true;
        running = true;
        currentPatrolPoint = farthestPoint;

        agent.speed = runSpeed;
        agent.isStopped = false;
        agent.SetDestination(patrolPoints[currentPatrolPoint].position);
    }

    private int GetFarthestPoint()
    {
        int farthestIndex = -1;
        float farthestDistance = -1f;
        for (int i = 0; i < patrolPoints.Length; i++)
        {
            if (patrolPoints[i] == null) continue;
            float distance = Vector3.Distance(transform.position, patrolPoints[i].position);
            if (distance > farthestDistance)
            {
                farthestDistance = distance;
                farthestIndex = i;
            }
        }
        return farthestIndex;
    }

    private void Die()
    {
        dead = true;

        if (agent.isOnNavMesh) { agent.isStopped = true; agent.ResetPath(); }
        agent.enabled = false;
        foreach (Collider c in GetComponents<Collider>()) c.enabled = false;

        if (animator != null)
        {
            animator.SetFloat(SpeedHash, 0f);
            animator.ResetTrigger("Hit");
            animator.ResetTrigger("Death");
            animator.SetTrigger("Death");
        }

        Destroy(gameObject, destroyDelay);
    }

    public bool IsDead() { return dead; }
    public int GetHitCount() { return hitCount; }
}
