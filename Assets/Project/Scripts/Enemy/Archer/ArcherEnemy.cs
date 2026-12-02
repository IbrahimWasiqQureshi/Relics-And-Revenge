using UnityEngine;
using UnityEngine.AI;

// =====================================================================
// ArcherEnemy  =  a bowman who keeps his distance and shoots
//
// He is a support shooter: he holds his post and never chases you.
// IDLE     stands at his post until you come inside his attack range and
//          he can see you
// COMBAT   shoots while you're in range; steps back (a short way from his
//          post) when you rush him; when you leave his range or hide he
//          walks back to his post and stops
// SHOOT    draws an arrow from the quiver -> aims (turns with you, the
//          longer he holds the more accurate) -> releases
//          The arrow is aimed where you will be (leads your movement),
//          with a little spread; it flies on a real arc with a trail.
// HIT      every hit interrupts his shot with a hit reaction
// DEAD     death animation, loot, lock-on released
//
// Animator: "Archer" (Tools > Relics > Build Archer).
// =====================================================================

[RequireComponent(typeof(NavMeshAgent))]
public class ArcherEnemy : MonoBehaviour, IDamageable
{
    private enum State { Idle, Combat, Draw, Aim, Release, Hit, Dead }

    [Header("Health")]
    public int maxHealth = 70;

    [Header("Senses")]
    [Tooltip("He only shoots when you are inside this range and he can see you.")]
    public float sightRange = 30f;
    public float eyeHeight = 1.6f;
    public LayerMask sightBlockers = 1;

    [Header("Distance")]
    public float tooClose = 7f;
    [Tooltip("How far he may step back from his post when you rush him.")]
    public float leash = 6f;
    public float walkSpeed = 1.8f;
    public float backSpeed = 1.6f;
    public float turnSpeed = 360f;

    [Header("Shooting")]
    public ArrowProjectile arrowPrefab;
    public int arrowDamage = 18;
    public float arrowSpeed = 34f;
    public float arrowGravity = 4.5f;
    public float drawTime = 0.95f;
    public float aimTimeMin = 0.7f;
    public float aimTimeMax = 1.4f;
    public float releaseTime = 0.55f;
    public float cooldownMin = 1.2f;
    public float cooldownMax = 2.4f;
    [Tooltip("Spread in degrees at the start of the aim; it narrows to aimSpreadMin by the end.")]
    public float aimSpreadMax = 3.5f;
    public float aimSpreadMin = 0.8f;
    [Range(0f, 1f)] public float leadTarget = 0.75f;

    [Header("Parts")]
    public Transform bow;              // on the left hand
    public Transform nockedArrow;      // arrow in the right hand while drawing / aiming
    public Transform arrowSpawn;       // where the arrow leaves the bow

    [Header("Hit")]
    public float hitStun = 0.8f;
    public float removeAfterDeath = 12f;

    public bool IsDead { get { return state == State.Dead; } }
    public int CurrentHealth { get { return health; } }

    private State state = State.Idle;
    private float stateTime, nextShotAt, aimFor;
    private int health;
    private bool isDead;              // read by EnemyLoot / quest hooks
    private bool aware;
    private Vector3 home;
    private Quaternion homeRot;

    private NavMeshAgent agent;
    private Animator animator;
    private Transform player;
    private CharacterController playerCC;
    private Vector3 lastPlayerPos, playerVel;
    private LockOnTarget lockOn;
    private HealthBarUI healthBar;
    private EnemyDetectionIndicator indicator;
    private float moveParam;

    private static readonly int MoveHash = Animator.StringToHash("Move");

    // ===============================================================

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        animator = GetComponent<Animator>();
        lockOn = GetComponent<LockOnTarget>();
        indicator = GetComponent<EnemyDetectionIndicator>();
        healthBar = GetComponentInChildren<HealthBarUI>(true);
        health = maxHealth;
        home = transform.position;
        homeRot = transform.rotation;
        agent.updateRotation = false;
        agent.speed = walkSpeed;
        agent.stoppingDistance = 0.3f;
        if (animator != null) animator.applyRootMotion = false;
        if (healthBar != null) { healthBar.SetMaxHealth(maxHealth); healthBar.SetHealth(maxHealth); }
        ShowNocked(false);
    }

    private void Update()
    {
        if (state == State.Dead) return;
        float dt = Time.deltaTime;
        stateTime += dt;

        if (player == null) FindPlayer();
        TrackPlayerVelocity(dt);

        PlayerHealth ph = player != null ? player.GetComponent<PlayerHealth>() : null;
        bool playerAlive = ph == null || !ph.IsDead();

        switch (state)
        {
            case State.Idle:
                ReturnHome();
                if (playerAlive && CanSee()) { aware = true; Enter(State.Combat); nextShotAt = Time.time + Random.Range(0.3f, 0.9f); }
                break;

            case State.Combat:
                if (!playerAlive || !InRange()) { Enter(State.Idle); aware = false; break; }
                Reposition();
                Face(player.position, turnSpeed);
                if (Time.time >= nextShotAt && CanSee()) StartDraw();
                break;

            case State.Draw:
                StopMoving();
                Face(player.position, turnSpeed);
                if (stateTime >= drawTime) { Enter(State.Aim); aimFor = Random.Range(aimTimeMin, aimTimeMax); animator.SetBool("Aim", true); }
                break;

            case State.Aim:
                StopMoving();
                Face(AimPoint(), turnSpeed * 1.4f);
                if (!playerAlive) { CancelShot(); break; }
                if (stateTime >= aimFor)
                {
                    if (CanSee()) Shoot();
                    else CancelShot();
                }
                break;

            case State.Release:
                StopMoving();
                if (stateTime >= releaseTime) { Enter(State.Combat); nextShotAt = Time.time + Random.Range(cooldownMin, cooldownMax); }
                break;

            case State.Hit:
                StopMoving();
                if (stateTime >= hitStun)
                {
                    home = transform.position;     // he stays where the hit left him (no walking back)
                    Enter(State.Combat);
                    nextShotAt = Time.time + Random.Range(0.4f, 1f);
                }
                break;
        }

        UpdateAnimatorMove(dt);
    }

    private void Enter(State s) { state = s; stateTime = 0f; }

    // Hit / death clips move his body back: move the character with them so the
    // body doesn't snap back to where he stood at the end of the animation.
    private void OnAnimatorMove()
    {
        if (animator == null) return;
        if (state != State.Hit && state != State.Dead) return;
        Vector3 d = animator.deltaPosition;
        d.y = 0f;
        if (d.sqrMagnitude < 1e-8f) return;
        if (agent != null && agent.enabled && agent.isOnNavMesh) agent.Move(d);
        else transform.position += d;
    }

    private void FindPlayer()
    {
        GameObject p = GameObject.FindGameObjectWithTag("Player");
        if (p == null) return;
        player = p.transform;
        playerCC = p.GetComponent<CharacterController>();
        lastPlayerPos = player.position;
    }

    private void TrackPlayerVelocity(float dt)
    {
        if (player == null || dt <= 0f) return;
        Vector3 v = (player.position - lastPlayerPos) / dt;
        if (v.sqrMagnitude > 400f) v = Vector3.zero;              // teleport
        playerVel = Vector3.Lerp(playerVel, v, 1f - Mathf.Exp(-6f * dt));
        lastPlayerPos = player.position;
    }

    // ---------------------------------------------------------------
    // senses / movement
    // ---------------------------------------------------------------

    private float Dist()
    {
        if (player == null) return 999f;
        Vector3 d = player.position - transform.position; d.y = 0f;
        return d.magnitude;
    }

    private Vector3 PlayerChest()
    {
        float h = playerCC != null ? playerCC.height * 0.62f : 1.2f;
        return player.position + Vector3.up * h;
    }

    private bool CanSee()
    {
        if (player == null) return false;
        if (Dist() > sightRange) return false;
        Vector3 eye = transform.position + Vector3.up * eyeHeight;
        Vector3 to = PlayerChest() - eye;
        RaycastHit hit;
        if (Physics.Raycast(eye, to.normalized, out hit, to.magnitude, sightBlockers, QueryTriggerInteraction.Ignore))
            return hit.transform.root == player.root;
        return true;
    }

    // still in his range? (a little extra so he doesn't flicker at the edge)
    private bool InRange()
    {
        if (player == null) return false;
        if (Dist() > sightRange * 1.1f) return false;
        if (CanSee()) { lastSeen = Time.time; return true; }
        return Time.time - lastSeen < 2.5f;      // hidden: give up after a moment
    }
    private float lastSeen;

    // never chases: only steps back from a rushing player, within the leash of his post
    private void Reposition()
    {
        if (!agent.isOnNavMesh) return;
        if (Dist() < tooClose)
        {
            Vector3 away = transform.position - player.position; away.y = 0f;
            Vector3 dest = transform.position + away.normalized * 3f;
            Vector3 fromHome = dest - home; fromHome.y = 0f;
            if (fromHome.magnitude > leash) dest = home + fromHome.normalized * leash;
            NavMeshHit h;
            if ((dest - transform.position).sqrMagnitude > 0.5f && NavMesh.SamplePosition(dest, out h, 2f, NavMesh.AllAreas))
            {
                agent.speed = backSpeed;
                agent.isStopped = false;
                agent.SetDestination(h.position);
                return;
            }
        }
        StopMoving();
    }

    // walk back to the post and face the way he was placed
    private void ReturnHome()
    {
        Vector3 d = home - transform.position; d.y = 0f;
        if (d.magnitude > 0.6f && agent.isOnNavMesh)
        {
            agent.speed = walkSpeed;
            agent.isStopped = false;
            agent.SetDestination(home);
            Face(transform.position + agent.desiredVelocity + transform.forward * 0.01f, turnSpeed);
        }
        else
        {
            StopMoving();
            transform.rotation = Quaternion.RotateTowards(transform.rotation, homeRot, turnSpeed * 0.5f * Time.deltaTime);
        }
    }

    private void StopMoving()
    {
        if (agent.isOnNavMesh && agent.hasPath) agent.ResetPath();
    }

    private void Face(Vector3 target, float speed)
    {
        Vector3 to = target - transform.position; to.y = 0f;
        if (to.sqrMagnitude < 0.001f) return;
        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to), speed * Time.deltaTime);
    }

    // walk blend: +1 forward, -1 back, 0 idle / aiming
    private void UpdateAnimatorMove(float dt)
    {
        if (animator == null) return;
        Vector3 v = agent.velocity; v.y = 0f;
        float fwd = Vector3.Dot(v, transform.forward);
        float want = Mathf.Abs(fwd) < 0.15f ? 0f : Mathf.Clamp(fwd / walkSpeed, -1f, 1f);
        moveParam = Mathf.MoveTowards(moveParam, want, dt * 5f);
        animator.SetFloat(MoveHash, moveParam);
    }

    // ---------------------------------------------------------------
    // shooting
    // ---------------------------------------------------------------

    private void StartDraw()
    {
        StopMoving();
        Enter(State.Draw);
        ShowNocked(true);
        animator.ResetTrigger("Release");
        animator.SetTrigger("Draw");
    }

    private Vector3 AimPoint()
    {
        Vector3 from = arrowSpawn != null ? arrowSpawn.position : transform.position + Vector3.up * 1.5f;
        float t = Vector3.Distance(from, PlayerChest()) / Mathf.Max(1f, arrowSpeed);
        Vector3 lead = playerVel; lead.y = 0f;
        return PlayerChest() + lead * t * leadTarget;
    }

    private void Shoot()
    {
        Enter(State.Release);
        animator.SetBool("Aim", false);
        animator.SetTrigger("Release");
        ShowNocked(false);

        if (arrowPrefab == null || player == null) return;
        Vector3 from = arrowSpawn != null ? arrowSpawn.position : transform.position + Vector3.up * 1.5f + transform.forward * 0.6f;
        Vector3 vel = ArrowProjectile.SolveVelocity(from, AimPoint(), arrowSpeed, arrowGravity);

        // spread: tighter the longer he aimed
        float steady = Mathf.InverseLerp(aimTimeMin, aimTimeMax, aimFor);
        float spread = Mathf.Lerp(aimSpreadMax, aimSpreadMin, steady);
        vel = Quaternion.Euler(Random.Range(-spread, spread) * 0.6f, Random.Range(-spread, spread), 0f) * vel;

        ArrowProjectile a = Instantiate(arrowPrefab, from, Quaternion.LookRotation(vel));
        a.gravity = arrowGravity;
        a.Launch(vel, arrowDamage, transform);
    }

    private void CancelShot()
    {
        animator.SetBool("Aim", false);
        ShowNocked(false);
        Enter(State.Combat);
        nextShotAt = Time.time + 0.6f;
    }

    private void ShowNocked(bool on)
    {
        if (nockedArrow != null) nockedArrow.gameObject.SetActive(on);
    }

    // ===============================================================
    // DAMAGE
    // ===============================================================

    public void TakeDamage(int damage)
    {
        if (state == State.Dead || damage <= 0) return;
        health = Mathf.Max(0, health - damage);
        aware = true;
        if (indicator != null) indicator.ForceAlert(4f);
        if (healthBar != null) { healthBar.ShowBar(); healthBar.SetHealth(health); }

        if (health <= 0) { Die(); return; }

        // interrupted
        animator.SetBool("Aim", false);
        ShowNocked(false);
        Enter(State.Hit);
        animator.ResetTrigger("Hit");
        animator.SetTrigger("Hit");
        nextShotAt = Time.time + hitStun + 0.5f;
    }

    private void Die()
    {
        Enter(State.Dead);
        isDead = true;
        ShowNocked(false);
        StopMoving();
        agent.enabled = false;
        foreach (Collider c in GetComponentsInChildren<Collider>()) c.enabled = false;
        gameObject.tag = "Untagged";
        if (lockOn != null) lockOn.OnTargetDied();
        if (healthBar != null) healthBar.HideBarDelayed(1.5f);
        animator.SetBool("Aim", false);
        animator.SetBool("Dead", true);
        Destroy(gameObject, removeAfterDeath);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.6f, 0.2f, 0.6f);
        Gizmos.DrawWireSphere(transform.position, sightRange);
        Gizmos.color = new Color(0.3f, 1f, 0.4f, 0.6f);
        Gizmos.DrawWireSphere(Application.isPlaying ? home : transform.position, leash);
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, tooClose);
    }
}
