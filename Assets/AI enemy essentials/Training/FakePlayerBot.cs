using System;
using UnityEngine;
using Random = UnityEngine.Random;

// =====================================================================
// FAKE PLAYER BOT  (training partner for the RL boss)
//
// Put this on a capsule in the training scene. Tag it "Player".
// It looks like a player to any boss:
//   - ICombatant  : the boss analyzer can read what it is doing
//   - IDamageable : the boss sword can hurt it
//
// It has simple "play styles" (aggressive, defensive, spammer...) so the
// boss has to learn to read the player and not just beat one habit.
//
// It knows NOTHING about Boss 1. Any boss works:
//   bot.SetTarget(bossTransform);
//   bot.SetThreatSource(() => bossIsSwinging);   // optional
// =====================================================================

public enum FakePlayerStyle
{
    Aggressive,
    Defensive,
    Balanced,
    Spammer,
    HitAndRun,
    Random
}

[RequireComponent(typeof(CapsuleCollider))]
[RequireComponent(typeof(Rigidbody))]
public class FakePlayerBot : MonoBehaviour, ICombatant, IDamageable
{
    // ---------------------------------------------------------------
    // INSPECTOR
    // ---------------------------------------------------------------

    [Header("Target (the boss)")]
    [SerializeField] private Transform target;

    [Tooltip("The bot only reacts to danger (block / dodge) when the target is closer than this.")]
    [SerializeField] private float threatDistance = 4.5f;

    [Header("Health")]
    [SerializeField] private int maxHealth = 100;

    [Header("Movement")]
    [SerializeField] private float moveSpeed = 3f;
    [SerializeField] private float turnSpeed = 12f;
    [Tooltip("The bot stays inside this radius around its arena center. 0 = no limit.")]
    [SerializeField] private float arenaRadius = 12f;

    [Header("Sword attack")]
    [SerializeField] private int swordDamage = 10;
    [SerializeField] private float swordReach = 2.4f;
    [SerializeField, Range(10f, 180f)] private float hitAngle = 70f;
    [SerializeField] private float swordDuration = 0.7f;
    [Tooltip("When the damage happens inside the swing (0 = start, 1 = end).")]
    [SerializeField, Range(0.1f, 0.9f)] private float hitMoment = 0.4f;
    [SerializeField] private float swordCooldown = 0.35f;

    [Header("Kick")]
    [SerializeField] private int kickDamage = 4;
    [SerializeField] private float kickReach = 1.8f;
    [SerializeField] private float kickDuration = 0.5f;

    [Header("Block")]
    [SerializeField] private float blockMinTime = 0.6f;
    [SerializeField] private float blockMaxTime = 1.4f;
    [Tooltip("Damage taken while blocking = damage x this number.")]
    [SerializeField, Range(0f, 1f)] private float blockTakenMultiplier = 0.2f;

    [Header("Dodge")]
    [SerializeField] private float dodgeDuration = 0.35f;
    [SerializeField] private float dodgeSpeed = 7f;
    [SerializeField] private float dodgeCooldown = 1.2f;

    [Header("Getting hit")]
    [SerializeField] private float hitStunTime = 0.25f;

    [Header("Thinking")]
    [SerializeField] private float thinkMinTime = 0.2f;
    [SerializeField] private float thinkMaxTime = 0.5f;

    [Header("Style")]
    [SerializeField] private FakePlayerStyle style = FakePlayerStyle.Balanced;
    [Tooltip("On every reset, pick a random style (good for training).")]
    [SerializeField] private bool randomStyleOnReset = true;
    [Tooltip("Change style every N seconds during a fight. 0 = never.")]
    [SerializeField] private float styleSwitchInterval = 0f;

    [Header("Debug")]
    [SerializeField] private bool colorByState = true;


    // ---------------------------------------------------------------
    // EVENTS (the boss agent listens to these to give rewards)
    // ---------------------------------------------------------------

    /// amount actually taken, was it (partly) blocked
    public event Action<int, bool> Damaged;

    /// the bot died
    public event Action Died;

    /// attack type (1-3 sword, 4 kick), was the target inside reach and angle
    public event Action<int, bool> AttackSwung;

    /// a boss hit was ignored because the bot was dodging
    public event Action HitDodged;


    // ---------------------------------------------------------------
    // PUBLIC READ-ONLY INFO
    // ---------------------------------------------------------------

    public int Health { get { return health; } }
    public int MaxHealth { get { return maxHealth; } }
    public float HealthPercent { get { return maxHealth > 0 ? (float)health / maxHealth : 0f; } }
    public bool IsDead { get { return dead; } }
    public FakePlayerStyle CurrentStyle { get { return currentStyle; } }
    public Transform Target { get { return target; } }


    // ---------------------------------------------------------------
    // ICombatant
    // ---------------------------------------------------------------

    public Transform CombatTransform { get { return transform; } }

    public int AttackType { get { return isAttacking ? attackType : 0; } }

    public bool IsBlocking { get { return isBlocking; } }

    public bool IsDodging { get { return isDodging; } }


    // ---------------------------------------------------------------
    // PRIVATE
    // ---------------------------------------------------------------

    private enum Move { None, Approach, Retreat, StrafeLeft, StrafeRight }

    private struct Weights
    {
        public float approach, retreat, strafe, idle, attack, kick, block, dodge, react;
    }

    // order used by the weighted random pick
    private const int cApproach = 0;
    private const int cRetreat = 1;
    private const int cStrafeLeft = 2;
    private const int cStrafeRight = 3;
    private const int cIdle = 4;
    private const int cAttack = 5;
    private const int cKick = 6;
    private const int cBlock = 7;
    private const int cDodge = 8;
    private readonly float[] choiceWeights = new float[9];

    private int health;
    private bool dead;

    private FakePlayerStyle currentStyle;
    private int spamAttackType = 1;
    private float styleTimer;

    private bool isAttacking;
    private bool isBlocking;
    private bool isDodging;
    private int attackType;
    private float attackTimer;
    private float currentAttackDuration;
    private float currentAttackReach;
    private int currentAttackDamage;
    private bool hitResolved;

    private float blockTimer;
    private float dodgeTimer;
    private Vector3 dodgeDirection;

    private float swordCooldownTimer;
    private float dodgeCooldownTimer;
    private float stunTimer;
    private float thinkTimer;
    private float retreatBurstTimer;

    private Move currentMove = Move.None;
    private float moveTimer;

    private Vector3 arenaCenter;

    private Func<bool> targetThreatening;

    private Renderer cachedRenderer;
    private MaterialPropertyBlock block;
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");


    // ---------------------------------------------------------------
    // SETUP
    // ---------------------------------------------------------------

    private void Awake()
    {
        Rigidbody body = GetComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;

        cachedRenderer = GetComponentInChildren<Renderer>();
        block = new MaterialPropertyBlock();

        arenaCenter = transform.position;

        health = maxHealth;
        currentStyle = style;
        PickSpamType();
    }

    /// Who the bot fights (the boss).
    public void SetTarget(Transform newTarget)
    {
        target = newTarget;
    }

    /// Optional. Return true while the target is doing something dangerous (swinging a sword).
    /// The bot then may block or dodge, depending on its style.
    public void SetThreatSource(Func<bool> threatSource)
    {
        targetThreatening = threatSource;
    }

    /// The bot stays inside this circle.
    public void SetArena(Vector3 center, float radius)
    {
        arenaCenter = center;
        arenaRadius = radius;
    }

    public void SetStyle(FakePlayerStyle newStyle)
    {
        style = newStyle;
        currentStyle = newStyle;
        PickSpamType();
    }

    /// Call this at the start of every training episode.
    public void ResetBot(Vector3 position, Quaternion rotation)
    {
        transform.SetPositionAndRotation(position, rotation);

        health = maxHealth;
        dead = false;

        ClearActions();

        swordCooldownTimer = 0f;
        dodgeCooldownTimer = 0f;
        stunTimer = 0f;
        retreatBurstTimer = 0f;
        thinkTimer = Random.Range(thinkMinTime, thinkMaxTime);
        styleTimer = styleSwitchInterval;

        if (randomStyleOnReset)
        {
            currentStyle = (FakePlayerStyle)Random.Range(0, 6);
        }
        else
        {
            currentStyle = style;
        }

        PickSpamType();
    }


    // ---------------------------------------------------------------
    // UPDATE
    // ---------------------------------------------------------------

    private void Update()
    {
        if (dead)
        {
            UpdateColor();
            return;
        }

        float dt = Time.deltaTime;

        TickTimers(dt);

        if (!isDodging)
            FaceTarget(dt);

        if (stunTimer > 0f)
        {
            // staggered: cannot do anything
        }
        else if (isDodging)
        {
            TickDodge(dt);
        }
        else if (isAttacking)
        {
            TickAttack(dt);
        }
        else if (isBlocking)
        {
            TickBlock(dt);
        }
        else
        {
            TickMove(dt);

            thinkTimer -= dt;

            if (thinkTimer <= 0f)
                Think();
        }

        ClampToArena();

        TickStyleSwitch(dt);

        UpdateColor();
    }

    private void TickTimers(float dt)
    {
        if (swordCooldownTimer > 0f) swordCooldownTimer -= dt;
        if (dodgeCooldownTimer > 0f) dodgeCooldownTimer -= dt;
        if (stunTimer > 0f) stunTimer -= dt;
        if (retreatBurstTimer > 0f) retreatBurstTimer -= dt;
    }


    // ---------------------------------------------------------------
    // THINKING (pick the next action)
    // ---------------------------------------------------------------

    private void Think()
    {
        thinkTimer = Random.Range(thinkMinTime, thinkMaxTime);

        float dist = DistanceToTarget();
        Weights w = GetWeights(currentStyle);

        // Hit-and-run: after a swing, back off for a moment.
        if (retreatBurstTimer > 0f)
        {
            float r = Random.value;

            if (r < 0.7f)
                StartMove(Move.Retreat);
            else if (r < 0.85f)
                StartMove(Move.StrafeLeft);
            else
                StartMove(Move.StrafeRight);

            return;
        }

        // React to danger.
        bool threatened =
            targetThreatening != null &&
            dist < threatDistance &&
            targetThreatening();

        if (threatened && Random.value < w.react)
        {
            float blockWeight = w.block;
            float dodgeWeight = dodgeCooldownTimer <= 0f ? w.dodge : 0f;
            float total = blockWeight + dodgeWeight;

            if (total > 0f)
            {
                if (Random.value * total < blockWeight)
                    StartBlock();
                else
                    StartDodge();

                return;
            }
        }

        bool inSwordReach = dist <= swordReach + 0.3f;
        bool inKickReach = dist <= kickReach + 0.3f;

        choiceWeights[cApproach] = w.approach * (dist > swordReach ? 1f : 0.15f);
        choiceWeights[cRetreat] = w.retreat * (dist < 3.5f ? 1f : 0.3f);
        choiceWeights[cStrafeLeft] = w.strafe * 0.5f;
        choiceWeights[cStrafeRight] = w.strafe * 0.5f;
        choiceWeights[cIdle] = w.idle;
        choiceWeights[cAttack] = swordCooldownTimer > 0f ? 0f : (inSwordReach ? w.attack : w.attack * 0.08f);
        choiceWeights[cKick] = (swordCooldownTimer > 0f || !inKickReach) ? 0f : w.kick;
        choiceWeights[cBlock] = w.block * 0.5f;
        choiceWeights[cDodge] = dodgeCooldownTimer > 0f ? 0f : w.dodge * 0.5f;

        switch (PickWeighted())
        {
            case cApproach: StartMove(Move.Approach); break;
            case cRetreat: StartMove(Move.Retreat); break;
            case cStrafeLeft: StartMove(Move.StrafeLeft); break;
            case cStrafeRight: StartMove(Move.StrafeRight); break;
            case cIdle: currentMove = Move.None; break;
            case cAttack: StartAttack(false); break;
            case cKick: StartAttack(true); break;
            case cBlock: StartBlock(); break;
            case cDodge: StartDodge(); break;
        }
    }

    private int PickWeighted()
    {
        float total = 0f;

        for (int i = 0; i < choiceWeights.Length; i++)
            total += choiceWeights[i];

        if (total <= 0f)
            return cIdle;

        float roll = Random.value * total;

        for (int i = 0; i < choiceWeights.Length; i++)
        {
            roll -= choiceWeights[i];

            if (roll <= 0f)
                return i;
        }

        return cIdle;
    }

    private Weights GetWeights(FakePlayerStyle s)
    {
        Weights w = new Weights();

        switch (s)
        {
            case FakePlayerStyle.Aggressive:
                w.approach = 4f; w.retreat = 0.2f; w.strafe = 0.6f; w.idle = 0.2f;
                w.attack = 5f; w.kick = 0.6f; w.block = 0.3f; w.dodge = 0.5f; w.react = 0.15f;
                break;

            case FakePlayerStyle.Defensive:
                w.approach = 1f; w.retreat = 2f; w.strafe = 1.5f; w.idle = 1f;
                w.attack = 1.5f; w.kick = 0.3f; w.block = 3f; w.dodge = 1.5f; w.react = 0.8f;
                break;

            case FakePlayerStyle.Balanced:
                w.approach = 2f; w.retreat = 1f; w.strafe = 1f; w.idle = 0.7f;
                w.attack = 2.5f; w.kick = 0.4f; w.block = 1f; w.dodge = 1f; w.react = 0.4f;
                break;

            case FakePlayerStyle.Spammer:
                w.approach = 3f; w.retreat = 0.1f; w.strafe = 0.2f; w.idle = 0.1f;
                w.attack = 6f; w.kick = 0f; w.block = 0.1f; w.dodge = 0.1f; w.react = 0.05f;
                break;

            case FakePlayerStyle.HitAndRun:
                w.approach = 2.5f; w.retreat = 1f; w.strafe = 1f; w.idle = 0.3f;
                w.attack = 3f; w.kick = 0.3f; w.block = 0.3f; w.dodge = 1.2f; w.react = 0.5f;
                break;

            default:
                w.approach = 1f; w.retreat = 1f; w.strafe = 1f; w.idle = 1f;
                w.attack = 1f; w.kick = 1f; w.block = 1f; w.dodge = 1f; w.react = 0.3f;
                break;
        }

        return w;
    }


    // ---------------------------------------------------------------
    // MOVE
    // ---------------------------------------------------------------

    private void StartMove(Move move)
    {
        currentMove = move;
        moveTimer = Random.Range(0.3f, 0.8f);
    }

    private void TickMove(float dt)
    {
        if (currentMove == Move.None || target == null)
            return;

        moveTimer -= dt;

        if (moveTimer <= 0f)
        {
            currentMove = Move.None;
            return;
        }

        Vector3 toTarget = FlatDirectionToTarget();
        Vector3 direction = Vector3.zero;

        switch (currentMove)
        {
            case Move.Approach:
                // stop walking when already in sword reach
                if (DistanceToTarget() > swordReach * 0.8f)
                    direction = toTarget;
                break;

            case Move.Retreat:
                direction = -toTarget;
                break;

            case Move.StrafeLeft:
                direction = Vector3.Cross(Vector3.up, toTarget);
                break;

            case Move.StrafeRight:
                direction = -Vector3.Cross(Vector3.up, toTarget);
                break;
        }

        transform.position += direction.normalized * moveSpeed * dt;
    }


    // ---------------------------------------------------------------
    // ATTACK
    // ---------------------------------------------------------------

    private void StartAttack(bool kick)
    {
        ClearActions();

        isAttacking = true;
        attackTimer = 0f;
        hitResolved = false;

        if (kick)
        {
            attackType = 4;
            currentAttackDuration = kickDuration;
            currentAttackReach = kickReach;
            currentAttackDamage = kickDamage;
        }
        else
        {
            attackType = currentStyle == FakePlayerStyle.Spammer
                ? spamAttackType
                : Random.Range(1, 4);

            currentAttackDuration = swordDuration;
            currentAttackReach = swordReach;
            currentAttackDamage = swordDamage;
        }
    }

    private void TickAttack(float dt)
    {
        attackTimer += dt;

        if (!hitResolved && attackTimer >= currentAttackDuration * hitMoment)
        {
            hitResolved = true;

            ResolveHit();
        }

        if (attackTimer >= currentAttackDuration)
        {
            isAttacking = false;

            swordCooldownTimer = swordCooldown;

            if (currentStyle == FakePlayerStyle.HitAndRun)
                retreatBurstTimer = Random.Range(0.8f, 1.5f);
        }
    }

    private void ResolveHit()
    {
        bool inRange = false;

        if (target != null)
        {
            Vector3 toTarget = target.position - transform.position;
            toTarget.y = 0f;

            if (toTarget.magnitude <= currentAttackReach)
            {
                float angle = Vector3.Angle(transform.forward, toTarget);

                inRange = angle <= hitAngle;
            }
        }

        if (AttackSwung != null)
            AttackSwung(attackType, inRange);

        if (inRange)
        {
            IDamageable victim = target.GetComponentInParent<IDamageable>();

            if (victim != null)
                victim.TakeDamage(currentAttackDamage);
        }
    }


    // ---------------------------------------------------------------
    // BLOCK
    // ---------------------------------------------------------------

    private void StartBlock()
    {
        ClearActions();

        isBlocking = true;
        blockTimer = Random.Range(blockMinTime, blockMaxTime);
    }

    private void TickBlock(float dt)
    {
        blockTimer -= dt;

        if (blockTimer <= 0f)
            isBlocking = false;
    }


    // ---------------------------------------------------------------
    // DODGE
    // ---------------------------------------------------------------

    private void StartDodge()
    {
        ClearActions();

        isDodging = true;
        dodgeTimer = dodgeDuration;
        dodgeCooldownTimer = dodgeCooldown;

        Vector3 toTarget = FlatDirectionToTarget();

        float r = Random.value;

        if (r < 0.4f)
            dodgeDirection = -toTarget;
        else if (r < 0.7f)
            dodgeDirection = Vector3.Cross(Vector3.up, toTarget);
        else
            dodgeDirection = -Vector3.Cross(Vector3.up, toTarget);
    }

    private void TickDodge(float dt)
    {
        dodgeTimer -= dt;

        transform.position += dodgeDirection.normalized * dodgeSpeed * dt;

        if (dodgeTimer <= 0f)
            isDodging = false;
    }


    // ---------------------------------------------------------------
    // GETTING HIT
    // ---------------------------------------------------------------

    public void TakeDamage(int damage)
    {
        if (dead || damage <= 0)
            return;

        // dodge = no damage
        if (isDodging)
        {
            if (HitDodged != null)
                HitDodged();

            return;
        }

        bool blocked = isBlocking;

        int taken = blocked
            ? Mathf.Max(1, Mathf.RoundToInt(damage * blockTakenMultiplier))
            : damage;

        health = Mathf.Max(0, health - taken);

        if (Damaged != null)
            Damaged(taken, blocked);

        if (health <= 0)
        {
            dead = true;

            ClearActions();

            if (Died != null)
                Died();

            return;
        }

        // an unblocked hit staggers the bot and cancels its action
        if (!blocked)
        {
            ClearActions();

            stunTimer = hitStunTime;
        }
    }


    // ---------------------------------------------------------------
    // HELPERS
    // ---------------------------------------------------------------

    private void ClearActions()
    {
        isAttacking = false;
        isBlocking = false;
        isDodging = false;
        currentMove = Move.None;
    }

    private void PickSpamType()
    {
        spamAttackType = Random.Range(1, 4);
    }

    private void TickStyleSwitch(float dt)
    {
        if (styleSwitchInterval <= 0f)
            return;

        styleTimer -= dt;

        if (styleTimer > 0f)
            return;

        styleTimer = styleSwitchInterval;

        FakePlayerStyle next = currentStyle;

        // pick a different style
        for (int i = 0; i < 8 && next == currentStyle; i++)
            next = (FakePlayerStyle)Random.Range(0, 6);

        currentStyle = next;

        PickSpamType();
    }

    private float DistanceToTarget()
    {
        if (target == null)
            return 999f;

        Vector3 diff = target.position - transform.position;
        diff.y = 0f;

        return diff.magnitude;
    }

    private Vector3 FlatDirectionToTarget()
    {
        if (target == null)
            return transform.forward;

        Vector3 diff = target.position - transform.position;
        diff.y = 0f;

        if (diff.sqrMagnitude < 0.0001f)
            return transform.forward;

        return diff.normalized;
    }

    private void FaceTarget(float dt)
    {
        if (target == null)
            return;

        Vector3 direction = FlatDirectionToTarget();

        Quaternion look = Quaternion.LookRotation(direction);

        transform.rotation = Quaternion.Slerp(transform.rotation, look, turnSpeed * dt);
    }

    private void ClampToArena()
    {
        if (arenaRadius <= 0f)
            return;

        Vector3 offset = transform.position - arenaCenter;
        offset.y = 0f;

        if (offset.magnitude > arenaRadius)
        {
            Vector3 clamped = arenaCenter + offset.normalized * arenaRadius;
            clamped.y = transform.position.y;

            transform.position = clamped;
        }
    }

    private void UpdateColor()
    {
        if (!colorByState || cachedRenderer == null)
            return;

        Color c = Color.white;

        if (dead) c = Color.gray;
        else if (stunTimer > 0f) c = Color.magenta;
        else if (isDodging) c = Color.yellow;
        else if (isBlocking) c = Color.cyan;
        else if (isAttacking) c = Color.red;

        cachedRenderer.GetPropertyBlock(block);
        block.SetColor(BaseColorId, c);
        block.SetColor(ColorId, c);
        cachedRenderer.SetPropertyBlock(block);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, swordReach);

        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(Application.isPlaying ? arenaCenter : transform.position, arenaRadius);
    }
}
