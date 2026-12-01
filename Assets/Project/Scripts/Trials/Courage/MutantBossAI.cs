using System;
using System.Collections;
using UnityEngine;

// =====================================================================
// MutantBossAI  =  the Trial of Courage mini-boss
//
// THREE PHASES (switch at the health-bar phase lines):
//   1. Defensive  (100% - 66%) : keeps his distance and stalks around you,
//                                dodges your swings, counter-punches.
//   2. Balanced   ( 66% - 33%) : flexes, then fights head-on with
//                                combos and leaping slams.
//   3. Aggressive ( 33% -  0%) : roars, glows red, runs you down with
//                                fast long combos and frequent slams.
//
// MOVES: punch, swipe (both fists), leaping ground slam (area damage),
//        back-hop dodge (invincible), stagger when hit hard enough.
//
// FEEL (souls-like): wind-up glow on the fists before every strike,
// swing trails, hit-stop, camera shake, knockback, shockwave on phase
// changes, slow-motion on death, procedural roars / thuds / footsteps.
//
// Everything is tuned in the Inspector - every value has a tooltip.
// Starts asleep (in the prison). TrialOfCourage calls Awaken().
// =====================================================================

[RequireComponent(typeof(Animator))]
[RequireComponent(typeof(CharacterController))]
public class MutantBossAI : MonoBehaviour
{
    public enum Phase { Defensive = 0, Balanced = 1, Aggressive = 2 }

    private enum AttackType { None, Punch, Swipe, Slam }

    [Serializable]
    public class PhaseSettings
    {
        public string label = "Phase";

        [Tooltip("This phase starts when health drops to this fraction (1 = from the start, 0.66 = two thirds).")]
        [Range(0f, 1f)] public float startsAtHealth = 1f;

        [Tooltip("Chase speed (metres per second).")]
        public float moveSpeed = 2f;

        [Tooltip("Runs instead of walking when chasing.")]
        public bool run = false;

        [Tooltip("Attack animation speed. Higher = faster, harder to react to.")]
        public float attackSpeed = 1f;

        [Tooltip("Seconds between attacks (random between X and Y).")]
        public Vector2 attackCooldown = new Vector2(2f, 3f);

        [Tooltip("Seconds he stands still after an attack (your punish window).")]
        public float recoveryTime = 0.8f;

        [Tooltip("Distance he likes to keep while waiting for his next attack.")]
        public float standOffDistance = 4f;

        [Tooltip("Chance to circle around you (instead of standing) while waiting.")]
        [Range(0f, 1f)] public float stalkChance = 0.5f;

        [Tooltip("Chance to hop back when you swing at him up close.")]
        [Range(0f, 1f)] public float dodgeChance = 0.5f;

        [Tooltip("Chance to strike right after a dodge, or right after being hit.")]
        [Range(0f, 1f)] public float counterChance = 0.6f;

        [Tooltip("Chance to chain another attack straight after one.")]
        [Range(0f, 1f)] public float comboChance = 0.1f;

        [Tooltip("Most attacks in one combo.")]
        public int maxCombo = 1;

        [Header("How often each attack is picked")]
        public float punchWeight = 1f;
        public float swipeWeight = 1f;
        public float slamWeight = 0.3f;

        [Tooltip("Multiplies all damage he deals in this phase.")]
        public float damageMultiplier = 1f;

        [Tooltip("Damage he can take before he staggers.")]
        public float poise = 60f;

        [Header("Anti-spam")]
        [Tooltip("Hits in a row (each within the chain window) before he punishes you.")]
        public int hitsBeforeEscape = 3;

        [Tooltip("Chance the punish is the thunder stomp (push-back lightning). Otherwise: back-hop in phase 1, counter-swipe in phases 2-3.")]
        [Range(0f, 1f)] public float escapeStompChance = 0.5f;
    }

    [Serializable]
    public class AttackSettings
    {
        public int damage = 20;

        [Tooltip("He starts this attack when you are closer than this (metres).")]
        public float range = 2f;

        [Tooltip("How far he steps forward during the strike (metres).")]
        public float lunge = 0.5f;

        [Tooltip("How far a hit pushes you back (metres).")]
        public float knockback = 0.8f;
    }

    // -----------------------------------------------------------------
    // INSPECTOR
    // -----------------------------------------------------------------

    [Header("Phases (1 Defensive, 2 Balanced, 3 Aggressive)")]
    [SerializeField] private PhaseSettings[] phases = DefaultPhases();

    [Header("Attacks")]
    [SerializeField] private AttackSettings punch = new AttackSettings { damage = 18, range = 2.1f, lunge = 0.6f, knockback = 0.7f };
    [SerializeField] private AttackSettings swipe = new AttackSettings { damage = 26, range = 2.5f, lunge = 1.0f, knockback = 1.3f };
    [SerializeField] private AttackSettings slam = new AttackSettings { damage = 32, range = 10f, lunge = 0f, knockback = 2.6f };

    [Tooltip("The leaping slam is only used when you are at least this far away.")]
    [SerializeField] private float slamMinDistance = 3.5f;

    [Tooltip("Radius of the slam's ground shockwave (metres).")]
    [SerializeField] private float slamRadius = 3f;

    [Header("Dodge")]
    [Tooltip("How far the back-hop goes (metres).")]
    [SerializeField] private float dodgeDistance = 3.2f;

    [Tooltip("He only considers dodging when you swing within this distance.")]
    [SerializeField] private float dodgeTriggerDistance = 3.4f;

    [Tooltip("Shortest time between two dodges (seconds).")]
    [SerializeField] private float dodgeCooldown = 1.4f;

    [Header("Movement")]
    [Tooltip("How fast he turns (degrees per second).")]
    [SerializeField] private float turnSpeed = 220f;

    [Tooltip("How fast he turns while winding up an attack - he tracks you until the swing.")]
    [SerializeField] private float trackingTurnSpeed = 200f;

    [SerializeField] private float gravity = -20f;

    [Header("Hit windows (fraction of each animation)")]
    [SerializeField] private Vector2 punchActive = new Vector2(0.18f, 0.40f);
    [SerializeField] private Vector2 swipeActive = new Vector2(0.44f, 0.62f);
    [Tooltip("X = leaves the ground, Y = lands.")]
    [SerializeField] private Vector2 slamFlight = new Vector2(0.12f, 0.42f);

    [Header("Turning in place")]
    [Tooltip("He plays a 45 / 90 degree turn animation when you are more than this many degrees to his side.")]
    [SerializeField] private float turnThreshold = 35f;

    [Tooltip("Speed of the turn animations.")]
    [SerializeField] private float turnAnimationSpeed = 1.4f;

    [Tooltip("Tiny corrections below the threshold turn this slowly (degrees per second) so they are barely visible.")]
    [SerializeField] private float idleTrackSpeed = 25f;

    [Tooltip("He only starts an attack when facing you within this angle (otherwise he turns first).")]
    [SerializeField] private float attackFacingAngle = 50f;

    [Header("Anti-spam (punishes repeated hits)")]
    [Tooltip("Hits count as one chain when each lands within this many seconds of the last.")]
    [SerializeField] private float hitChainWindow = 2.5f;

    [Tooltip("Radius of the thunder stomp's push-back lightning (metres).")]
    [SerializeField] private float stompRadius = 4f;

    [SerializeField] private int stompDamage = 12;

    [Tooltip("How far the thunder stomp throws you back (metres).")]
    [SerializeField] private float stompKnockback = 3.5f;

    [Tooltip("Speed of the stomp wind-up. Lower = longer, clearer warning.")]
    [SerializeField] private float stompWindupSpeed = 0.65f;

    [Header("Lock-on")]
    [Tooltip("Point the player's lock-on aims at (chest). He only becomes lockable when he wakes up, not while sealed in the prison.")]
    [SerializeField] private Transform lockOnPoint;

    [Header("Fists")]
    [SerializeField] private MutantHitbox leftFist;
    [SerializeField] private MutantHitbox rightFist;

    [Tooltip("Colour of the fist glow and swing trails.")]
    [SerializeField] private Color fistGlowColor = new Color(0.2f, 0.87f, 0.76f);

    [Header("Effects (optional prefabs)")]
    [Tooltip("Spawned where the leaping slam lands.")]
    [SerializeField] private GameObject slamImpactEffect;

    [Tooltip("Dust spawned with the slam and on heavy footsteps in phase 3.")]
    [SerializeField] private GameObject dustEffect;

    [Tooltip("Size of the dust effect (1 = prefab size).")]
    [SerializeField] private float dustScale = 0.4f;

    [Tooltip("Size of the slam impact effect (1 = prefab size).")]
    [SerializeField] private float slamEffectScale = 1f;

    [Tooltip("Size of the phase-change shockwave (1 = prefab size).")]
    [SerializeField] private float shockwaveScale = 0.8f;

    [Tooltip("Shockwave spawned when he roars into a new phase.")]
    [SerializeField] private GameObject phaseShockwaveEffect;

    [Tooltip("Looping aura attached to him in phase 3.")]
    [SerializeField] private GameObject phase3AuraEffect;

    [Tooltip("Red glow on his body in phase 3.")]
    [SerializeField] private Color enragedGlow = new Color(0.55f, 0.06f, 0.02f);

    [Header("Ground slam lightning")]
    [Tooltip("Blue lightning crackling on the ground where the slam lands.")]
    [SerializeField] private GameObject slamLightningEffect;

    [Tooltip("Burst of sparks where the slam lands (optional).")]
    [SerializeField] private GameObject slamSparksEffect;

    [Tooltip("Size of the lightning / sparks (1 = prefab size).")]
    [SerializeField] private float slamLightningScale = 1.8f;

    [Tooltip("How long the lightning keeps crackling (seconds).")]
    [SerializeField] private float slamLightningTime = 0.6f;

    [Tooltip("Colour of the light flash on impact.")]
    [SerializeField] private Color slamFlashColor = new Color(0.35f, 0.6f, 1f);

    [Tooltip("Brightness of the light flash on impact (0 = no flash).")]
    [SerializeField] private float slamFlashIntensity = 8f;

    [Header("Hit reaction (no hit animation needed)")]
    [Tooltip("How far his upper body snaps back when hit (degrees).")]
    [SerializeField] private float hitReactAngle = 16f;

    [Tooltip("How long the hit reaction takes to settle (seconds).")]
    [SerializeField] private float hitReactDuration = 0.38f;

    [Tooltip("Shortest time between two hit animations (seconds). Hits in between still make him flinch. He never plays it while his fists are mid-strike, mid-leap or roaring.")]
    [SerializeField] private float hitAnimationCooldown = 0.5f;

    [Tooltip("Speed of the hit animation. Higher = quicker recovery.")]
    [SerializeField] private float hitAnimationSpeed = 1.7f;

    [Tooltip("Players must face him (within this angle) for a block to work.")]
    [SerializeField] private float blockAngle = 75f;

    [Tooltip("How far a hit pushes him back (metres). Smaller while he is attacking.")]
    [SerializeField] private float hitPushback = 0.18f;

    [Header("Sounds (optional - leave empty for silence)")]
    [SerializeField] private AudioClip roarSound;
    [SerializeField] private AudioClip impactSound;
    [SerializeField] private AudioClip swingSound;
    [SerializeField] private AudioClip stepSound;
    [SerializeField] private AudioClip blockedSound;

    [Header("Debug (read only)")]
    [SerializeField] private Phase phase = Phase.Defensive;
    [SerializeField] private string currentAction = "Asleep";

    // -----------------------------------------------------------------
    // ANIMATOR NAMES (built by the setup)
    // -----------------------------------------------------------------

    private const string StLocomotion = "Locomotion";
    private const string StPunch = "Punch";
    private const string StSwipe = "Swipe";
    private const string StSlam = "JumpSlam";
    private const string StDodge = "Dodge";
    private const string StRoar = "Roar";
    private const string StFlex = "Flex";
    private const string StDeath = "Death";
    private const string StHitReact = "HitReact";

    // the slice of the dying clip that looks like doubling over from a blow
    private const float HitReactFrom = 0.18f;
    private const float HitReactTo = 0.42f;

    private static readonly int PLocomotion = Animator.StringToHash("Locomotion");
    private static readonly int PMoveSpeed = Animator.StringToHash("MoveAnimSpeed");
    private static readonly int PActionSpeed = Animator.StringToHash("ActionSpeed");

    // root speed of the walk / run clips at scale 1 (measured from the clips)
    private const float WalkClipSpeed = 1.15f;
    private const float RunClipSpeed = 1.40f;

    // -----------------------------------------------------------------
    // STATE
    // -----------------------------------------------------------------

    public event Action Died;

    private Animator anim;
    private CharacterController body;
    private MutantBossHealth health;
    private AudioSource audioSource;

    private Transform player;
    private PlayerController playerController;
    private CharacterController playerBody;
    private IDamageable playerDamageable;
    private PlayerHealth playerHealth;
    private bool playerWasDead;

    private bool awake;
    private bool dead;
    private bool busy;
    private bool invulnerable;
    private bool transitioning;
    private bool airborne;
    private bool runGait;

    private Coroutine action;
    private int actionToken;
    private Phase pendingPhase;
    private bool hasPendingPhase;

    private Vector3 moveVelocity;
    private float verticalVelocity;
    private float locomotionValue;

    private float nextAttackTime;
    private float nextThinkTime;
    private float lastDodgeTime = -10f;
    private float poiseDamage;
    private float lastHitTime = -10f;
    private float stalkUntil;
    private float stalkSide = 1f;
    private bool stalking;
    private bool playerWasAttacking;
    private float stepTimer;
    private float playerSearchTimer;

    private float clipPunch = 1.10f, clipSwipe = 2.43f, clipSlam = 3.70f, clipDodge = 0.60f;
    private float clipRoar = 5.20f, clipFlex = 4.50f, clipDeath = 3.43f;
    private float lastHitAnimTime = -10f;
    private bool recovering;
    private float clipTurn45 = 1.97f, clipTurn90 = 2.17f;
    private bool turning;
    private Coroutine turnRoutine;
    private int consecutiveHits;
    private float chainLastHitTime = -10f;
    private bool superArmor;
    private float coreFlash;

    // measured from the clips: degrees turned over time (21 samples, 0-100%)
    private static readonly float[] Right45Curve = { 0, 1, 4, 13, 25, 33, 38, 40, 40, 40, 41, 42, 44, 46, 46, 47, 47, 47, 46, 45, 45 };
    private static readonly float[] Right90Curve = { 0, 0, 1, 3, 6, 17, 34, 47, 59, 67, 73, 77, 80, 86, 93, 98, 98, 96, 93, 91, 90 };

    private Light[] fistLights;
    private TrailRenderer[] fistTrails;
    private Light coreLight;
    private Renderer[] bodyRenderers;
    private GameObject activeAura;
    private float fistTelegraph;
    private bool telegraphLeft, telegraphRight;
    private float hitReactStart = -10f;
    private float hitReactStrength;
    private Vector3 hitReactAxis;
    private Transform boneSpine, boneChest, boneNeck, boneHead;

    public bool IsAwake { get { return awake; } }
    public bool IsDead { get { return dead; } }
    public Phase CurrentPhase { get { return phase; } }

    /// False while asleep, dodging, roaring into a new phase or dead.
    public bool CanBeDamaged { get { return awake && !dead && !invulnerable; } }

    private PhaseSettings Settings
    {
        get
        {
            int i = Mathf.Clamp((int)phase, 0, phases.Length - 1);
            return phases[i];
        }
    }

    private float Scale { get { return Mathf.Max(0.01f, transform.lossyScale.y); } }

    // =================================================================
    // SETUP
    // =================================================================

    private static PhaseSettings[] DefaultPhases()
    {
        return new PhaseSettings[]
        {
            new PhaseSettings
            {
                label = "1 - Defensive", startsAtHealth = 1f, moveSpeed = 1.5f, run = false,
                attackSpeed = 0.95f, attackCooldown = new Vector2(2.2f, 3.4f), recoveryTime = 0.9f,
                standOffDistance = 4.5f, stalkChance = 0.65f, dodgeChance = 0.55f, counterChance = 0.75f,
                comboChance = 0.1f, maxCombo = 1, punchWeight = 1.3f, swipeWeight = 0.8f, slamWeight = 0.25f,
                damageMultiplier = 0.9f, poise = 55f, hitsBeforeEscape = 3, escapeStompChance = 0.35f
            },
            new PhaseSettings
            {
                label = "2 - Balanced", startsAtHealth = 0.66f, moveSpeed = 2.6f, run = true,
                attackSpeed = 1.05f, attackCooldown = new Vector2(1.3f, 2.3f), recoveryTime = 0.65f,
                standOffDistance = 3f, stalkChance = 0.3f, dodgeChance = 0.35f, counterChance = 0.5f,
                comboChance = 0.35f, maxCombo = 2, punchWeight = 1f, swipeWeight = 1f, slamWeight = 0.5f,
                damageMultiplier = 1f, poise = 75f, hitsBeforeEscape = 3, escapeStompChance = 0.6f
            },
            new PhaseSettings
            {
                label = "3 - Aggressive", startsAtHealth = 0.33f, moveSpeed = 3.4f, run = true,
                attackSpeed = 1.2f, attackCooldown = new Vector2(0.5f, 1.2f), recoveryTime = 0.35f,
                standOffDistance = 2f, stalkChance = 0.08f, dodgeChance = 0.15f, counterChance = 0.4f,
                comboChance = 0.65f, maxCombo = 3, punchWeight = 1f, swipeWeight = 1.1f, slamWeight = 0.8f,
                damageMultiplier = 1.25f, poise = 110f, hitsBeforeEscape = 2, escapeStompChance = 0.75f
            }
        };
    }

    private void Awake()
    {
        anim = GetComponent<Animator>();
        body = GetComponent<CharacterController>();
        health = GetComponent<MutantBossHealth>();

        anim.applyRootMotion = false;

        audioSource = GetComponent<AudioSource>();

        if (audioSource == null)
            audioSource = gameObject.AddComponent<AudioSource>();

        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 1f;
        audioSource.minDistance = 3f;
        audioSource.maxDistance = 45f;
        audioSource.rolloffMode = AudioRolloffMode.Linear;

        if (leftFist != null) leftFist.Init(this);
        if (rightFist != null) rightFist.Init(this);

        ReadClipLengths();
        BuildFistEffects();

        bodyRenderers = GetComponentsInChildren<SkinnedMeshRenderer>(true);

        boneSpine = anim.GetBoneTransform(HumanBodyBones.Spine);
        boneChest = anim.GetBoneTransform(HumanBodyBones.Chest);
        boneNeck = anim.GetBoneTransform(HumanBodyBones.Neck);
        boneHead = anim.GetBoneTransform(HumanBodyBones.Head);

        anim.SetFloat(PActionSpeed, 1f);
        anim.SetFloat(PMoveSpeed, 1f);
    }

    private void ReadClipLengths()
    {
        if (anim.runtimeAnimatorController == null)
            return;

        foreach (AnimationClip c in anim.runtimeAnimatorController.animationClips)
        {
            if (c == null) continue;

            switch (c.name)
            {
                case "mutant punch": clipPunch = c.length; break;
                case "mutant swiping": clipSwipe = c.length; break;
                case "mutant jump attack": clipSlam = c.length; break;
                case "mutant jumping (2)": clipDodge = c.length; break;
                case "mutant roaring": clipRoar = c.length; break;
                case "mutant flexing muscles": clipFlex = c.length; break;
                case "mutant dying": clipDeath = c.length; break;
                case "mutant right turn 45": clipTurn45 = c.length; break;
                case "mutant right turn 90": clipTurn90 = c.length; break;
            }
        }
    }

    // =================================================================
    // PUBLIC
    // =================================================================

    /// Wakes the Mutant: roar, health bar, fight begins.
    public void Awaken()
    {
        if (awake || dead)
            return;

        awake = true;
        FindPlayer(true);

        // now the player can lock on to him
        LockOnTarget lockOn = GetComponent<LockOnTarget>();

        if (lockOn == null)
            lockOn = gameObject.AddComponent<LockOnTarget>();

        if (lockOnPoint != null)
            lockOn.targetPoint = lockOnPoint;

        if (health != null)
            health.ShowHealthBar();

        StartAction(IntroRoutine(), "Intro roar");
    }

    /// Kills the Mutant instantly (for testing).
    public void Kill()
    {
        if (health != null)
            health.Kill();
        else
            OnKilled();
    }

    /// Called by MutantBossHealth on every hit that does damage.
    public void OnDamaged(int damage, float healthFraction)
    {
        if (dead)
            return;

        lastHitTime = Time.time;

        TriggerHitReaction(damage);

        // phase change?
        Phase target = PhaseForHealth(healthFraction);

        if ((int)target > (int)phase && !transitioning)
        {
            if (airborne)
            {
                pendingPhase = target;
                hasPendingPhase = true;
            }
            else
            {
                StartPhaseTransition(target);
            }

            return;
        }

        if (transitioning)
            return;

        // ANTI-SPAM: too many hits in a row -> he answers (stomp / hop away / counter)
        if (Time.time - chainLastHitTime > hitChainWindow)
        {
            // a pause between hits resets both the chain and his stagger meter
            consecutiveHits = 0;
            poiseDamage = 0f;
        }

        chainLastHitTime = Time.time;

        if (!superArmor)
            consecutiveHits++;

        if (!superArmor && !airborne && consecutiveHits >= Mathf.Max(1, Settings.hitsBeforeEscape))
        {
            consecutiveHits = 0;
            poiseDamage = 0f;
            StartAction(EscapeRoutine(), "Punish");
            return;
        }

        // poise break -> stagger
        poiseDamage += damage;

        if (poiseDamage >= Settings.poise && !airborne)
        {
            poiseDamage = 0f;
            StartAction(StaggerRoutine(), "Stagger");
            return;
        }

        // hit animation on (almost) every hit: only not while his fists are live,
        // mid-leap or roaring (those keep just the flinch)
        if (CanPlayHitAnimation() && Time.time - lastHitAnimTime >= hitAnimationCooldown)
        {
            lastHitAnimTime = Time.time;
            StartAction(HitReactRoutine(false), "Hit");
            return;
        }

        // otherwise just the flinch, and maybe punish right back
        if (!busy && UnityEngine.Random.value < Settings.counterChance)
            nextAttackTime = Mathf.Min(nextAttackTime, Time.time + 0.25f);
    }

    private bool CanPlayHitAnimation()
    {
        if (dead || transitioning || airborne || invulnerable || superArmor)
            return false;

        bool fistsLive = (leftFist != null && leftFist.IsActive) || (rightFist != null && rightFist.IsActive);

        return !fistsLive;
    }


    /// Called by MutantBossHealth when health reaches zero.
    public void OnKilled()
    {
        if (dead)
            return;

        dead = true;
        currentAction = "Dead";

        StopAction();
        DisableFists();

        invulnerable = true;
        moveVelocity = Vector3.zero;

        anim.SetFloat(PActionSpeed, 1f);
        anim.CrossFadeInFixedTime(StDeath, 0.15f);

        SetAura(false);

        fistTelegraph = 0f;
        UpdateEnragedGlow();

        // souls-like kill moment
        HitStopManager.Trigger(1.1f, 0.3f);

        if (CameraShake.Instance != null)
            CameraShake.Instance.Shake(1.2f, 0.6f);

        Play(roarSound, 0.9f, 0.75f);

        if (Died != null)
            Died();

        StartCoroutine(SinkAway());
    }

    /// Called by a fist (or the slam) when it reaches the player.
    /// Called by a fist (or the slam) when it reaches the player.
    /// Fist attacks can be blocked with the shield (player facing him). The slam can't.
    public void DeliverHit(IDamageable target, Transform targetTransform, int damage, float knockback, Vector3 hitPoint)
    {
        DeliverHit(target, targetTransform, damage, knockback, hitPoint, false);
    }

    public void DeliverHit(IDamageable target, Transform targetTransform, int damage, float knockback, Vector3 hitPoint, bool unblockable)
    {
        if (dead || target == null)
            return;

        Vector3 away = targetTransform.position - transform.position;
        away.y = 0f;
        away = away.sqrMagnitude > 0.001f ? away.normalized : transform.forward;

        bool dodging = playerController != null && playerController.IsDodgeInvulnerable;

        // shield up AND facing the Mutant = blocked: no damage at all
        bool facing = Vector3.Angle(targetTransform.forward, -away) <= blockAngle;
        bool blocked = !dodging && !unblockable && facing
                       && playerController != null && playerController.isBlocking;

        // STAMINA: an empty stamina bar can't hold the guard
        PlayerStamina playerStamina = playerController != null ? playerController.GetComponent<PlayerStamina>() : null;
        if (blocked && playerStamina != null && playerStamina.GuardBreakWhenEmpty && playerStamina.IsEmpty)
            blocked = false;

        if (dodging)
            return;

        if (blocked)
        {
            // the player's own block reaction: recoil animation, shield sparks, short invincibility
            if (playerHealth != null)
                playerHealth.OnBlockedHit();

            PushPlayer(away, knockback * 0.4f);
            Play(blockedSound, 0.8f, UnityEngine.Random.Range(0.9f, 1.1f));

            // the shield throws his fist back - a short opening (not in phase 3)
            if (phase != Phase.Aggressive && !airborne)
                StartAction(RecoilRoutine(), "Recoil");

            return;
        }

        // he landed a hit: the player's hit chain is broken
        consecutiveHits = 0;

        int finalDamage = Mathf.RoundToInt(damage * Settings.damageMultiplier);

        target.TakeDamage(finalDamage);

        PushPlayer(away, knockback);
        HitStopManager.Trigger(0.07f, 0.05f);
        Play(impactSound, 0.6f, 1.3f);
    }

    // =================================================================
    // UPDATE
    // =================================================================

    private void Update()
    {
        if (dead)
        {
            ApplyMovement();
            return;
        }

        playerSearchTimer -= Time.deltaTime;

        if (playerSearchTimer <= 0f)
        {
            playerSearchTimer = 1f;
            FindPlayer(false);
        }

        if (!awake || player == null)
        {
            moveVelocity = Vector3.zero;
            ApplyMovement();
            UpdateLocomotionAnim();
            return;
        }

        // player is dead: stop fighting and stand over him (no attacking the body)
        bool playerDead = playerHealth != null && playerHealth.IsDead();

        if (playerDead)
        {
            if (!playerWasDead && !transitioning)
            {
                StopAction();
                anim.CrossFadeInFixedTime(StLocomotion, 0.3f);
                Play(roarSound, 0.8f, 0.9f);
            }

            playerWasDead = true;
            currentAction = "Victorious";
            moveVelocity = Vector3.zero;
            ApplyMovement();
            UpdateLocomotionAnim();
            UpdateEnragedGlow();
            return;
        }

        if (playerWasDead)
        {
            // player came back (respawn): give him a moment
            playerWasDead = false;
            nextAttackTime = Time.time + 2f;
        }

        ReactToPlayerSwing();

        if (!busy && !transitioning)
            Think();

        ApplyMovement();
        UpdateLocomotionAnim();
        UpdateFootsteps();
        UpdateEnragedGlow();
    }

    // =================================================================
    // DECISIONS
    // =================================================================

    private void Think()
    {
        PhaseSettings ps = Settings;
        float distance = DistanceToPlayer();

        // ready to attack?
        if (Time.time >= nextAttackTime)
        {
            stalking = false;

            AttackType pick = ChooseAttack(distance, ps);

            if (pick != AttackType.None)
            {
                // face the player first (with a real turn animation), then attack
                if (turning)
                    return;

                if (Vector3.Angle(transform.forward, FlatDirToPlayer()) > attackFacingAngle)
                {
                    moveVelocity = Vector3.zero;
                    TurnInPlace(FlatDirToPlayer());
                    return;
                }

                StartAttack(pick);
                return;
            }

            Chase(ps);
            return;
        }

        // waiting for the next attack: keep a distance, circle, watch
        if (Time.time >= nextThinkTime)
        {
            nextThinkTime = Time.time + UnityEngine.Random.Range(1.2f, 2.6f);

            stalking = UnityEngine.Random.value < ps.stalkChance;
            stalkSide = UnityEngine.Random.value < 0.5f ? -1f : 1f;
            stalkUntil = nextThinkTime;
        }

        if (distance > ps.standOffDistance + 2f)
        {
            Chase(ps);
        }
        else if (stalking && Time.time < stalkUntil)
        {
            Stalk(ps, distance);
        }
        else
        {
            moveVelocity = Vector3.zero;
            runGait = false;
            currentAction = turning ? "Turning" : "Watching";
            TurnInPlace(FlatDirToPlayer());
        }
    }

    private AttackType ChooseAttack(float distance, PhaseSettings ps)
    {
        float wPunch = distance <= punch.range ? ps.punchWeight : 0f;
        float wSwipe = distance <= swipe.range ? ps.swipeWeight : 0f;
        float wSlam = distance >= slamMinDistance && distance <= slam.range ? ps.slamWeight : 0f;

        // only the slam is possible: don't always leap - sometimes just close in
        if (wPunch <= 0f && wSwipe <= 0f)
        {
            if (wSlam <= 0f || Time.time < nextThinkTime)
                return AttackType.None;

            nextThinkTime = Time.time + 0.6f;

            return UnityEngine.Random.value < Mathf.Clamp01(ps.slamWeight) ? AttackType.Slam : AttackType.None;
        }

        float total = wPunch + wSwipe + wSlam;
        float roll = UnityEngine.Random.value * total;

        if (roll < wPunch) return AttackType.Punch;
        if (roll < wPunch + wSwipe) return AttackType.Swipe;
        return AttackType.Slam;
    }

    private void Chase(PhaseSettings ps)
    {
        Vector3 dir = FlatDirToPlayer();

        // finish a turn before walking off
        if (turning)
        {
            moveVelocity = Vector3.zero;
            return;
        }

        // player behind him while standing: turn around with the animation first
        bool standing = moveVelocity.sqrMagnitude < 0.01f;

        if (standing && Vector3.Angle(transform.forward, dir) > 100f)
        {
            currentAction = "Turning";
            TurnInPlace(dir);
            return;
        }

        currentAction = "Chasing";

        runGait = ps.run;
        moveVelocity = dir * ps.moveSpeed;

        TurnTowards(dir, turnSpeed);
    }

    private void Stalk(PhaseSettings ps, float distance)
    {
        if (turning)
        {
            moveVelocity = Vector3.zero;
            return;
        }

        currentAction = "Stalking";

        Vector3 toPlayer = FlatDirToPlayer();
        Vector3 tangent = Vector3.Cross(Vector3.up, toPlayer) * stalkSide;
        Vector3 radial = toPlayer * Mathf.Clamp((distance - ps.standOffDistance) * 0.6f, -0.8f, 0.8f);

        Vector3 dir = (tangent + radial).normalized;

        runGait = false;
        moveVelocity = dir * WalkClipSpeed * Scale;

        // beast pacing: body mostly along the path, head turned toward you
        TurnTowards(Vector3.Slerp(dir, toPlayer, 0.35f), turnSpeed);
    }

    private void ReactToPlayerSwing()
    {
        if (playerController == null)
            return;

        bool attacking = playerController.isAttacking;
        bool startedSwing = attacking && !playerWasAttacking;

        playerWasAttacking = attacking;

        if (!startedSwing || busy || transitioning)
            return;

        if (Time.time - lastDodgeTime < dodgeCooldown)
            return;

        if (DistanceToPlayer() > dodgeTriggerDistance)
            return;

        if (UnityEngine.Random.value > Settings.dodgeChance)
            return;

        // back, or back-left / back-right
        Vector3 away = -FlatDirToPlayer();
        Vector3 side = Vector3.Cross(Vector3.up, away);
        float r = UnityEngine.Random.value;

        Vector3 dir = r < 0.5f ? away : (away + side * (r < 0.75f ? 0.8f : -0.8f)).normalized;

        // don't hop into a wall
        if (Physics.Raycast(transform.position + Vector3.up, dir, dodgeDistance + 0.5f, ~0, QueryTriggerInteraction.Ignore))
        {
            dir = (away + side * (r < 0.75f ? -1f : 1f)).normalized;

            if (Physics.Raycast(transform.position + Vector3.up, dir, dodgeDistance + 0.5f, ~0, QueryTriggerInteraction.Ignore))
                return;
        }

        StartAction(DodgeRoutine(dir), "Dodge");
    }

    // =================================================================
    // ACTIONS
    // =================================================================

    private void StartAttack(AttackType type)
    {
        StartAction(AttackRoutine(type), type.ToString());
    }

    private IEnumerator AttackRoutine(AttackType first)
    {
        busy = true;
        moveVelocity = Vector3.zero;

        AttackType type = first;
        int count = 0;
        int token = actionToken;

        while (true)
        {
            count++;
            currentAction = type + (count > 1 ? " (combo " + count + ")" : "");

            if (type == AttackType.Punch)
                yield return Strike(StPunch, clipPunch, punchActive, punch, false, true, 0.62f, token);
            else if (type == AttackType.Swipe)
                yield return Strike(StSwipe, clipSwipe, swipeActive, swipe, true, true, 0.72f, token);
            else
                yield return SlamRoutine(token);

            if (token != actionToken || hasPendingPhase)
                yield break;

            PhaseSettings ps = Settings;
            float distance = DistanceToPlayer();

            bool chain = type != AttackType.Slam
                         && count < ps.maxCombo
                         && distance <= swipe.range + 0.6f
                         && UnityEngine.Random.value < ps.comboChance;

            if (!chain)
                break;

            // punch -> swipe -> punch ...
            type = type == AttackType.Punch ? AttackType.Swipe : AttackType.Punch;
        }

        yield return Recover(Settings.recoveryTime, token);
    }

    private IEnumerator Strike(string state, float clipLength, Vector2 active, AttackSettings attack,
                               bool useLeft, bool useRight, float exitAt, int token)
    {
        float speed = Mathf.Max(0.1f, Settings.attackSpeed);

        anim.SetFloat(PActionSpeed, speed);
        anim.CrossFadeInFixedTime(state, 0.12f, 0, 0f);

        float duration = clipLength / speed;
        float lungeStart = Mathf.Max(0f, active.x - 0.12f);
        float lungeTime = Mathf.Max(0.05f, (active.y - lungeStart) * duration);

        bool on = false;
        bool telegraphed = false;
        float t = 0f;

        while (t < exitAt * duration)
        {
            if (token != actionToken)
                yield break;

            float n = t / duration;

            // track the player until the swing starts, then commit
            if (n < active.x)
                TurnTowards(FlatDirToPlayer(), trackingTurnSpeed);

            // wind-up glow just before the hit
            if (!telegraphed && n >= active.x - 0.22f)
            {
                telegraphed = true;
                StartCoroutine(FistGlow(useLeft, useRight, (active.x * duration) - t + 0.1f));
            }

            // step into the blow (stop short of the player)
            if (n >= lungeStart && n <= active.y && attack.lunge > 0f && DistanceToPlayer() > 1.3f)
                Displace(transform.forward * (attack.lunge / lungeTime) * Time.deltaTime);

            if (!on && n >= active.x)
            {
                on = true;
                SetFists(useLeft, useRight, attack);
                Play(swingSound, 0.8f, UnityEngine.Random.Range(0.8f, 1f));
            }

            if (on && n >= active.y)
            {
                on = false;
                DisableFists();
            }

            t += Time.deltaTime;
            yield return null;
        }

        DisableFists();
    }

    private IEnumerator SlamRoutine(int token)
    {
        float speed = Mathf.Max(0.1f, Settings.attackSpeed * 0.95f);

        anim.SetFloat(PActionSpeed, speed);
        anim.CrossFadeInFixedTime(StSlam, 0.12f, 0, 0f);

        float duration = clipSlam / speed;
        float takeoff = slamFlight.x * duration;
        float land = slamFlight.y * duration;

        Play(roarSound, 0.6f, 1.25f);

        float t = 0f;
        Vector3 start = transform.position;
        Vector3 target = start;

        // crouch: aim at the player
        while (t < takeoff)
        {
            if (token != actionToken)
                yield break;

            TurnTowards(FlatDirToPlayer(), trackingTurnSpeed);
            t += Time.deltaTime;
            yield return null;
        }

        start = transform.position;
        target = SlamTarget();
        airborne = true;

        // flight: leap toward the player (homes in a little in the first half)
        while (t < land)
        {
            if (token != actionToken)
            {
                airborne = false;
                yield break;
            }

            float k = Mathf.InverseLerp(takeoff, land, t);

            if (k < 0.5f)
                target = Vector3.Lerp(target, SlamTarget(), Time.deltaTime * 3f);

            Vector3 desired = Vector3.Lerp(start, target, Mathf.SmoothStep(0f, 1f, k));
            Vector3 delta = desired - transform.position;
            delta.y = 0f;

            Displace(delta);
            TurnTowards(target - transform.position, trackingTurnSpeed);

            t += Time.deltaTime;
            yield return null;
        }

        airborne = false;
        SlamImpact();

        if (hasPendingPhase)
        {
            hasPendingPhase = false;
            StartPhaseTransition(pendingPhase);
            yield break;
        }

        // long recovery: the big opening after a slam
        while (t < 0.85f * duration)
        {
            if (token != actionToken)
                yield break;

            t += Time.deltaTime;
            yield return null;
        }
    }

    private Vector3 SlamTarget()
    {
        if (player == null)
            return transform.position + transform.forward * 4f;

        Vector3 to = player.position - transform.position;
        to.y = 0f;

        float distance = Mathf.Min(to.magnitude, slam.range);

        // land just in front of the player so the fists come down on him
        distance = Mathf.Max(0f, distance - 0.9f);

        return transform.position + to.normalized * distance;
    }

    private void SlamImpact()
    {
        Vector3 p = transform.position + transform.forward * 0.8f * Scale;

        Spawn(slamImpactEffect, p, 4f);
        Spawn(dustEffect, p, 4f);

        StartCoroutine(SlamLightning(p));

        Play(impactSound, 1f, 0.8f);

        if (CameraShake.Instance != null)
            CameraShake.Instance.Shake(1.6f, 0.45f);

        if (player != null && playerDamageable != null)
        {
            Vector3 a = player.position; a.y = 0f;
            Vector3 b = p; b.y = 0f;

            if (Vector3.Distance(a, b) <= slamRadius)
                DeliverHit(playerDamageable, player, slam.damage, slam.knockback, p, true);
        }
    }

    // Blue lightning on the ground + sparks + a quick light flash.
    // The lightning effect loops, so it is stopped after a short burst.
    private IEnumerator SlamLightning(Vector3 position)
    {
        GameObject lightning = SpawnScaled(slamLightningEffect, position + Vector3.up * 0.05f, slamLightningTime + 2f, slamLightningScale);
        GameObject sparks = SpawnScaled(slamSparksEffect, position + Vector3.up * 0.1f, slamLightningTime + 2f, slamLightningScale);

        Light flash = null;

        if (slamFlashIntensity > 0f)
        {
            GameObject lightGO = new GameObject("SlamFlash");
            lightGO.transform.position = position + Vector3.up * 0.8f;

            flash = lightGO.AddComponent<Light>();
            flash.type = LightType.Point;
            flash.color = slamFlashColor;
            flash.range = slamRadius * 2.5f;
            flash.intensity = slamFlashIntensity;
            flash.shadows = LightShadows.None;

            Destroy(lightGO, 1f);
        }

        float t = 0f;

        while (t < slamLightningTime)
        {
            t += Time.deltaTime;

            // flash: bright at once, flickering out
            if (flash != null)
            {
                float k = 1f - Mathf.Clamp01(t / 0.35f);
                flash.intensity = slamFlashIntensity * k * (0.75f + 0.25f * Mathf.Sin(t * 90f));
            }

            yield return null;
        }

        if (flash != null)
            flash.intensity = 0f;

        StopEmitting(lightning);
        StopEmitting(sparks);
    }

    private static void StopEmitting(GameObject fx)
    {
        if (fx == null)
            return;

        foreach (ParticleSystem ps in fx.GetComponentsInChildren<ParticleSystem>(true))
            ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
    }


    private IEnumerator DodgeRoutine(Vector3 direction)
    {
        busy = true;
        invulnerable = true;
        moveVelocity = Vector3.zero;
        lastDodgeTime = Time.time;

        DisableFists();

        anim.SetFloat(PActionSpeed, 0.95f);
        anim.CrossFadeInFixedTime(StDodge, 0.06f, 0, 0f);

        Play(swingSound, 0.6f, 0.6f);

        float duration = clipDodge / 0.95f;
        float moveTime = duration * 0.85f;
        float t = 0f;
        float previous = 0f;

        while (t < duration)
        {
            t += Time.deltaTime;

            float k = Mathf.Clamp01(t / moveTime);
            float eased = 1f - (1f - k) * (1f - k);   // burst out, soft landing

            Displace(direction * (eased - previous) * dodgeDistance);
            previous = eased;

            TurnTowards(FlatDirToPlayer(), turnSpeed);

            if (t > duration * 0.7f)
                invulnerable = false;

            yield return null;
        }

        invulnerable = false;

        Play(stepSound, 0.9f, 0.7f);
        Spawn(dustEffect, transform.position, 3f);

        anim.CrossFadeInFixedTime(StLocomotion, 0.15f);

        // counter-attack straight out of the dodge
        if (UnityEngine.Random.value < Settings.counterChance)
        {
            float distance = DistanceToPlayer();
            AttackType counter = distance <= swipe.range ? AttackType.Punch
                               : distance >= slamMinDistance ? AttackType.Slam
                               : AttackType.None;

            if (counter != AttackType.None)
            {
                action = StartCoroutine(AttackRoutine(counter));
                yield break;
            }
        }

        yield return new WaitForSeconds(0.2f);

        busy = false;
        action = null;
    }

    private IEnumerator StaggerRoutine()
    {
        busy = true;
        moveVelocity = Vector3.zero;
        lastHitAnimTime = Time.time;

        DisableFists();

        StartCoroutine(Knockback(-FlatDirToPlayer(), 1.1f, 0.3f));

        // heavy version of the hit animation: slower, then a moment of free hits
        yield return HitReactRoutine(true);
    }

    private IEnumerator HitReactRoutine(bool heavy)
    {
        busy = true;
        moveVelocity = Vector3.zero;

        DisableFists();

        float speed = Mathf.Max(0.1f, heavy ? hitAnimationSpeed * 0.65f : hitAnimationSpeed);

        anim.SetFloat(PActionSpeed, speed);
        anim.CrossFade(StHitReact, 0.06f, 0, HitReactFrom);

        yield return new WaitForSeconds(clipDeath * (HitReactTo - HitReactFrom) / speed);

        anim.CrossFadeInFixedTime(StLocomotion, 0.2f);
        anim.SetFloat(PActionSpeed, 1f);

        if (heavy)
            yield return new WaitForSeconds(0.4f);

        // souls-like: he often answers a hit with a quick strike
        if (UnityEngine.Random.value < Settings.counterChance)
            nextAttackTime = Time.time + 0.2f;

        busy = false;
        action = null;
    }

    private IEnumerator Knockback(Vector3 direction, float distance, float duration)
    {
        float t = 0f;
        float previous = 0f;

        while (t < duration && !dead)
        {
            t += Time.deltaTime;

            float k = Mathf.Clamp01(t / duration);
            float eased = 1f - (1f - k) * (1f - k);

            Displace(direction * (eased - previous) * distance);
            previous = eased;

            yield return null;
        }
    }

    private IEnumerator RecoilRoutine()
    {
        busy = true;
        moveVelocity = Vector3.zero;

        DisableFists();

        anim.CrossFadeInFixedTime(StLocomotion, 0.1f);
        anim.speed = 0.5f;

        Displace(-FlatDirToPlayer() * 0.5f);

        yield return new WaitForSeconds(0.25f);

        anim.speed = 1f;

        yield return new WaitForSeconds(0.45f);

        nextAttackTime = Time.time + UnityEngine.Random.Range(0.4f, 0.9f);
        busy = false;
        action = null;
    }

    private IEnumerator Recover(float seconds, int token)
    {
        currentAction = "Recovering";
        recovering = true;

        anim.CrossFadeInFixedTime(StLocomotion, 0.25f);
        anim.SetFloat(PActionSpeed, 1f);

        float t = 0f;

        while (t < seconds)
        {
            if (token != actionToken)
                yield break;

            // stands still while recovering (turns with an animation afterwards)
            t += Time.deltaTime;
            yield return null;
        }

        Vector2 cd = Settings.attackCooldown;
        nextAttackTime = Time.time + UnityEngine.Random.Range(cd.x, cd.y);
        nextThinkTime = 0f;
        recovering = false;

        busy = false;
        action = null;
    }

    private IEnumerator IntroRoutine()
    {
        busy = true;
        invulnerable = true;
        moveVelocity = Vector3.zero;

        anim.SetFloat(PActionSpeed, 1.25f);
        anim.CrossFadeInFixedTime(StRoar, 0.3f, 0, 0f);

        float duration = clipRoar / 1.25f;

        yield return new WaitForSeconds(duration * 0.12f);

        Shockwave(false);

        float t = duration * 0.12f;

        while (t < duration * 0.8f)
        {
            t += Time.deltaTime;
            yield return null;
        }

        anim.CrossFadeInFixedTime(StLocomotion, 0.3f);

        invulnerable = false;
        nextAttackTime = Time.time + 1.5f;
        busy = false;
        action = null;
    }

    private void StartPhaseTransition(Phase next)
    {
        StartAction(PhaseRoutine(next), "Phase change");
    }

    private IEnumerator PhaseRoutine(Phase next)
    {
        busy = true;
        transitioning = true;
        invulnerable = true;
        moveVelocity = Vector3.zero;

        DisableFists();

        bool toAggressive = next == Phase.Aggressive;

        string state = toAggressive ? StRoar : StFlex;
        float clip = toAggressive ? clipRoar : clipFlex;
        float speed = toAggressive ? 1.45f : 1.6f;

        anim.SetFloat(PActionSpeed, speed);
        anim.CrossFadeInFixedTime(state, 0.2f, 0, 0f);

        float duration = clip / speed;

        yield return new WaitForSeconds(duration * 0.15f);

        phase = next;
        poiseDamage = 0f;

        Shockwave(true);

        if (toAggressive)
            SetAura(true);

        float t = duration * 0.15f;

        while (t < duration * 0.82f)
        {
            t += Time.deltaTime;
            yield return null;
        }

        anim.CrossFadeInFixedTime(StLocomotion, 0.25f);
        anim.SetFloat(PActionSpeed, 1f);

        invulnerable = false;
        transitioning = false;
        hasPendingPhase = false;

        // comes out of the roar swinging
        nextAttackTime = Time.time + (toAggressive ? 0.15f : 0.6f);
        nextThinkTime = 0f;

        busy = false;
        action = null;
    }

    private void Shockwave(bool pushPlayer)
    {
        Spawn(phaseShockwaveEffect, transform.position + Vector3.up * 0.1f, 4f);
        Spawn(dustEffect, transform.position, 4f);

        Play(roarSound, 1f, 1f);

        if (CameraShake.Instance != null)
            CameraShake.Instance.Shake(1.4f, 0.9f);

        if (pushPlayer && player != null)
        {
            Vector3 away = player.position - transform.position;
            away.y = 0f;

            float distance = away.magnitude;

            if (distance < 6f)
                PushPlayer(away.normalized, Mathf.Lerp(3f, 0.5f, distance / 6f));
        }
    }

    private IEnumerator SinkAway()
    {
        yield return new WaitForSeconds(7f);

        if (body != null)
            body.enabled = false;

        Vector3 start = transform.position;
        float t = 0f;

        while (t < 4f)
        {
            t += Time.deltaTime;
            transform.position = start + Vector3.down * (2.5f * Scale) * (t / 4f);
            yield return null;
        }

        gameObject.SetActive(false);
    }

    // =================================================================
    // ACTION HELPERS
    // =================================================================

    private void StartAction(IEnumerator routine, string label)
    {
        StopTurn(false);
        StopAction();

        currentAction = label;
        busy = true;
        action = StartCoroutine(routine);
    }

    private void StopAction()
    {
        // invalidates any step (strike / slam / recovery) still running from the old action
        actionToken++;

        if (action != null)
            StopCoroutine(action);

        action = null;
        busy = false;
        airborne = false;
        recovering = false;
        anim.speed = 1f;

        DisableFists();
    }

    private Phase PhaseForHealth(float fraction)
    {
        Phase result = Phase.Defensive;

        for (int i = 0; i < phases.Length && i < 3; i++)
        {
            if (fraction <= phases[i].startsAtHealth)
                result = (Phase)i;
        }

        return result;
    }

    // =================================================================
    // MOVEMENT
    // =================================================================

    private void ApplyMovement()
    {
        if (body == null || !body.enabled)
            return;

        if (body.isGrounded && verticalVelocity < 0f)
            verticalVelocity = -2f;
        else
            verticalVelocity += gravity * Time.deltaTime;

        Vector3 v = busy ? Vector3.zero : moveVelocity;

        body.Move((v + Vector3.up * verticalVelocity) * Time.deltaTime);
    }

    private void Displace(Vector3 delta)
    {
        if (body != null && body.enabled)
            body.Move(delta);
    }

    private void TurnTowards(Vector3 direction, float degreesPerSecond)
    {
        direction.y = 0f;

        if (direction.sqrMagnitude < 0.0001f)
            return;

        Quaternion target = Quaternion.LookRotation(direction.normalized, Vector3.up);

        transform.rotation = Quaternion.RotateTowards(transform.rotation, target, degreesPerSecond * Time.deltaTime);
    }

    // ---------------------------------------------------------------
    // TURNING IN PLACE (with the 45 / 90 degree turn animations)
    // ---------------------------------------------------------------

    private void TurnInPlace(Vector3 direction)
    {
        if (turning)
            return;

        direction.y = 0f;

        if (direction.sqrMagnitude < 0.0001f)
            return;

        float angle = Vector3.SignedAngle(transform.forward, direction, Vector3.up);

        // tiny corrections: slow, barely visible
        if (Mathf.Abs(angle) < turnThreshold)
        {
            TurnTowards(direction, idleTrackSpeed);
            return;
        }

        turnRoutine = StartCoroutine(TurnRoutine(angle));
    }

    private IEnumerator TurnRoutine(float angle)
    {
        turning = true;

        bool big = Mathf.Abs(angle) >= 67f;
        bool right = angle > 0f;

        string state = big ? (right ? "TurnR90" : "TurnL90") : (right ? "TurnR45" : "TurnL45");
        float[] curve = big ? Right90Curve : Right45Curve;
        float total = big ? 90f : 45f;
        float clip = big ? clipTurn90 : clipTurn45;
        float speed = Mathf.Max(0.1f, turnAnimationSpeed);

        anim.SetFloat(PActionSpeed, speed);
        anim.CrossFadeInFixedTime(state, 0.15f, 0, 0f);

        float startYaw = transform.eulerAngles.y;
        float sign = right ? 1f : -1f;
        float duration = clip / speed;
        float t = 0f;

        // the body follows the clip's own turning curve, so the feet match
        while (t < duration)
        {
            t += Time.deltaTime;

            float degrees = SampleTurn(curve, t / duration);
            transform.rotation = Quaternion.Euler(0f, startYaw + sign * degrees, 0f);

            yield return null;
        }

        anim.CrossFadeInFixedTime(StLocomotion, 0.2f);
        anim.SetFloat(PActionSpeed, 1f);

        turning = false;
        turnRoutine = null;
    }

    private static float SampleTurn(float[] curve, float k)
    {
        float f = Mathf.Clamp01(k) * (curve.Length - 1);
        int i = Mathf.FloorToInt(f);
        int j = Mathf.Min(i + 1, curve.Length - 1);

        return Mathf.Lerp(curve[i], curve[j], f - i);
    }

    private void StopTurn(bool blendToLocomotion)
    {
        if (turnRoutine != null)
            StopCoroutine(turnRoutine);

        turnRoutine = null;

        if (turning && blendToLocomotion)
            anim.CrossFadeInFixedTime(StLocomotion, 0.15f);

        turning = false;
    }

    // ---------------------------------------------------------------
    // ANTI-SPAM: what he does when you chain hits on him
    // ---------------------------------------------------------------

    private IEnumerator EscapeRoutine()
    {
        busy = true;
        superArmor = true;
        moveVelocity = Vector3.zero;

        DisableFists();

        PhaseSettings ps = Settings;
        int token = actionToken;

        if (UnityEngine.Random.value < ps.escapeStompChance)
        {
            yield return StompRoutine(token);

            superArmor = false;

            if (token != actionToken)
                yield break;

            yield return Recover(0.35f, token);
            yield break;
        }

        if (phase == Phase.Defensive)
        {
            // get out: hop away (often followed by a counter)
            superArmor = false;
            yield return DodgeRoutine(-FlatDirToPlayer());
            yield break;
        }

        // can't be interrupted: swipe straight through your attacks
        currentAction = "Counter swipe";
        yield return Strike(StSwipe, clipSwipe, swipeActive, swipe, true, true, 0.72f, token);

        superArmor = false;

        if (token != actionToken)
            yield break;

        yield return Recover(ps.recoveryTime, token);
    }

    // Thunder stomp: clear warning (fists + chest flare), small hop,
    // then blue lightning around him that throws the player back.
    private IEnumerator StompRoutine(int token)
    {
        currentAction = "Thunder stomp";

        float speed = Mathf.Max(0.1f, stompWindupSpeed);
        float duration = clipDodge / speed;

        anim.SetFloat(PActionSpeed, speed);
        anim.CrossFadeInFixedTime(StDodge, 0.1f, 0, 0f);

        StartCoroutine(FistGlow(true, true, duration * 0.9f));

        float t = 0f;

        while (t < duration)
        {
            if (token != actionToken)
            {
                coreFlash = 0f;
                yield break;
            }

            coreFlash = Mathf.Lerp(0f, 4f, t / duration);

            t += Time.deltaTime;
            yield return null;
        }

        coreFlash = 0f;

        Vector3 p = transform.position;

        StartCoroutine(SlamLightning(p));

        if (CameraShake.Instance != null)
            CameraShake.Instance.Shake(1.3f, 0.4f);

        Play(impactSound, 1f, 0.9f);

        if (player != null && playerDamageable != null)
        {
            Vector3 a = player.position; a.y = 0f;
            Vector3 b = p; b.y = 0f;

            if (Vector3.Distance(a, b) <= stompRadius)
                DeliverHit(playerDamageable, player, stompDamage, stompKnockback, p, true);
        }

        anim.CrossFadeInFixedTime(StLocomotion, 0.25f);
        anim.SetFloat(PActionSpeed, 1f);
    }


    private void UpdateLocomotionAnim()
    {
        float speed = busy ? 0f : new Vector3(moveVelocity.x, 0f, moveVelocity.z).magnitude;

        float targetValue;
        float animSpeed;

        if (speed < 0.05f)
        {
            targetValue = 0f;
            animSpeed = 1f;
        }
        else if (!runGait)
        {
            targetValue = 1f;
            animSpeed = Mathf.Clamp(speed / (WalkClipSpeed * Scale), 0.7f, 1.8f);
        }
        else
        {
            targetValue = 2f;
            animSpeed = Mathf.Clamp(speed / (RunClipSpeed * Scale), 0.8f, 2.6f);
        }

        locomotionValue = Mathf.MoveTowards(locomotionValue, targetValue, Time.deltaTime * 5f);

        anim.SetFloat(PLocomotion, locomotionValue);
        anim.SetFloat(PMoveSpeed, animSpeed);
    }

    private void UpdateFootsteps()
    {
        float speed = busy ? 0f : moveVelocity.magnitude;

        if (speed < 0.3f)
        {
            stepTimer = 0f;
            return;
        }

        stepTimer -= Time.deltaTime;

        if (stepTimer > 0f)
            return;

        // two steps per animation cycle
        float cycle = runGait ? 0.87f : 1.43f;
        float animSpeed = anim.GetFloat(PMoveSpeed);

        stepTimer = cycle / Mathf.Max(0.5f, animSpeed) * 0.5f;

        Play(stepSound, runGait ? 0.9f : 0.6f, UnityEngine.Random.Range(0.85f, 1.05f));

        if (phase == Phase.Aggressive && runGait)
            Spawn(dustEffect, transform.position, 2f);
    }

    private void PushPlayer(Vector3 direction, float distance)
    {
        if (playerBody == null || distance <= 0f)
            return;

        StartCoroutine(PushRoutine(direction, distance));
    }

    private IEnumerator PushRoutine(Vector3 direction, float distance)
    {
        float duration = 0.25f;
        float t = 0f;
        float previous = 0f;

        while (t < duration && playerBody != null && playerBody.enabled)
        {
            t += Time.deltaTime;

            float k = Mathf.Clamp01(t / duration);
            float eased = 1f - (1f - k) * (1f - k);

            playerBody.Move(direction * (eased - previous) * distance);
            previous = eased;

            yield return null;
        }
    }

    // =================================================================
    // FISTS + EFFECTS
    // =================================================================

    private void SetFists(bool left, bool right, AttackSettings attack)
    {
        if (left && leftFist != null) leftFist.Activate(attack.damage, attack.knockback);
        if (right && rightFist != null) rightFist.Activate(attack.damage, attack.knockback);

        SetTrails(left, right, true);
    }

    private void DisableFists()
    {
        if (leftFist != null) leftFist.Deactivate();
        if (rightFist != null) rightFist.Deactivate();

        SetTrails(true, true, false);
    }

    private void BuildFistEffects()
    {
        Transform[] hands = { anim.GetBoneTransform(HumanBodyBones.LeftHand), anim.GetBoneTransform(HumanBodyBones.RightHand) };

        fistLights = new Light[2];
        fistTrails = new TrailRenderer[2];

        Shader shader = Shader.Find("Sprites/Default");
        Material trailMat = shader != null ? new Material(shader) : null;

        for (int i = 0; i < 2; i++)
        {
            if (hands[i] == null)
                continue;

            GameObject fx = new GameObject("FistFX");
            fx.transform.SetParent(hands[i], false);

            Light l = fx.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = fistGlowColor;
            l.range = 2.5f * Scale;
            l.intensity = 0f;
            l.shadows = LightShadows.None;
            fistLights[i] = l;

            TrailRenderer tr = fx.AddComponent<TrailRenderer>();
            tr.time = 0.16f;
            tr.minVertexDistance = 0.02f;
            tr.widthCurve = new AnimationCurve(new Keyframe(0f, 0.45f * Scale), new Keyframe(1f, 0f));
            tr.emitting = false;
            tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            tr.receiveShadows = false;

            if (trailMat != null)
                tr.sharedMaterial = trailMat;

            Gradient g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.Lerp(fistGlowColor, Color.white, 0.4f), 0f), new GradientColorKey(fistGlowColor, 1f) },
                new[] { new GradientAlphaKey(0.75f, 0f), new GradientAlphaKey(0f, 1f) });
            tr.colorGradient = g;

            fistTrails[i] = tr;
        }

        // a deep glow in the chest, used in phase 3
        Transform chest = anim.GetBoneTransform(HumanBodyBones.Chest);

        if (chest != null)
        {
            GameObject core = new GameObject("CoreGlow");
            core.transform.SetParent(chest, false);

            coreLight = core.AddComponent<Light>();
            coreLight.type = LightType.Point;
            coreLight.color = fistGlowColor;
            coreLight.range = 4f * Scale;
            coreLight.intensity = 0f;
            coreLight.shadows = LightShadows.None;
        }
    }

    private void SetTrails(bool left, bool right, bool on)
    {
        if (fistTrails == null)
            return;

        if (left && fistTrails[0] != null) fistTrails[0].emitting = on;
        if (right && fistTrails[1] != null) fistTrails[1].emitting = on;
    }

    private IEnumerator FistGlow(bool left, bool right, float rise)
    {
        rise = Mathf.Max(0.05f, rise);

        telegraphLeft = left;
        telegraphRight = right;

        float t = 0f;

        while (t < rise + 0.35f)
        {
            float k = t < rise ? t / rise : 1f - (t - rise) / 0.35f;
            fistTelegraph = Mathf.Clamp01(k) * 4f;

            t += Time.deltaTime;
            yield return null;
        }

        fistTelegraph = 0f;
    }

    private void SetAura(bool on)
    {
        if (on)
        {
            if (activeAura == null && phase3AuraEffect != null)
            {
                Transform hips = anim.GetBoneTransform(HumanBodyBones.Hips);
                activeAura = Instantiate(phase3AuraEffect, hips != null ? hips : transform);
                activeAura.transform.localPosition = Vector3.zero;
            }
        }
        else
        {
            if (activeAura != null)
                Destroy(activeAura);

            if (coreLight != null)
                coreLight.intensity = 0f;

            SetEmission(Color.black);
        }
    }

    // Teal glow taken from his claws: fists flare before a strike; in phase 3
    // the claws and chest pulse constantly.
    private void UpdateEnragedGlow()
    {
        bool enraged = phase == Phase.Aggressive && !dead;
        float pulse = 0.6f + 0.4f * Mathf.Sin(Time.time * 4f);
        float idleGlow = enraged ? 0.9f * pulse : 0f;

        if (fistLights != null)
        {
            if (fistLights[0] != null) fistLights[0].intensity = Mathf.Max(idleGlow, telegraphLeft ? fistTelegraph : 0f);
            if (fistLights[1] != null) fistLights[1].intensity = Mathf.Max(idleGlow, telegraphRight ? fistTelegraph : 0f);
        }

        if (coreLight != null)
            coreLight.intensity = Mathf.Max(enraged ? 1.8f * pulse : 0f, coreFlash);
    }

    private void TriggerHitReaction(int damage)
    {
        if (dead)
            return;

        Vector3 fromPlayer = -FlatDirToPlayer();

        // tilt axis: makes the upper body lean away from the player
        hitReactAxis = Vector3.Cross(Vector3.up, fromPlayer).normalized;
        hitReactStrength = Mathf.Clamp(0.6f + damage / 40f, 0.6f, 1.4f);
        hitReactStart = Time.time;

        // pushed back a little (much less while committed to an attack or airborne)
        if (!airborne && !transitioning)
            Displace(fromPlayer * hitPushback * (busy ? 0.35f : 1f));
    }

    // runs after the Animator, so the flinch is layered on top of any animation
    private void LateUpdate()
    {
        float t = Time.time - hitReactStart;

        if (t < 0f || t > hitReactDuration || hitReactAxis == Vector3.zero)
            return;

        // snap back fast, settle slowly
        float rise = Mathf.Clamp01(t / 0.05f);
        float fall = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.05f, hitReactDuration, t));
        float angle = hitReactAngle * hitReactStrength * rise * fall;

        Lean(boneSpine, angle * 0.35f);
        Lean(boneChest, angle * 0.45f);
        Lean(boneNeck, angle * 0.3f);
        Lean(boneHead, angle * 0.4f);
    }

    private void Lean(Transform bone, float angle)
    {
        if (bone != null)
            bone.rotation = Quaternion.AngleAxis(angle, hitReactAxis) * bone.rotation;
    }


    private void SetEmission(Color c)
    {
        if (bodyRenderers == null)
            return;

        foreach (Renderer r in bodyRenderers)
        {
            if (r == null) continue;

            foreach (Material m in r.materials)
            {
                if (m == null || !m.HasProperty("_EmissionColor")) continue;

                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", c);
            }
        }
    }

    private void Spawn(GameObject prefab, Vector3 position, float lifetime)
    {
        float scale = 1f;

        if (prefab == dustEffect) scale = dustScale;
        else if (prefab == slamImpactEffect) scale = slamEffectScale;
        else if (prefab == phaseShockwaveEffect) scale = shockwaveScale;

        SpawnScaled(prefab, position, lifetime, scale);
    }

    /// Spawns an effect at a size. Particle systems are switched to follow the
    /// object's scale so the whole effect shrinks / grows together.
    public static GameObject SpawnScaled(GameObject prefab, Vector3 position, float lifetime, float scale)
    {
        if (prefab == null)
            return null;

        GameObject fx = Instantiate(prefab, position, Quaternion.identity);

        if (!Mathf.Approximately(scale, 1f))
        {
            foreach (ParticleSystem ps in fx.GetComponentsInChildren<ParticleSystem>(true))
            {
                ParticleSystem.MainModule main = ps.main;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            }

            fx.transform.localScale = Vector3.one * scale;
        }

        Destroy(fx, lifetime);
        return fx;
    }

    private void Play(AudioClip clip, float volume, float pitch)
    {
        if (clip == null || audioSource == null)
            return;

        audioSource.pitch = pitch;
        audioSource.PlayOneShot(clip, volume);
    }

    // =================================================================
    // PLAYER
    // =================================================================

    private void FindPlayer(bool force)
    {
        if (!force && player != null && player.gameObject.activeInHierarchy)
            return;

        GameObject found = GameObject.FindWithTag("Player");

        if (found == null)
            return;

        player = found.transform;
        playerController = found.GetComponent<PlayerController>();
        playerBody = found.GetComponent<CharacterController>();
        playerDamageable = found.GetComponent<IDamageable>();
        playerHealth = found.GetComponent<PlayerHealth>();
    }

    private float DistanceToPlayer()
    {
        if (player == null)
            return float.MaxValue;

        Vector3 a = transform.position; a.y = 0f;
        Vector3 b = player.position; b.y = 0f;

        return Vector3.Distance(a, b);
    }

    private Vector3 FlatDirToPlayer()
    {
        if (player == null)
            return transform.forward;

        Vector3 d = player.position - transform.position;
        d.y = 0f;

        return d.sqrMagnitude > 0.0001f ? d.normalized : transform.forward;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.5f, 0f, 0.4f);
        Gizmos.DrawWireSphere(transform.position, punch.range);
        Gizmos.color = new Color(1f, 0f, 0f, 0.3f);
        Gizmos.DrawWireSphere(transform.position, slamMinDistance);
        Gizmos.DrawWireSphere(transform.position, slam.range);
    }
}
