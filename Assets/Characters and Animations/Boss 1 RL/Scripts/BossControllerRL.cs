using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// RL COPY of BossController. Types live in namespace BossRL so they do not clash with the original Boss 1.
namespace BossRL
{

public enum BossState
{
    Idle,
    Taunting,
    Chasing,
    RunAttacking,
    Attacking,
    Blocking,
    Recovering,
    Hit,
    Dead,
    Dodging
}

public enum BossAttackType
{
    Attack1,
    Attack2,
    Attack3
}

[Serializable]
public class BossAnimatorParams
{
    public string speedParam = "Speed";

    public string attack1Trigger = "Attack1";
    public string attack2Trigger = "Attack2";
    public string attack3Trigger = "Attack3";
    public string runAttackTrigger = "RunAttack";

    public string hitTrigger = "Hit";
    public string blockTrigger = "Block";
    public string blockReactionTrigger = "BlockReaction";

    public string tauntTrigger = "Taunt";

    public string dodgeDiveTrigger = "DodgeDive";

    public string deadBool = "Dead";
}


[RequireComponent(typeof(Animator))]
[RequireComponent(typeof(NavMeshAgent))]
public class BossControllerRL : MonoBehaviour, IRLBossBody
{
    // =========================================================
    // REFERENCES
    // =========================================================

    [Header("References")]
    [SerializeField] private Transform player;
    [SerializeField] private BossWeaponCollider weaponCollider;


    // =========================================================
    // DETECTION
    // =========================================================

    [Header("Detection")]
    [SerializeField] private float detectionRange = 15f;

    [SerializeField] private float attackRange = 2.2f;

    [SerializeField] private float runAttackRange = 6f;

    [SerializeField] private float returnDistance = 0.5f;


    // =========================================================
    // MOVEMENT
    // =========================================================

    [Header("Movement")]
    [SerializeField] private float runSpeed = 3.5f;

    [SerializeField] private float acceleration = 8f;

    [SerializeField] private float maxAcceleration = 10f;

    [SerializeField] private float turnSpeed = 8f;


    // =========================================================
    // TIMING
    // =========================================================

    [Header("Timing")]
    [SerializeField] private float tauntDuration = 2f;

    [SerializeField] private float minTimeBetweenAttacks = 0.5f;

    [SerializeField] private float attackCooldown = 2.2f;

    [SerializeField] private float recoveryTime = 1f;

    [SerializeField] private float hitReactionDuration = 0.6f;

    [Tooltip("How long the boss is dazed when the player's shield blocks his sword (sword blowback).")]
    [SerializeField] private float blockReactionDuration = 0.6f;

    [SerializeField] private float knockbackDistance = 0.8f;

    [SerializeField] private float knockbackDuration = 0.2f;

    [SerializeField] private float runAttackDuration = 4f;

    [Tooltip("How long into the Run Attack the boss keeps physically closing distance, before planting for the strike/recovery. Should match when the sword actually hits the ground in the clip - shorter than Run Attack Duration.")]
    [SerializeField] private float runAttackMoveDuration = 1.2f;

    [SerializeField] private float maxAttackLockDuration = 5f;


    // =========================================================
    // BLOCK
    // =========================================================

    [Header("Block")]
    [Range(0f, 1f)]
    [SerializeField] private float blockChance = 0.35f;

    [SerializeField] private float blockCooldown = 1.5f;

    [SerializeField] private float blockAttackDelay = 0.1f;


    // =========================================================
    // RL CONTROL
    // =========================================================

    [Header("RL control (set by BossRLAgent)")]
    [Tooltip("ON = the AI brain (BossRLAgent) decides what to do. OFF = the normal scripted boss.")]
    [SerializeField] private bool externalControl = false;

    [Tooltip("How long the boss stays in the block pose when the AI chooses Block.")]
    [SerializeField] private float rlBlockLock = 1.2f;

    [Header("RL dodge (dive to the left or right)")]
    [Tooltip("How long one dodge lasts, in seconds.")]
    [SerializeField] private float dodgeDuration = 0.8f;

    [Tooltip("How far the boss dives, in meters.")]
    [SerializeField] private float dodgeDistance = 3.5f;

    [Tooltip("Seconds at the start of the dive during which the boss cannot be hurt.")]
    [SerializeField] private float dodgeInvulnerableTime = 0.45f;

    [Tooltip("Seconds before the boss may dodge again.")]
    [SerializeField] private float dodgeCooldown = 2f;

    [Header("RL poise (stops stun-lock)")]
    [Tooltip("After the boss is staggered by a hit it cannot be staggered again for this many seconds. It still takes the damage, but it can act (attack, dodge, block) instead of being locked by a spamming player.")]
    [SerializeField] private float staggerImmunity = 1.5f;

    [Header("RL attack timing")]
    [Tooltip("Recovery time after an attack in RL mode (the scripted boss uses Recovery Time).")]
    [SerializeField] private float rlRecoveryTime = 0.35f;


    // =========================================================
    // ANIMATOR
    // =========================================================

    private readonly BossAnimatorParams paramNames =
        new BossAnimatorParams();


    // =========================================================
    // EVENTS
    // =========================================================

    public event Action BossFightStarted;
    public event Action BossFightEnded;

    public BossState State => state;


    // =========================================================
    // PRIVATE
    // =========================================================

    private NavMeshAgent agent;

    private Animator animator;

    private BossHealthRL bossHealth;

    private HashSet<int> validParamHashes;

    private BossState state;

    private bool hasEngaged;

    private bool returningToStart;

    private float nextAttackAllowedTime;

    private float nextBlockAllowedTime;

    private float lockStartTime;

    private float lockDuration;

    private Vector3 originalPosition;

    private bool recoveringFromBlock;

    private Coroutine knockbackCoroutine;


    // =========================================================
    // RUN ATTACK
    // =========================================================

    private Vector3 runAttackTargetPosition;

    private bool hasRunAttackTarget;


    // =========================================================
    // AWAKE
    // =========================================================

    private void Awake()
    {
        agent =
            GetComponent<NavMeshAgent>();

        animator =
            GetComponent<Animator>();

        bossHealth =
            GetComponent<BossHealthRL>();


        // NavMeshAgent controls position.
        // BossController controls rotation.

        agent.updatePosition = true;

        agent.updateRotation = false;

        agent.speed = runSpeed;

        agent.acceleration =
            Mathf.Clamp(
                acceleration,
                0.1f,
                maxAcceleration
            );

        agent.angularSpeed = 0f;

        agent.autoBraking = true;

        agent.stoppingDistance =
            Mathf.Max(
                0.1f,
                attackRange * 0.8f
            );


        originalPosition =
            transform.position;


        CacheValidAnimatorParams();

        FindPlayer();

        state =
            BossState.Idle;


        if (!agent.isOnNavMesh)
        {
            NavMeshHit hit;

            if (NavMesh.SamplePosition(
                transform.position,
                out hit,
                5f,
                NavMesh.AllAreas))
            {
                agent.Warp(
                    hit.position
                );
            }
            else
            {
                Debug.LogError(
                    "BossController: Boss is NOT on a NavMesh!"
                );
            }
        }
    }


    // =========================================================
    // UPDATE
    // =========================================================

    private void Update()
    {
        if (state == BossState.Dead)
            return;


        if (player == null)
        {
            FindPlayer();

            return;
        }


        switch (state)
        {
            case BossState.Idle:

                if (externalControl)
                {
                    state = BossState.Chasing;
                }
                else
                {
                    TickIdle();
                }

                break;


            case BossState.Taunting:

                TickTaunting();

                break;


            case BossState.Chasing:

                if (externalControl)
                {
                    TickExternalFree();
                }
                else
                {
                    TickChasing();
                }

                break;


            case BossState.RunAttacking:

                TickRunAttacking();

                break;


            case BossState.Attacking:

                TickAttacking();

                break;


            case BossState.Blocking:

                TickBlocking();

                break;


            case BossState.Recovering:

                TickRecovering();

                break;


            case BossState.Hit:

                TickHit();

                break;


            case BossState.Dodging:

                TickDodging();

                break;
        }


        UpdateAnimatorSpeed();
    }


    // =========================================================
    // IDLE
    // =========================================================

    private void TickIdle()
    {
        StopMovement();

        FacePlayer();


        float distance =
            HorizontalDistance(
                transform.position,
                player.position
            );


        if (distance <= detectionRange)
        {
            // This is the FIRST moment
            // the player enters detection range.

            RaiseFightStarted();

            StartTaunt();
        }
    }


    // =========================================================
    // START FIGHT
    // =========================================================

    private void RaiseFightStarted()
    {
        if (hasEngaged)
            return;


        hasEngaged = true;


        // =====================================================
        // SHOW BOSS HEALTH BAR
        // =====================================================

        if (bossHealth != null)
        {
            bossHealth.ShowHealthBar();
        }


        // =====================================================
        // EVENT
        // =====================================================

        BossFightStarted?.Invoke();
    }


    // =========================================================
    // TAUNT
    // =========================================================

    private void StartTaunt()
    {
        StopMovement();

        state =
            BossState.Taunting;

        BeginLock(
            tauntDuration
        );

        SafeSetTrigger(
            paramNames.tauntTrigger
        );
    }


    private void TickTaunting()
    {
        StopMovement();

        FacePlayer();


        if (Time.time - lockStartTime >= lockDuration)
        {
            state =
                BossState.Chasing;
        }
    }


    // =========================================================
    // CHASING
    // =========================================================

    private void TickChasing()
    {
        if (player == null)
            return;


        if (returningToStart)
        {
            TickReturning();

            return;
        }


        float distance =
            HorizontalDistance(
                transform.position,
                player.position
            );


        // PLAYER ESCAPED

        if (distance > detectionRange)
        {
            StartReturning();

            return;
        }


        // MELEE RANGE

        if (distance <= attackRange)
        {
            StopMovement();

            FacePlayer();

            TryStartMeleeAttack();

            return;
        }


        // RUN ATTACK RANGE

        if (distance <= runAttackRange &&
            Time.time >= nextAttackAllowedTime)
        {
            StartRunAttack();

            return;
        }


        // NORMAL CHASE

        MoveTowardsPlayer();
    }


    // =========================================================
    // MOVE TOWARDS PLAYER
    // =========================================================

    private void MoveTowardsPlayer()
    {
        if (agent == null ||
            !agent.enabled ||
            !agent.isOnNavMesh ||
            player == null)
        {
            return;
        }


        agent.isStopped = false;

        agent.speed = runSpeed;

        agent.acceleration =
            Mathf.Clamp(
                acceleration,
                0.1f,
                maxAcceleration
            );


        Vector3 targetPosition =
            player.position;


        NavMeshHit hit;


        if (NavMesh.SamplePosition(
            targetPosition,
            out hit,
            2f,
            NavMesh.AllAreas))
        {
            targetPosition =
                hit.position;
        }


        agent.SetDestination(
            targetPosition
        );


        ClampAgentVelocity();


        Vector3 movementDirection =
            agent.velocity;

        movementDirection.y = 0f;


        if (movementDirection.sqrMagnitude > 0.01f)
        {
            Quaternion targetRotation =
                Quaternion.LookRotation(
                    movementDirection.normalized
                );


            transform.rotation =
                Quaternion.Slerp(
                    transform.rotation,
                    targetRotation,
                    turnSpeed *
                    Time.deltaTime
                );
        }
    }


    // =========================================================
    // STOP
    // =========================================================

    private void StopMovement()
    {
        if (agent == null ||
            !agent.enabled ||
            !agent.isOnNavMesh)
        {
            return;
        }


        agent.isStopped = true;

        agent.ResetPath();

        agent.velocity =
            Vector3.zero;
    }


    // =========================================================
    // SPEED
    // =========================================================

    private void UpdateAnimatorSpeed()
    {
        float speed = 0f;


        if (externalControl)
        {
            SafeSetFloat(
                paramNames.speedParam,
                state == BossState.Chasing ? rlCurrentSpeed : 0f
            );

            // 4-direction movement: the animator blends forward / back / left / right clips (RL Locomotion state).
            bool moving = state == BossState.Chasing && rlCurrentSpeed > 0.01f;

            float step = 6f * Time.deltaTime;

            rlAnimX = Mathf.MoveTowards(rlAnimX, moving ? rlStrafe : 0f, step);

            rlAnimY = Mathf.MoveTowards(rlAnimY, moving ? rlForward : 0f, step);

            SafeSetFloat("MoveX", rlAnimX);

            SafeSetFloat("MoveY", rlAnimY);

            animator.speed = 1f;

            return;
        }


        if (state == BossState.Chasing ||
            state == BossState.RunAttacking)
        {
            if (agent != null &&
                agent.enabled &&
                agent.isOnNavMesh &&
                !agent.isStopped)
            {
                speed =
                    agent.velocity.magnitude;
            }
        }


        SafeSetFloat(
            paramNames.speedParam,
            speed
        );
    }


    // =========================================================
    // VELOCITY
    // =========================================================

    private void ClampAgentVelocity()
    {
        if (agent == null ||
            !agent.enabled ||
            !agent.isOnNavMesh)
        {
            return;
        }


        float maxSpeed =
            agent.speed;


        Vector3 velocity =
            agent.velocity;


        if (velocity.magnitude > maxSpeed)
        {
            agent.velocity =
                velocity.normalized *
                maxSpeed;
        }
    }


    // =========================================================
    // MELEE ATTACK
    // =========================================================

    private void TryStartMeleeAttack()
    {
        if (Time.time < nextAttackAllowedTime)
            return;


        BossAttackType attack =
            (BossAttackType)
            UnityEngine.Random.Range(
                0,
                3
            );


        StartMeleeAttack(
            attack
        );
    }


    private void StartMeleeAttack(
        BossAttackType type)
    {
        rlAttackAnimStarted = false;

        rlAttackStartHash = animator != null ? animator.GetCurrentAnimatorStateInfo(0).shortNameHash : 0;

        StopMovement();

        FacePlayer();


        state =
            BossState.Attacking;


        recoveringFromBlock = false;


        BeginLock(
            maxAttackLockDuration
        );


        nextAttackAllowedTime =
            Time.time +
            Mathf.Max(
                attackCooldown,
                minTimeBetweenAttacks
            );


        switch (type)
        {
            case BossAttackType.Attack1:

                SafeSetTrigger(
                    paramNames.attack1Trigger
                );

                break;


            case BossAttackType.Attack2:

                SafeSetTrigger(
                    paramNames.attack2Trigger
                );

                break;


            case BossAttackType.Attack3:

                SafeSetTrigger(
                    paramNames.attack3Trigger
                );

                break;
        }
    }


    // =========================================================
    // ATTACKING
    // =========================================================

    private void TickAttacking()
    {
        if (externalControl)
            TickRlAttackAnimation();

        StopMovement();

        FacePlayer();


        if (Time.time - lockStartTime >= lockDuration)
        {
            AttackFinished();
        }
    }

// RL mode: the attack ends when the sword's damage window is over, not after the 5 second safety timer.
    private void TickRlAttackAnimation()
    {
        if (animator == null || state != BossState.Attacking)
            return;

        AnimatorStateInfo info = animator.GetCurrentAnimatorStateInfo(0);

        if (!rlAttackAnimStarted)
        {
            // wait until the animator has left the old state and entered the attack
            if (!animator.IsInTransition(0) && info.shortNameHash != rlAttackStartHash)
            {
                rlAttackAnimStarted = true;

                rlAttackStateHash = info.shortNameHash;

                rlAttackStateTime0 = Time.time;

                // the last moment the sword matters = the last DisableWeapon / AttackFinished event of the clip
                float lastEvent = 0f;

                AnimatorClipInfo[] clipInfo = animator.GetCurrentAnimatorClipInfo(0);

                if (clipInfo.Length > 0 && clipInfo[0].clip != null)
                {
                    AnimationClip clip = clipInfo[0].clip;

                    foreach (AnimationEvent ev in clip.events)
                    {
                        if (ev.functionName == "DisableWeapon" || ev.functionName == "AttackFinished")
                            lastEvent = Mathf.Max(lastEvent, ev.time);
                    }

                    if (lastEvent <= 0f)
                        lastEvent = clip.length * 0.7f;
                }
                else
                {
                    lastEvent = 0.9f;
                }

                rlAttackEndTime = lastEvent / Mathf.Max(0.1f, Mathf.Abs(info.speed)) + RlAttackEndMargin;
            }
            else if (Time.time - lockStartTime > RlAttackStartTimeout)
            {
                // the attack animation never started: do not stay locked
                AttackFinished();
            }

            return;
        }

        if (info.shortNameHash != rlAttackStateHash || Time.time - rlAttackStateTime0 >= rlAttackEndTime)
            AttackFinished();
    }



    // =========================================================
    // ATTACK FINISHED
    // =========================================================

    public void AttackFinished()
    {
        if (state != BossState.Attacking)
            return;


        DisableWeapon();

        StopMovement();


        state =
            BossState.Recovering;


        recoveringFromBlock = false;


        BeginLock(
            recoveryTime
        );
    }


    // =========================================================
    // RUN ATTACK
    // =========================================================

    private void StartRunAttack()
    {
        if (player == null)
            return;


        runAttackTargetPosition =
            player.position;


        NavMeshHit hit;


        if (NavMesh.SamplePosition(
            runAttackTargetPosition,
            out hit,
            2f,
            NavMesh.AllAreas))
        {
            runAttackTargetPosition =
                hit.position;
        }


        hasRunAttackTarget = true;


        state =
            BossState.RunAttacking;


        recoveringFromBlock = false;


        BeginLock(
            runAttackDuration
        );


        nextAttackAllowedTime =
            Time.time +
            Mathf.Max(
                attackCooldown,
                minTimeBetweenAttacks
            );


        if (agent != null &&
            agent.enabled &&
            agent.isOnNavMesh)
        {
            agent.speed =
                runSpeed;


            agent.acceleration =
                Mathf.Clamp(
                    acceleration,
                    0.1f,
                    maxAcceleration
                );


            agent.isStopped = false;


            agent.SetDestination(
                runAttackTargetPosition
            );
        }


        SafeSetTrigger(
            paramNames.runAttackTrigger
        );
    }


    // =========================================================
    // RUN ATTACK UPDATE
    // =========================================================

    private void TickRunAttacking()
    {
        if (!hasRunAttackTarget)
        {
            RunAttackFinished();

            return;
        }


        if (agent == null ||
            !agent.enabled ||
            !agent.isOnNavMesh)
        {
            RunAttackFinished();

            return;
        }


        bool stillClosingDistance =
            (Time.time - lockStartTime) < runAttackMoveDuration;


        if (stillClosingDistance)
        {
            agent.isStopped = false;

            agent.speed =
                runSpeed;


            if (player != null)
            {
                runAttackTargetPosition = player.position;

                NavMeshHit trackHit;

                if (NavMesh.SamplePosition(
                    runAttackTargetPosition,
                    out trackHit,
                    2f,
                    NavMesh.AllAreas))
                {
                    runAttackTargetPosition = trackHit.position;
                }
            }


            agent.SetDestination(
                runAttackTargetPosition
            );


            ClampAgentVelocity();


            Vector3 movementDirection =
                agent.velocity;

            movementDirection.y = 0f;


            if (movementDirection.sqrMagnitude > 0.01f)
            {
                Quaternion targetRotation =
                    Quaternion.LookRotation(
                        movementDirection.normalized
                    );


                transform.rotation =
                    Quaternion.Slerp(
                        transform.rotation,
                        targetRotation,
                        turnSpeed *
                        Time.deltaTime
                    );
            }


            if (!agent.pathPending &&
                agent.remainingDistance <= attackRange)
            {
                RunAttackFinished();

                return;
            }
        }
        else
        {
            // Move window elapsed - the clip is planting the sword /
            // recovering now, so stop translating outright instead of
            // continuing to chase a distance target.
            StopMovement();
        }


        if (Time.time - lockStartTime >= lockDuration)
        {
            RunAttackFinished();
        }
    }


    // =========================================================
    // RUN ATTACK FINISHED
    // =========================================================

    public void RunAttackFinished()
    {
        if (state != BossState.RunAttacking)
            return;


        hasRunAttackTarget = false;


        DisableWeapon();

        StopMovement();


        state =
            BossState.Recovering;


        recoveringFromBlock = false;


        BeginLock(
            recoveryTime
        );
    }


    // =========================================================
    // BLOCK
    // =========================================================

    public bool TryBlock()
    {
        if (state == BossState.Dead)
            return false;


        if (state == BossState.Blocking)
            return !externalControl || rlBlockAnimStarted;


        // RL mode: the AI chooses when to block, never a random roll.
        if (externalControl)
            return false;


        if (Time.time < nextBlockAllowedTime)
            return false;


        if (UnityEngine.Random.value > blockChance)
            return false;


        DisableWeapon();

        StopMovement();

        if (agent != null && agent.enabled && agent.isOnNavMesh)
        {
            agent.updatePosition = false;
        }


        state =
            BossState.Blocking;


        recoveringFromBlock = false;


        nextBlockAllowedTime =
            Time.time +
            blockCooldown;


        BeginLock(2f);


        SafeSetTrigger(
            paramNames.blockTrigger
        );


        return true;
    }


    // =========================================================
    // BLOCKING
    // =========================================================

    private void TickBlocking()
    {
        if (externalControl)
            TickRlBlockAnimation();

        StopMovement();

        FacePlayer();


        if (Time.time - lockStartTime >= lockDuration)
        {
            BlockFinished();
        }
    }

// RL mode: follow the animator so the boss is never immune while it is NOT visibly blocking.
    private void TickRlBlockAnimation()
    {
        if (animator == null || state != BossState.Blocking)
            return;

        AnimatorStateInfo info = animator.GetCurrentAnimatorStateInfo(0);

        if (!rlBlockAnimStarted)
        {
            // wait until the animator has left the old state and entered the block pose
            if (!animator.IsInTransition(0) && info.shortNameHash != rlBlockStartHash)
            {
                rlBlockAnimStarted = true;

                rlBlockStateHash = info.shortNameHash;
            }
            else if (Time.time - lockStartTime > RlBlockStartTimeout)
            {
                // the block pose never started: do not stay "blocking" invisibly
                BlockFinished();
            }

            return;
        }

        // the block pose is over (animator moved on, or the clip finished)
        if (info.shortNameHash != rlBlockStateHash || (!info.loop && info.normalizedTime >= 0.95f))
            BlockFinished();
    }



    // =========================================================
    // BLOCK FINISHED
    // =========================================================

    public void BlockFinished()
    {
        if (state != BossState.Blocking)
            return;


        if (agent != null && agent.enabled && agent.isOnNavMesh)
        {
            agent.updatePosition = true;
        }


        DisableWeapon();

        StopMovement();


        recoveringFromBlock = true;


        state =
            BossState.Recovering;


        BeginLock(
            blockAttackDelay
        );
    }


    // =========================================================
    // RECOVERY
    // =========================================================

    private void TickRecovering()
    {
        StopMovement();

        FacePlayer();


        if (Time.time - lockStartTime < lockDuration)
            return;


        if (recoveringFromBlock && !externalControl)
        {
            recoveringFromBlock = false;


            float distanceToPlayer =
                player != null
                    ? HorizontalDistance(
                        transform.position,
                        player.position
                    )
                    : Mathf.Infinity;


            if (distanceToPlayer <= attackRange)
            {
                BossAttackType attack =
                    (BossAttackType)
                    UnityEngine.Random.Range(
                        0,
                        3
                    );


                StartMeleeAttack(
                    attack
                );
            }
            else
            {
                state =
                    BossState.Chasing;
            }


            return;
        }


        state =
            BossState.Chasing;
    }


    // =========================================================
    // HIT
    // =========================================================

    public void NotifyHit()
    {
        if (state == BossState.Dead)
            return;

        // RL poise: no stagger while diving, and no new stagger right after one
        if (externalControl && (state == BossState.Dodging || Time.time < staggerImmuneUntil))
            return;


        if (state == BossState.Blocking)
            return;


        DisableWeapon();

        StopMovement();


        hasRunAttackTarget = false;


        state =
            BossState.Hit;


        BeginLock(
            hitReactionDuration
        );

        staggerImmuneUntil = Time.time + hitReactionDuration + staggerImmunity;


        SafeSetTrigger(
            paramNames.hitTrigger
        );


        if (knockbackCoroutine != null)
            StopCoroutine(knockbackCoroutine);

        knockbackCoroutine = StartCoroutine(KnockbackRoutine());
    }


    // =========================================================
    // SWORD BLOWBACK
    // =========================================================
    //
    // Called when the player's shield blocks the boss's sword.
    // Plays the "Block reaction" animation and dazes the boss briefly.
    //

    private float lastBlockReactionTime = -10f;

    public void NotifyBlocked()
    {
        if (state == BossState.Dead)
            return;

        if (externalControl && (state == BossState.Dodging || Time.time < staggerImmuneUntil))
            return;

        if (state == BossState.Blocking)
            return;

        if (Time.time - lastBlockReactionTime < 0.5f)
            return;

        lastBlockReactionTime = Time.time;

        DisableWeapon();

        StopMovement();

        hasRunAttackTarget = false;

        state =
            BossState.Hit;

        BeginLock(
            blockReactionDuration
        );

        staggerImmuneUntil = Time.time + blockReactionDuration + staggerImmunity;

        SafeSetTrigger(
            paramNames.blockReactionTrigger
        );
    }


    // =========================================================
    // KNOCKBACK
    // =========================================================

    private IEnumerator KnockbackRoutine()
    {
        if (player != null)
        {
            Vector3 toPlayer = player.position - transform.position;
            toPlayer.y = 0f;

            if (toPlayer.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.LookRotation(toPlayer);
        }

        Vector3 startPosition = transform.position;
        Vector3 targetPosition =
            startPosition - transform.forward * knockbackDistance;

        float elapsed = 0f;

        while (elapsed < knockbackDuration && state == BossState.Hit)
        {
            elapsed += Time.deltaTime;

            float t = Mathf.Clamp01(elapsed / knockbackDuration);

            Vector3 nextPosition = Vector3.Lerp(
                startPosition,
                targetPosition,
                t
            );

            if (agent != null && agent.enabled && agent.isOnNavMesh)
                agent.Move(nextPosition - transform.position);
            else
                transform.position = nextPosition;

            yield return null;
        }

        knockbackCoroutine = null;
    }


    // =========================================================
    // HIT UPDATE
    // =========================================================

    private void TickHit()
    {
        StopMovement();

        FacePlayer();


        if (Time.time - lockStartTime >= lockDuration)
        {
            state =
                BossState.Chasing;
        }
    }


    // =========================================================
    // DEATH
    // =========================================================

    public void Die()
    {
        if (state == BossState.Dead)
            return;


        state = BossState.Dead;

        // never play the death animation in reverse
        if (animator != null)
            animator.speed = 1f;


        hasRunAttackTarget = false;


        DisableWeapon();


        if (agent != null &&
            agent.enabled)
        {
            agent.isStopped = true;

            agent.velocity =
                Vector3.zero;

            agent.enabled = false;
        }


        Collider col =
            GetComponent<Collider>();


        if (col != null)
        {
            col.enabled = false;
        }


        SafeSetBool(
            paramNames.deadBool,
            true
        );


        BossFightEnded?.Invoke();
    }


    // =========================================================
    // RETURN TO START
    // =========================================================

    private void StartReturning()
    {
        returningToStart = true;


        StopMovement();


        if (agent == null ||
            !agent.enabled ||
            !agent.isOnNavMesh)
        {
            return;
        }


        agent.speed =
            runSpeed;


        agent.isStopped =
            false;


        agent.SetDestination(
            originalPosition
        );
    }


    private void TickReturning()
    {
        if (player != null)
        {
            float playerDistance =
                HorizontalDistance(
                    transform.position,
                    player.position
                );


            if (playerDistance <= detectionRange)
            {
                returningToStart = false;

                return;
            }
        }


        if (agent == null ||
            !agent.enabled ||
            !agent.isOnNavMesh)
        {
            returningToStart = false;

            state =
                BossState.Idle;

            return;
        }


        float distance =
            HorizontalDistance(
                transform.position,
                originalPosition
            );


        if (distance <= returnDistance)
        {
            StopMovement();

            returningToStart = false;

            state =
                BossState.Idle;

            return;
        }


        agent.speed =
            runSpeed;


        agent.isStopped =
            false;


        agent.SetDestination(
            originalPosition
        );


        ClampAgentVelocity();


        Vector3 direction =
            agent.velocity;


        direction.y = 0f;


        if (direction.sqrMagnitude > 0.001f)
        {
            Quaternion rotation =
                Quaternion.LookRotation(
                    direction.normalized
                );


            transform.rotation =
                Quaternion.Slerp(
                    transform.rotation,
                    rotation,
                    turnSpeed *
                    Time.deltaTime
                );
        }
    }


    // =========================================================
    // FACE PLAYER
    // =========================================================

    private void FacePlayer()
    {
        if (player == null)
            return;


        Vector3 direction =
            player.position -
            transform.position;


        direction.y = 0f;


        if (direction.sqrMagnitude < 0.0001f)
            return;


        Quaternion rotation =
            Quaternion.LookRotation(
                direction.normalized
            );


        transform.rotation =
            Quaternion.Slerp(
                transform.rotation,
                rotation,
                turnSpeed *
                Time.deltaTime
            );
    }


    // =========================================================
    // DISTANCE
    // =========================================================

    private float HorizontalDistance(
        Vector3 a,
        Vector3 b)
    {
        a.y = 0f;

        b.y = 0f;


        return Vector3.Distance(
            a,
            b
        );
    }


    // =========================================================
    // LOCK
    // =========================================================

    private void BeginLock(
        float duration)
    {
        lockStartTime =
            Time.time;


        lockDuration =
            Mathf.Max(
                0.01f,
                duration
            );
    }


    // =========================================================
    // FIND PLAYER
    // =========================================================

    private void FindPlayer()
    {
        if (player != null)
            return;


        GameObject playerObject =
            GameObject.FindGameObjectWithTag(
                "Player"
            );


        if (playerObject != null)
        {
            player =
                playerObject.transform;
        }
    }


    // =========================================================
    // WEAPON
    // =========================================================

    public void EnableWeapon()
    {
        if (weaponCollider != null)
        {
            weaponCollider.EnableWeapon();
        }
    }


    public void DisableWeapon()
    {
        if (weaponCollider != null)
        {
            weaponCollider.DisableWeapon();
        }
    }


    // =========================================================
    // RL CONTROL  (IRLBossBody: how an AI brain drives this boss)
    // =========================================================

    public event Action<int> DamageTaken;
    public event Action HitBlocked;
    public event Action BodyDied;

    private float rlForward;
    private float rlStrafe;
    private float rlCurrentSpeed;

    // The boss only counts as blocking while the block pose is REALLY playing.
    private bool rlBlockAnimStarted;
    private int rlBlockStartHash;
    private int rlBlockStateHash;

    // smoothed movement direction sent to the animator blend (MoveX = right, MoveY = forward)
    private float rlAnimX;
    private float rlAnimY;

    private float nextDodgeAllowedTime;
    private float staggerImmuneUntil;

    // RL attacks end when the sword's damage window is over (the attack clips have no AttackFinished event)
    private bool rlAttackAnimStarted;
    private int rlAttackStartHash;
    private int rlAttackStateHash;
    private float rlAttackStateTime0;
    private float rlAttackEndTime;
    private const float RlAttackStartTimeout = 0.5f;
    private const float RlAttackEndMargin = 0.15f;
    private float invulnerableUntil;
    private float dodgeStartTime;
    private Vector3 dodgeDirection;
    private const float RlBlockStartTimeout = 0.5f;
    private bool rlSubscribed;


    public Transform BodyTransform { get { return transform; } }

    public bool IsDead { get { return state == BossState.Dead; } }

    public bool CanAct { get { return externalControl && state == BossState.Chasing; } }

    public bool IsBlocking { get { return state == BossState.Blocking; } }

    public float MeleeRange { get { return attackRange; } }

    public float RunAttackRange { get { return runAttackRange; } }

    public float MaxMoveSpeed { get { return runSpeed; } }

    public float AttackReadyIn { get { return Mathf.Max(0f, nextAttackAllowedTime - Time.time); } }

    public float BlockReadyIn { get { return Mathf.Max(0f, nextBlockAllowedTime - Time.time); } }


    public float HealthPercent
    {
        get
        {
            if (bossHealth == null || bossHealth.MaxHealth <= 0)
                return 1f;

            return (float)bossHealth.CurrentHealth / bossHealth.MaxHealth;
        }
    }


    // 0 free, 1 melee, 2 run attack, 3 block, 4 busy
    public int ActivityId
    {
        get
        {
            switch (state)
            {
                case BossState.Chasing: return 0;
                case BossState.Attacking: return 1;
                case BossState.RunAttacking: return 2;
                case BossState.Blocking: return 3;
                default: return 4;
            }
        }
    }


    public void RL_SetExternalControl(bool on)
    {
        externalControl = on;

        if (on)
            recoveryTime = Mathf.Min(recoveryTime, rlRecoveryTime);

        if (bossHealth == null)
            bossHealth = GetComponent<BossHealthRL>();

        if (on && !rlSubscribed && bossHealth != null)
        {
            bossHealth.Damaged += HandleHealthDamaged;
            bossHealth.Blocked += HandleHealthBlocked;
            bossHealth.Died += HandleHealthDied;
            bossHealth.HitDodged += HandleHealthDodged;

            rlSubscribed = true;
        }

        if (on && state == BossState.Idle)
            state = BossState.Chasing;
    }


    private void HandleHealthDamaged(int amount)
    {
        if (DamageTaken != null)
            DamageTaken(amount);
    }


    private void HandleHealthBlocked()
    {
        if (HitBlocked != null)
            HitBlocked();
    }


    private void HandleHealthDied()
    {
        if (BodyDied != null)
            BodyDied();
    }


    public void RL_SetTarget(Transform target)
    {
        player = target;
    }


    // forward +1 = toward the player, strafe +1 = to the right of the player direction.
    public void RL_Move(float forward, float strafe)
    {
        rlForward = forward;

        rlStrafe = strafe;
    }


    // Free state in RL mode: keep facing the player and walk where the AI asked.
    private void TickExternalFree()
    {
        FacePlayer();

        float dt = Time.deltaTime;

        if (agent == null || !agent.enabled || !agent.isOnNavMesh || player == null)
        {
            rlCurrentSpeed = 0f;

            return;
        }

        if (agent.hasPath)
            agent.ResetPath();

        Vector3 toPlayer = player.position - transform.position;

        toPlayer.y = 0f;

        Vector3 forward =
            toPlayer.sqrMagnitude > 0.0001f
                ? toPlayer.normalized
                : transform.forward;

        Vector3 right = Vector3.Cross(Vector3.up, forward);

        Vector3 move = forward * rlForward + right * rlStrafe;

        float amount = Mathf.Clamp01(move.magnitude);

        if (amount < 0.01f)
        {
            rlCurrentSpeed = 0f;

            return;
        }

        agent.Move(move.normalized * runSpeed * amount * dt);

        rlCurrentSpeed = runSpeed * amount;
    }


    public bool RL_TryMelee(int comboIndex)
    {
        if (!CanAct)
            return false;

        if (Time.time < nextAttackAllowedTime)
            return false;

        StartMeleeAttack((BossAttackType)Mathf.Clamp(comboIndex, 0, 2));

        return true;
    }


    public bool RL_TryRunAttack()
    {
        if (!CanAct || player == null)
            return false;

        if (Time.time < nextAttackAllowedTime)
            return false;

        StartRunAttack();

        return true;
    }


    public bool RL_TryBlock()
    {
        if (!CanAct)
            return false;

        if (Time.time < nextBlockAllowedTime)
            return false;

        DisableWeapon();

        StopMovement();

        if (agent != null && agent.enabled && agent.isOnNavMesh)
        {
            agent.updatePosition = false;
        }

        state = BossState.Blocking;

        recoveringFromBlock = false;

        nextBlockAllowedTime = Time.time + blockCooldown;

        BeginLock(rlBlockLock);

        SafeSetTrigger(paramNames.blockTrigger);

        rlBlockAnimStarted = false;

        rlBlockStartHash = animator != null ? animator.GetCurrentAnimatorStateInfo(0).shortNameHash : 0;

        return true;
    }


    // =========================================================
    // RL DODGE (dive to the left or right)
    // =========================================================

    public event Action HitDodged;

    private void HandleHealthDodged()
    {
        if (HitDodged != null)
            HitDodged();
    }

    // true while the boss dives out of the way: hits pass through it
    public bool IsInvulnerable { get { return Time.time < invulnerableUntil; } }

    public float DodgeReadyIn { get { return Mathf.Max(0f, nextDodgeAllowedTime - Time.time); } }


    // direction -1 = dive left, +1 = dive right (seen from the boss while it faces the player)
    public bool RL_TryDodge(int direction)
    {
        if (!CanAct || player == null)
            return false;

        if (Time.time < nextDodgeAllowedTime)
            return false;

        Vector3 toPlayer = player.position - transform.position;

        toPlayer.y = 0f;

        if (toPlayer.sqrMagnitude < 0.0001f)
            toPlayer = transform.forward;

        toPlayer.Normalize();

        Vector3 right = Vector3.Cross(Vector3.up, toPlayer);

        dodgeDirection = direction < 0 ? -right : right;

        // turn toward the dive direction, so the "dive forward" animation goes sideways
        transform.rotation = Quaternion.LookRotation(dodgeDirection);

        DisableWeapon();

        StopMovement();

        state = BossState.Dodging;

        recoveringFromBlock = false;

        dodgeStartTime = Time.time;

        invulnerableUntil = Time.time + dodgeInvulnerableTime;

        nextDodgeAllowedTime = Time.time + dodgeCooldown;

        BeginLock(dodgeDuration);

        rlForward = 0f;

        rlStrafe = 0f;

        rlCurrentSpeed = 0f;

        SafeSetTrigger(paramNames.dodgeDiveTrigger);

        return true;
    }


    private void TickDodging()
    {
        // no FacePlayer here: the boss keeps facing the dive direction
        if (agent != null && agent.enabled && agent.isOnNavMesh)
        {
            float moveTime = Mathf.Max(0.05f, dodgeDuration * 0.6f);

            if (Time.time - dodgeStartTime < moveTime)
                agent.Move(dodgeDirection * (dodgeDistance / moveTime) * Time.deltaTime);
        }

        if (Time.time - lockStartTime >= lockDuration)
            state = BossState.Chasing;
    }

// The dive clip comes from the player's animation set and carries an event with this name.
    // The boss does not need it (the dodge state is handled by TickDodging), so it does nothing.
    public void ResetDodge()
    {
    }



    // Revive and place the boss for a new training episode.
    public void RL_Reset(Vector3 position, Quaternion rotation, int health)
    {
        if (knockbackCoroutine != null)
        {
            StopCoroutine(knockbackCoroutine);

            knockbackCoroutine = null;
        }

        transform.SetPositionAndRotation(position, rotation);

        if (agent != null)
        {
            // Die() switches the agent off, so switch it back on first.
            agent.enabled = true;

            agent.updatePosition = true;

            agent.Warp(position);

            agent.isStopped = false;

            agent.ResetPath();

            agent.velocity = Vector3.zero;
        }

        Collider col = GetComponent<Collider>();

        if (col != null)
            col.enabled = true;

        DisableWeapon();

        hasRunAttackTarget = false;

        recoveringFromBlock = false;

        returningToStart = false;

        nextAttackAllowedTime = 0f;

        nextBlockAllowedTime = 0f;

        nextDodgeAllowedTime = 0f;

        invulnerableUntil = 0f;

        rlForward = 0f;

        rlStrafe = 0f;

        rlCurrentSpeed = 0f;

        state = externalControl ? BossState.Chasing : BossState.Idle;

        if (animator != null)
        {
            animator.speed = 1f;

            animator.Rebind();

            animator.Update(0f);
        }

        if (bossHealth != null)
            bossHealth.ResetHealth(health);
    }


    // =========================================================
    // ANIMATOR CACHE
    // =========================================================

    private void CacheValidAnimatorParams()
    {
        validParamHashes =
            new HashSet<int>();


        foreach (
            AnimatorControllerParameter p
            in animator.parameters)
        {
            validParamHashes.Add(
                p.nameHash
            );
        }
    }


    // =========================================================
    // SAFE TRIGGER
    // =========================================================

    private void SafeSetTrigger(
        string paramName)
    {
        if (string.IsNullOrEmpty(paramName))
            return;


        int hash =
            Animator.StringToHash(
                paramName
            );


        if (validParamHashes.Contains(hash))
        {
            animator.SetTrigger(
                hash
            );
        }
    }


    // =========================================================
    // SAFE FLOAT
    // =========================================================

    private void SafeSetFloat(
        string paramName,
        float value)
    {
        if (string.IsNullOrEmpty(paramName))
            return;


        int hash =
            Animator.StringToHash(
                paramName
            );


        if (validParamHashes.Contains(hash))
        {
            animator.SetFloat(
                hash,
                value
            );
        }
    }


    // =========================================================
    // SAFE BOOL
    // =========================================================

    private void SafeSetBool(
        string paramName,
        bool value)
    {
        if (string.IsNullOrEmpty(paramName))
            return;


        int hash =
            Animator.StringToHash(
                paramName
            );


        if (validParamHashes.Contains(hash))
        {
            animator.SetBool(
                hash,
                value
            );
        }
    }
}
}
