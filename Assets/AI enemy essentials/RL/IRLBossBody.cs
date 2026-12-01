using System;
using UnityEngine;

// =====================================================================
// IRLBossBody  =  "what a boss must offer so the AI brain can drive it"
//
// BossRLAgent only talks to this interface. It knows nothing about Boss 1.
// For a new boss (Boss 2...), put a small script on it that implements
// this interface (the "adapter"). Then the same agent, the same fake player
// and the same training scene work for that boss too.
//
// Activity ids used for the AI's eyes:
//   0 = free (can start something)   1 = melee swing   2 = run attack
//   3 = blocking                     4 = busy (hit, recovering, dead...)
// =====================================================================

public interface IRLBossBody
{
    // ---------- read ----------
    Transform BodyTransform { get; }

    bool IsDead { get; }

    /// true when the boss is free to start a new action
    bool CanAct { get; }

    float HealthPercent { get; }

    bool IsBlocking { get; }

    int ActivityId { get; }

    /// distance where a normal swing can reach the player
    float MeleeRange { get; }

    /// distance where a run attack (gap closer) makes sense
    float RunAttackRange { get; }

    float MaxMoveSpeed { get; }

    /// seconds until the next attack is allowed (0 = ready)
    float AttackReadyIn { get; }

    /// seconds until the next block is allowed (0 = ready)
    float BlockReadyIn { get; }

    /// seconds until the next dodge is allowed (0 = ready)
    float DodgeReadyIn { get; }


    // ---------- control ----------
    /// ON = the AI decides. OFF = the normal scripted boss.
    void RL_SetExternalControl(bool on);

    void RL_SetTarget(Transform target);

    /// forward: +1 toward the player, negative = away. strafe: +1 right of the player direction.
    /// Values are fractions of the boss's top speed. The boss keeps facing the player.
    void RL_Move(float forward, float strafe);

    /// comboIndex 0..2. Returns false if the boss could not start it.
    bool RL_TryMelee(int comboIndex);

    bool RL_TryRunAttack();

    bool RL_TryBlock();

    /// direction -1 = dodge to the left, +1 = to the right (seen from the boss facing the player)
    bool RL_TryDodge(int direction);

    /// Revive and place the boss for a new training episode.
    void RL_Reset(Vector3 position, Quaternion rotation, int health);


    // ---------- events (used for rewards) ----------
    /// the boss lost this much health
    event Action<int> DamageTaken;

    /// an incoming hit was blocked
    event Action HitBlocked;

    /// the boss died
    event Action BodyDied;

    /// an incoming hit missed because the boss was dodging
    event Action HitDodged;
}
