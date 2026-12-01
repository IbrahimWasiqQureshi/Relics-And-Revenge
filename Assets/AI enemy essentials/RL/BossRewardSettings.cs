using UnityEngine;

// =====================================================================
// BossRewardSettings  =  the "score sheet" for one boss.
//
// Create one per boss:  Right-click in Project > Create > Boss RL > Reward Settings
// Change the numbers here, never in code. Boss 2 gets its own copy.
//
// Idea: BIG rewards for winning/losing, MEDIUM rewards for damage,
// SMALL rewards to guide good habits. Small must stay small, or the boss
// learns to farm the small rewards instead of fighting.
// =====================================================================

[CreateAssetMenu(menuName = "Boss RL/Reward Settings", fileName = "BossRewardSettings")]
public class BossRewardSettings : ScriptableObject
{
    [Header("Episode")]
    [Tooltip("An episode is one fight. It ends when someone dies or this time runs out.")]
    public float maxEpisodeSeconds = 45f;

    [Tooltip("Boss health during training. Smaller = shorter fights = faster learning.")]
    public int bossTrainingHealth = 100;

    [Header("Win / lose  (big)")]
    [Tooltip("The player died.")]
    public float winReward = 1f;

    [Tooltip("The boss died.")]
    public float loseReward = -1f;

    [Tooltip("Nobody died in time. Small penalty so the boss does not hide.")]
    public float timeoutReward = -0.3f;

    [Header("Damage  (medium)")]
    [Tooltip("Reward for hurting the player. Scaled: 100% of the player's health = this number.")]
    public float damageDealt = 1f;

    [Tooltip("Penalty for getting hurt. Scaled: 100% of the boss's health = this number.")]
    public float damageTaken = -1f;

    [Header("Fight skill  (small)")]
    [Tooltip("The boss blocked an incoming hit.")]
    public float blockedAHit = 0.05f;

    [Tooltip("The boss swung and the player blocked it.")]
    public float attackWasBlocked = -0.03f;

    [Tooltip("The boss swung and the player dodged it.")]
    public float attackWasDodged = -0.03f;

    [Tooltip("Cost of every swing / run attack. Stops pointless spamming.")]
    public float attackUseCost = -0.004f;

    [Header("Every second  (tiny)")]
    [Tooltip("Pushes the boss to finish the fight.")]
    public float timePenaltyPerSecond = -0.01f;

    [Tooltip("Small reward for staying near the player (scaled by how close).")]
    public float closenessPerSecond = 0.02f;

    [Tooltip("Closeness reward only counts inside this distance (meters).")]
    public float closenessRange = 8f;

    [Header("Chasing  (small, cannot be farmed)")]
    [Tooltip("Reward per meter for getting closer to the player while farther than melee range, and a penalty for backing away. Only changes in distance count, so standing still earns nothing.")]
    public float approachShapingPerMeter = 0.05f;

    [Header("Defensive play  (small)")]
    [Tooltip("The player swung at the boss and missed because the boss moved out of the way.")]
    public float evadedAttack = 0.05f;

    [Tooltip("After the boss blocks or evades an attack it has an 'opening' for this many seconds.")]
    public float counterWindowSeconds = 1.5f;

    [Tooltip("Bonus when the boss hurts the player during that opening (a counter-attack).")]
    public float counterAttackBonus = 0.3f;

    [Tooltip("The boss dived out of the way and the hit passed through it.")]
    public float dodgedHit = 0.1f;

    [Tooltip("Cost of every dodge. Stops dodging for no reason.")]
    public float dodgeUseCost = -0.01f;
}
