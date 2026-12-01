using System;
using Unity.MLAgents;
using Unity.MLAgents.Actuators;
using Unity.MLAgents.Sensors;
using UnityEngine;
using UnityEngine.InputSystem;

// =====================================================================
// BossRLAgent  =  the boss's "brain connector"  (reusable for any boss)
//
// Put it on a boss that has an IRLBossBody script. It does 3 things:
//   1) EYES    : collects numbers about the fight (CollectObservations)
//   2) HANDS   : turns the brain's choice into boss actions (OnActionReceived)
//   3) RULES   : hides actions that are impossible right now (action mask)
//
// It does NOT give rewards. Rewards belong to the training arena, so the
// same agent works in the real game (no rewards, just the trained model).
//
// SETUP in Behavior Parameters (BossRLSetup tool does this for you):
//   Vector Observation Space Size = 53   (ObservationCount below)
//   Discrete Branches             = 2    sizes: 5 and 6
//
// ACTIONS
//   Branch 0 (move):   0 stand  1 advance  2 retreat  3 strafe left  4 strafe right
//   Branch 1 (combat): 0 nothing  1 swing 1  2 swing 2  3 swing 3  4 run attack  5 block
// =====================================================================

// How strict the rules of the action mask are.
public enum BossTactics
{
    // Old rules: always chase, always attack when in reach, no strafing.
    ForcedAggressive = 0,

    // The boss decides: it may also hold its distance, back away and strafe (defensive play).
    Flexible = 1
}

// One decision of the AI boss, for the debug recorder (what it saw and what it chose).
public struct BossDecision
{
    public float time;
    public float distance;
    public int opponentAttackType;
    public bool opponentBlocking;
    public int activity;
    public bool couldAct;
    public float attackReadyIn;
    public float blockReadyIn;
    public float dodgeReadyIn;
    public float bossHealth;
    public int move;
    public int combat;
    public bool started;
}

public class BossRLAgent : Agent
{
    public const int ObservationCount = 53;
    public const int MoveChoices = 5;
    public const int CombatChoices = 6;

    // brains trained WITH the dodge action: 54 inputs, combat branch has 2 more choices (6 = dodge left, 7 = dodge right)
    public const int ObservationCountWithDodge = 54;
    public const int CombatChoicesWithDodge = 8;

    // distance rules of the action mask, in multiples of the melee range
    // closer than this (in melee ranges) the boss may strafe / back off; farther away it must chase
    private const float CloseFightFactor = 1.6f;

    // Flexible mode: farther than this (in melee ranges) the boss must chase, so it can never run away or stall far off
    private const float MaxSpacingFactor = 3.2f;
    // (the old VeryFarFactor rule was merged into CloseFightFactor)

    [Header("Opponent (the player)")]
    [Tooltip("Leave empty to find the object tagged Player.")]
    [SerializeField] private GameObject opponent;

    [Header("What the boss sees")]
    [Tooltip("Distances are divided by this, so the number stays between 0 and 1.")]
    [SerializeField] private float observationRange = 15f;

    [Tooltip("Cooldown seconds are divided by this.")]
    [SerializeField] private float readyScale = 3f;

    [Tooltip("Player speed (m/s) that counts as 1.0.")]
    [SerializeField] private float opponentSpeedScale = 5f;

    [Header("Walking (fraction of top speed)")]
    [SerializeField, Range(0f, 1f)] private float retreatSpeed = 0.6f;
    [SerializeField, Range(0f, 1f)] private float strafeSpeed = 0.7f;

    [Header("Tactics")]
    [Tooltip("ForcedAggressive = old rules (always chase, always attack in reach). Flexible = the boss may also hold back, back away and strafe, so it can play defensively.")]
    [SerializeField] private BossTactics tactics = BossTactics.ForcedAggressive;

    [Tooltip("Flexible mode only: allow strafing left and right.")]
    [SerializeField] private bool allowStrafe = true;

    [Tooltip("ON only for brains trained with the dodge action (54 inputs, 8 combat choices). OFF for older brains.")]
    [SerializeField] private bool useDodge = false;

    [Header("Test")]
    [Tooltip("Only for Behavior Type = Heuristic Only (or no Python/model). ON = random actions (smoke test). OFF = keyboard.")]
    [SerializeField] private bool randomHeuristic = false;


    /// A new episode started. The training arena listens to reset the fight.
    public event Action EpisodeBegan;

    /// The boss really started a swing (1-3), run attack (4) or block (5).
    public event Action<int> CombatActionStarted;

    /// Fired after every decision (used by BossRLDebugRecorder).
    public event Action<BossDecision> DecisionMade;


    private IRLBossBody body;
    private PlayerCombatAnalyzer analyzer;
    private ICombatant opponentCombatant;

    private Vector3 lastOpponentPosition;
    private float lastCollectTime;
    private bool hasLastPosition;
    private Vector3 opponentVelocity;


    public IRLBossBody Body { get { return body; } }
    public GameObject Opponent { get { return opponent; } }


    // ---------------------------------------------------------------
    // SETUP
    // ---------------------------------------------------------------

    public override void Initialize()
    {
        body = GetComponent<IRLBossBody>();

        analyzer = GetComponent<PlayerCombatAnalyzer>();

        if (body == null)
        {
            Debug.LogError("BossRLAgent: this object has no script that implements IRLBossBody.");

            return;
        }

        body.RL_SetExternalControl(true);

        if (opponent == null)
            opponent = GameObject.FindGameObjectWithTag("Player");

        if (opponent != null)
            SetOpponent(opponent);
    }

    /// Tell the agent who it fights (the real player, or the fake training player).
    public void SetOpponent(GameObject newOpponent)
    {
        opponent = newOpponent;

        opponentCombatant = opponent != null ? opponent.GetComponent<ICombatant>() : null;

        if (body != null && opponent != null)
            body.RL_SetTarget(opponent.transform);

        if (analyzer != null && opponent != null)
            analyzer.SetPlayer(opponent);

        hasLastPosition = false;
    }

    public override void OnEpisodeBegin()
    {
        hasLastPosition = false;

        opponentVelocity = Vector3.zero;

        if (analyzer != null)
            analyzer.ResetStats();

        if (EpisodeBegan != null)
            EpisodeBegan();
    }


    // ---------------------------------------------------------------
    // EYES
    // ---------------------------------------------------------------

    public override void CollectObservations(VectorSensor sensor)
    {
        if (body == null)
        {
            for (int i = 0; i < (useDodge ? ObservationCountWithDodge : ObservationCount); i++)
                sensor.AddObservation(0f);

            return;
        }

        // ---- the boss itself (9) ----
        sensor.AddObservation(body.HealthPercent);

        int activity = body.ActivityId;

        for (int i = 0; i < 5; i++)
            sensor.AddObservation(activity == i ? 1f : 0f);

        sensor.AddObservation(1f - Mathf.Clamp01(body.AttackReadyIn / readyScale));

        sensor.AddObservation(1f - Mathf.Clamp01(body.BlockReadyIn / readyScale));

        sensor.AddObservation(body.CanAct ? 1f : 0f);


        // ---- the opponent, seen from the boss (14) ----
        bool hasOpponent =
            opponentCombatant != null &&
            opponentCombatant.CombatTransform != null;

        float distance = observationRange;

        Vector3 flatDirection = body.BodyTransform.forward;

        if (hasOpponent)
        {
            Vector3 opponentPosition = opponentCombatant.CombatTransform.position;

            Vector3 diff = opponentPosition - body.BodyTransform.position;

            diff.y = 0f;

            distance = diff.magnitude;

            if (distance > 0.0001f)
                flatDirection = diff / distance;

            UpdateOpponentVelocity(opponentPosition);
        }

        Vector3 local = body.BodyTransform.InverseTransformDirection(flatDirection);

        sensor.AddObservation(Mathf.Clamp01(distance / observationRange));

        sensor.AddObservation(local.x);

        sensor.AddObservation(local.z);

        int attackType = hasOpponent ? Mathf.Clamp(opponentCombatant.AttackType, 0, 4) : 0;

        for (int i = 0; i < 5; i++)
            sensor.AddObservation(attackType == i ? 1f : 0f);

        sensor.AddObservation(hasOpponent && opponentCombatant.IsBlocking ? 1f : 0f);

        sensor.AddObservation(hasOpponent && opponentCombatant.IsDodging ? 1f : 0f);

        Vector3 side = Vector3.Cross(Vector3.up, flatDirection);

        float closing = Mathf.Clamp(-Vector3.Dot(opponentVelocity, flatDirection) / opponentSpeedScale, -1f, 1f);

        float lateral = Mathf.Clamp(Vector3.Dot(opponentVelocity, side) / opponentSpeedScale, -1f, 1f);

        sensor.AddObservation(closing);

        sensor.AddObservation(lateral);

        sensor.AddObservation(distance <= body.MeleeRange ? 1f : 0f);

        sensor.AddObservation(distance <= body.RunAttackRange ? 1f : 0f);


        // ---- the player's habits (9) ----
        if (analyzer != null)
        {
            sensor.AddObservation(analyzer.AttackFrequency);
            sensor.AddObservation(analyzer.DodgeFrequency);
            sensor.AddObservation(analyzer.BlockTendency);
            sensor.AddObservation(analyzer.ApproachTendency);
            sensor.AddObservation(analyzer.RetreatTendency);
            sensor.AddObservation(analyzer.Aggression);
            sensor.AddObservation(analyzer.Defensiveness);
            sensor.AddObservation(analyzer.Repetition);
            sensor.AddObservation(analyzer.BehaviorChange);
        }
        else
        {
            for (int i = 0; i < 9; i++)
                sensor.AddObservation(0f);
        }


        // ---- the player's last 3 actions (3 x 7 = 21) ----
        for (int ago = 0; ago < 3; ago++)
        {
            int action = analyzer != null ? (int)analyzer.GetRecentAction(ago) : 0;

            for (int i = 0; i < 7; i++)
                sensor.AddObservation(action == i ? 1f : 0f);
        }

        // last number, only for brains trained with dodge: how soon the boss can dodge again
        if (useDodge)
            sensor.AddObservation(1f - Mathf.Clamp01(body.DodgeReadyIn / readyScale));
    }

    private void UpdateOpponentVelocity(Vector3 position)
    {
        float now = Time.time;

        if (hasLastPosition)
        {
            float dt = now - lastCollectTime;

            if (dt > 0.0001f)
            {
                Vector3 velocity = (position - lastOpponentPosition) / dt;

                velocity.y = 0f;

                opponentVelocity = Vector3.Lerp(opponentVelocity, velocity, 0.6f);
            }
        }

        lastOpponentPosition = position;

        lastCollectTime = now;

        hasLastPosition = true;
    }


    // ---------------------------------------------------------------
    // RULES (hide impossible actions so the brain does not waste time)
    // ---------------------------------------------------------------

public override void WriteDiscreteActionMask(IDiscreteActionMask actionMask)
    {
        if (body == null)
            return;

        if (!body.CanAct)
        {
            // busy (swinging, hit, recovering...): only "nothing" is possible
            for (int i = 1; i < MoveChoices; i++)
                actionMask.SetActionEnabled(0, i, false);

            for (int i = 1; i < (useDodge ? CombatChoicesWithDodge : CombatChoices); i++)
                actionMask.SetActionEnabled(1, i, false);

            return;
        }

        float distance = FlatDistanceToOpponent();

        float melee = body.MeleeRange;

        bool attackReady = body.AttackReadyIn <= 0f;

        bool inMeleeReach = distance <= melee * 1.25f;

        bool underAttack =
            opponentCombatant != null &&
            opponentCombatant.AttackType != 0 &&
            distance <= melee * 2.5f;


        // ATTACK RULES (both modes): swing only when the player is in reach, run attack only to close a gap.
        for (int i = 1; i <= 3; i++)
            actionMask.SetActionEnabled(1, i, attackReady && inMeleeReach);

        bool gapCloser = distance > melee * 1.5f && distance <= body.RunAttackRange;

        actionMask.SetActionEnabled(1, 4, attackReady && gapCloser);

        // BLOCK RULE (both modes): block only as an answer to a real attack from close by.
        actionMask.SetActionEnabled(1, 5, body.BlockReadyIn <= 0f && underAttack);


        // DODGE RULE: dive out of the way only as an answer to a real attack from close by.
        if (useDodge)
        {
            bool canDodge = body.DodgeReadyIn <= 0f && underAttack;

            actionMask.SetActionEnabled(1, 6, canDodge);
            actionMask.SetActionEnabled(1, 7, canDodge);
        }


        if (tactics == BossTactics.Flexible)
        {
            // FLEXIBLE: the boss chooses how to play. Only two limits:
            // 1) strafing can be switched off (no strafe animation yet)
            if (!allowStrafe)
            {
                actionMask.SetActionEnabled(0, 3, false);
                actionMask.SetActionEnabled(0, 4, false);
            }

            // 2) it can never run away or stall far off: beyond the spacing limit it must chase
            if (distance > melee * MaxSpacingFactor)
            {
                actionMask.SetActionEnabled(0, 0, false);
                actionMask.SetActionEnabled(0, 2, false);
                actionMask.SetActionEnabled(0, 3, false);
                actionMask.SetActionEnabled(0, 4, false);
            }

            return;
        }


        // FORCED AGGRESSIVE (the rules the first trained brain is used with)
        bool closeFight = distance <= melee * CloseFightFactor;

        // circling is not allowed
        actionMask.SetActionEnabled(0, 3, false);
        actionMask.SetActionEnabled(0, 4, false);

        // the boss must chase when the player is far, or when it can attack but is not in reach yet
        bool mustChase = !closeFight || (attackReady && !inMeleeReach);

        if (mustChase)
        {
            actionMask.SetActionEnabled(0, 0, false);
            actionMask.SetActionEnabled(0, 2, false);
        }

        // backing away is only allowed to recover between attacks, or to get out of an attack
        bool mayBackAway = closeFight && (!attackReady || underAttack);

        if (!mayBackAway)
            actionMask.SetActionEnabled(0, 2, false);

        // when the boss can swing and is not being attacked, doing nothing is not allowed
        if (attackReady && inMeleeReach && !underAttack)
            actionMask.SetActionEnabled(1, 0, false);
    }

private float FlatDistanceToOpponent()
    {
        if (opponentCombatant == null || opponentCombatant.CombatTransform == null || body == null)
            return observationRange;

        Vector3 diff = opponentCombatant.CombatTransform.position - body.BodyTransform.position;

        diff.y = 0f;

        return diff.magnitude;
    }



    // ---------------------------------------------------------------
    // HANDS
    // ---------------------------------------------------------------

    public override void OnActionReceived(ActionBuffers actions)
    {
        if (body == null || body.IsDead)
            return;

        bool couldAct = body.CanAct;

        int move = actions.DiscreteActions[0];

        int combat = actions.DiscreteActions[1];

        float forward = 0f;

        float strafe = 0f;

        switch (move)
        {
            case 1: forward = 1f; break;
            case 2: forward = -retreatSpeed; break;
            case 3: strafe = -strafeSpeed; break;
            case 4: strafe = strafeSpeed; break;
        }

        body.RL_Move(forward, strafe);

        bool started = false;

        switch (combat)
        {
            case 1: started = body.RL_TryMelee(0); break;
            case 2: started = body.RL_TryMelee(1); break;
            case 3: started = body.RL_TryMelee(2); break;
            case 4: started = body.RL_TryRunAttack(); break;
            case 5: started = body.RL_TryBlock(); break;
            case 6: started = useDodge && body.RL_TryDodge(-1); break;
            case 7: started = useDodge && body.RL_TryDodge(1); break;
        }

        if (started && CombatActionStarted != null)
            CombatActionStarted(combat);

        if (DecisionMade != null)
        {
            BossDecision decision = new BossDecision();

            decision.time = Time.time;
            decision.distance = FlatDistanceToOpponent();
            decision.opponentAttackType = opponentCombatant != null ? opponentCombatant.AttackType : -1;
            decision.opponentBlocking = opponentCombatant != null && opponentCombatant.IsBlocking;
            decision.activity = body.ActivityId;
            decision.couldAct = couldAct;
            decision.attackReadyIn = body.AttackReadyIn;
            decision.blockReadyIn = body.BlockReadyIn;
            decision.dodgeReadyIn = body.DodgeReadyIn;
            decision.bossHealth = body.HealthPercent;
            decision.move = move;
            decision.combat = combat;
            decision.started = started;

            DecisionMade(decision);
        }
    }


    // ---------------------------------------------------------------
    // KEYBOARD TEST  (Behavior Type = Heuristic Only)
    // W advance, S retreat, A / D strafe, 1 2 3 swings, R run attack, B block
    // ---------------------------------------------------------------

    public override void Heuristic(in ActionBuffers actionsOut)
    {
        ActionSegment<int> discrete = actionsOut.DiscreteActions;

        discrete[0] = 0;

        discrete[1] = 0;

        if (randomHeuristic)
        {
            discrete[0] = UnityEngine.Random.value < 0.5f ? 1 : UnityEngine.Random.Range(0, MoveChoices);

            discrete[1] = UnityEngine.Random.value < 0.3f ? UnityEngine.Random.Range(1, useDodge ? CombatChoicesWithDodge : CombatChoices) : 0;

            return;
        }

        Keyboard keyboard = Keyboard.current;

        if (keyboard == null)
            return;

        if (keyboard.wKey.isPressed) discrete[0] = 1;
        else if (keyboard.sKey.isPressed) discrete[0] = 2;
        else if (keyboard.aKey.isPressed) discrete[0] = 3;
        else if (keyboard.dKey.isPressed) discrete[0] = 4;

        if (keyboard.digit1Key.isPressed) discrete[1] = 1;
        else if (keyboard.digit2Key.isPressed) discrete[1] = 2;
        else if (keyboard.digit3Key.isPressed) discrete[1] = 3;
        else if (keyboard.rKey.isPressed) discrete[1] = 4;
        else if (keyboard.bKey.isPressed) discrete[1] = 5;
        else if (useDodge && keyboard.qKey.isPressed) discrete[1] = 6;
        else if (useDodge && keyboard.eKey.isPressed) discrete[1] = 7;
    }
}
