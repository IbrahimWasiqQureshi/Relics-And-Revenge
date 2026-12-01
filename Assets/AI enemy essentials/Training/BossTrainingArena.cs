using UnityEngine;
using UnityEngine.AI;

// =====================================================================
// BossTrainingArena  =  the referee (TRAINING ONLY)
//
// One arena = one boss + one fake player + this script.
// It does 3 jobs:
//   1) puts both fighters at the start of every episode (fight)
//   2) gives the boss agent its rewards (the numbers come from BossRewardSettings)
//   3) ends the episode: player dead (win), boss dead (lose) or time out
//
// It is NOT used in the real game. The real game only needs the boss,
// the BossRLAgent and the trained model file.
//
// To train faster later, copy the whole arena (boss + bot + this) several
// times in the scene. Each copy trains the same brain.
// =====================================================================

public class BossTrainingArena : MonoBehaviour
{
    [Header("Who fights")]
    [SerializeField] private BossRLAgent agent;
    [SerializeField] private FakePlayerBot bot;
    [SerializeField] private BossRewardSettings rewards;

    [Header("Where")]
    [SerializeField] private Transform bossSpawn;
    [SerializeField] private Transform botSpawn;
    [Tooltip("Random offset (meters) so the fight never starts exactly the same way.")]
    [SerializeField] private float spawnJitter = 1.5f;
    [Tooltip("The fake player stays inside this circle around the arena center (this object).")]
    [SerializeField] private float arenaRadius = 12f;

    [Header("Debug")]
    [SerializeField] private bool logEpisodes = false;
    [SerializeField] private bool showStats = true;


    private IRLBossBody body;

    private float episodeTime;
    private float prevDistance;
    private float counterWindowUntil;
    private bool hasPrevDistance;
    private bool episodeOver;
    private bool wired;

    private int wins;
    private int losses;
    private int timeouts;

    // counters for one fight (shown in the log) and for all fights (shown in the box)
    private int epSwings;
    private int epHits;
    private int epDamage;
    private int epBlockedByPlayer;
    private int epDodged;
    private int epBossHits;
    private int totalSwings;
    private int totalHits;

    // totals over ALL arenas in the scene (the stats box shows these)
    private static int allArenas;
    private static int allWins;
    private static int allLosses;
    private static int allTimeouts;
    private static int allSwings;
    private static int allHits;

    // results per fake-player style (index = FakePlayerStyle)
    private static readonly int[] styleWins = new int[6];
    private static readonly int[] styleLosses = new int[6];
    private static readonly int[] styleTimeouts = new int[6];

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        allArenas = 0;
        allWins = 0;
        allLosses = 0;
        allTimeouts = 0;
        allSwings = 0;
        allHits = 0;

        System.Array.Clear(styleWins, 0, styleWins.Length);
        System.Array.Clear(styleLosses, 0, styleLosses.Length);
        System.Array.Clear(styleTimeouts, 0, styleTimeouts.Length);
    }


    // ---------------------------------------------------------------
    // SETUP
    // ---------------------------------------------------------------

    private void Start()
    {
        if (agent == null || bot == null || rewards == null || bossSpawn == null || botSpawn == null)
        {
            Debug.LogError("BossTrainingArena: assign agent, bot, rewards, bossSpawn and botSpawn.", this);

            enabled = false;

            return;
        }

        body = agent.GetComponent<IRLBossBody>();

        if (body == null)
        {
            Debug.LogError("BossTrainingArena: the agent has no IRLBossBody on it.", this);

            enabled = false;

            return;
        }

        bot.SetTarget(agent.transform);

        bot.SetThreatSource(BossIsDangerous);

        agent.SetOpponent(bot.gameObject);

        bot.Damaged += OnBotDamaged;
        bot.HitDodged += OnBotDodged;
        bot.AttackSwung += OnBotSwung;
        bot.Died += OnBotDied;

        body.DamageTaken += OnBossDamaged;
        body.HitBlocked += OnBossBlocked;
        body.HitDodged += OnBossDodged;
        body.BodyDied += OnBossDied;

        agent.CombatActionStarted += OnCombatAction;
        agent.EpisodeBegan += ResetEpisode;

        wired = true;

        allArenas++;

        ResetEpisode();
    }

    private void OnDestroy()
    {
        if (!wired)
            return;

        bot.Damaged -= OnBotDamaged;
        bot.HitDodged -= OnBotDodged;
        bot.AttackSwung -= OnBotSwung;
        bot.Died -= OnBotDied;

        body.DamageTaken -= OnBossDamaged;
        body.HitBlocked -= OnBossBlocked;
        body.HitDodged -= OnBossDodged;
        body.BodyDied -= OnBossDied;

        agent.CombatActionStarted -= OnCombatAction;
        agent.EpisodeBegan -= ResetEpisode;
    }

    // The fake player may block / dodge when the boss is swinging.
    private bool BossIsDangerous()
    {
        int activity = body.ActivityId;

        return activity == 1 || activity == 2;
    }


    // ---------------------------------------------------------------
    // EPISODE
    // ---------------------------------------------------------------

    private void ResetEpisode()
    {
        if (!wired)
            return;

        Vector3 bossPosition = RandomSpot(bossSpawn.position, true);

        Vector3 botPosition = RandomSpot(botSpawn.position, false);

        Vector3 toBot = botPosition - bossPosition;

        toBot.y = 0f;

        if (toBot.sqrMagnitude < 0.01f)
            toBot = Vector3.forward;

        body.RL_Reset(bossPosition, Quaternion.LookRotation(toBot), rewards.bossTrainingHealth);

        bot.SetArena(transform.position, arenaRadius);

        bot.ResetBot(botPosition, Quaternion.LookRotation(-toBot));

        episodeTime = 0f;

        epSwings = 0;
        hasPrevDistance = false;
        counterWindowUntil = 0f;
        epHits = 0;
        epDamage = 0;
        epBlockedByPlayer = 0;
        epDodged = 0;
        epBossHits = 0;

        episodeOver = false;
    }

    private Vector3 RandomSpot(Vector3 center, bool onNavMesh)
    {
        Vector2 offset = Random.insideUnitCircle * spawnJitter;

        Vector3 spot = center + new Vector3(offset.x, 0f, offset.y);

        if (onNavMesh)
        {
            NavMeshHit hit;

            if (NavMesh.SamplePosition(spot, out hit, 3f, NavMesh.AllAreas))
                return hit.position;

            return center;
        }

        return spot;
    }

    private void FixedUpdate()
    {
        if (!wired || episodeOver)
            return;

        float dt = Time.fixedDeltaTime;

        episodeTime += dt;

        agent.AddReward(rewards.timePenaltyPerSecond * dt);

        Vector3 diff = bot.transform.position - body.BodyTransform.position;

        diff.y = 0f;

        float distance = diff.magnitude;

        // chasing: reward for closing the distance down to melee range, penalty for backing away.
        // Only CHANGES in distance count, so it cannot be farmed by standing still.
        float idealDistance = body.MeleeRange;

        if (hasPrevDistance)
        {
            float before = Mathf.Max(0f, prevDistance - idealDistance);
            float after = Mathf.Max(0f, distance - idealDistance);

            agent.AddReward(rewards.approachShapingPerMeter * (before - after));
        }

        prevDistance = distance;
        hasPrevDistance = true;

        if (distance < rewards.closenessRange)
        {
            float closeness = 1f - distance / rewards.closenessRange;

            agent.AddReward(rewards.closenessPerSecond * dt * closeness);
        }

        if (episodeTime >= rewards.maxEpisodeSeconds)
            Timeout();
    }

    private void Win()
    {
        if (episodeOver)
            return;

        episodeOver = true;

        wins++;

        allWins++;

        styleWins[(int)bot.CurrentStyle]++;

        if (logEpisodes)
            Debug.Log("Arena: WIN (player died) " + EpisodeSummary() + " after " + episodeTime.ToString("F1") + "s, player style " + bot.CurrentStyle, this);

        agent.AddReward(rewards.winReward);

        agent.EndEpisode();
    }

    private void Lose()
    {
        if (episodeOver)
            return;

        episodeOver = true;

        losses++;

        allLosses++;

        styleLosses[(int)bot.CurrentStyle]++;

        if (logEpisodes)
            Debug.Log("Arena: LOSE (boss died) " + EpisodeSummary() + " after " + episodeTime.ToString("F1") + "s, player style " + bot.CurrentStyle, this);

        agent.AddReward(rewards.loseReward);

        agent.EndEpisode();
    }

    private void Timeout()
    {
        if (episodeOver)
            return;

        episodeOver = true;

        timeouts++;

        allTimeouts++;

        styleTimeouts[(int)bot.CurrentStyle]++;

        if (logEpisodes)
            Debug.Log("Arena: TIMEOUT " + EpisodeSummary() + ", player style " + bot.CurrentStyle, this);

        agent.AddReward(rewards.timeoutReward);

        // time ran out, nobody really won: tell ML-Agents it was cut short
        agent.EpisodeInterrupted();
    }


    // ---------------------------------------------------------------
    // REWARD EVENTS
    // ---------------------------------------------------------------

    private void Give(float reward)
    {
        if (!episodeOver)
            agent.AddReward(reward);
    }

private string EpisodeSummary()
    {
        return "[swings " + epSwings + ", hits on player " + epHits + " (" + epDamage + " dmg), blocked by player " + epBlockedByPlayer + ", dodged " + epDodged + ", boss got hit " + epBossHits + "x]";
    }


    private void OnBotDamaged(int amount, bool blocked)
    {
        // counter-attack: the boss hurt the player right after blocking or evading an attack
        if (Time.time <= counterWindowUntil)
        {
            Give(rewards.counterAttackBonus);

            counterWindowUntil = 0f;
        }

        epHits++;
        totalHits++;
        allHits++;
        epDamage += amount;

        if (blocked)
            epBlockedByPlayer++;

        Give(rewards.damageDealt * amount / (float)bot.MaxHealth);

        if (blocked)
            Give(rewards.attackWasBlocked);
    }

    private void OnBotDodged()
    {
        epDodged++;

        Give(rewards.attackWasDodged);
    }

// The fake player swung. If it MISSED while the boss was close, the boss evaded it and now has an opening.
    private void OnBotSwung(int type, bool inRange)
    {
        if (inRange)
            return;

        Vector3 diff = bot.transform.position - body.BodyTransform.position;

        diff.y = 0f;

        if (diff.magnitude <= body.MeleeRange * 2f)
        {
            Give(rewards.evadedAttack);

            counterWindowUntil = Time.time + rewards.counterWindowSeconds;
        }
    }


    private void OnBotDied()
    {
        Win();
    }

    private void OnBossDamaged(int amount)
    {
        epBossHits++;

        Give(rewards.damageTaken * amount / (float)rewards.bossTrainingHealth);
    }

    private void OnBossBlocked()
    {
        Give(rewards.blockedAHit);

        counterWindowUntil = Time.time + rewards.counterWindowSeconds;
    }

// The boss dived out of the way and the player's hit passed through. Good defense, and an opening.
    private void OnBossDodged()
    {
        Give(rewards.dodgedHit);

        counterWindowUntil = Time.time + rewards.counterWindowSeconds;
    }


    private void OnBossDied()
    {
        Lose();
    }

    // 1-3 swing, 4 run attack, 5 block
    private void OnCombatAction(int action)
    {
        if (action >= 6)
            Give(rewards.dodgeUseCost);

        if (action >= 1 && action <= 4)
            {
            epSwings++;
            totalSwings++;
            allSwings++;

            Give(rewards.attackUseCost);
        }
    }


    // ---------------------------------------------------------------
    // DEBUG
    // ---------------------------------------------------------------

    private void OnGUI()
    {
        if (!showStats || !wired)
            return;

        int total = allWins + allLosses + allTimeouts;

        string text =
            "Boss RL arenas: " + allArenas + "  (numbers = ALL arenas)\n" +
            "Boss wins: " + allWins + "   Boss deaths: " + allLosses + "   Timeouts: " + allTimeouts + "\n" +
            "Fights: " + total + "   Player style: " + bot.CurrentStyle + "\n" +
            "Swings: " + allSwings + "   Hits on player: " + allHits + "\n" +
            "Boss HP: " + Mathf.RoundToInt(body.HealthPercent * 100f) + "%   Player HP: " + Mathf.RoundToInt(bot.HealthPercent * 100f) + "%";

        text += "\nBy player style (W = boss won, L = boss died, T = timeout):";

        string[] styleNames = System.Enum.GetNames(typeof(FakePlayerStyle));

        for (int i = 0; i < styleNames.Length; i++)
            text += "\n" + styleNames[i] + ":   W " + styleWins[i] + "   L " + styleLosses[i] + "   T " + styleTimeouts[i];

        GUI.Box(new Rect(10f, 10f, 420f, 107f + styleNames.Length * 15f), text);
    }
}
