using UnityEngine;
using System;
using BossRL;

// RL COPY of BossHealth. Same behaviour, but talks to BossControllerRL.
[RequireComponent(typeof(BossControllerRL))]
public class BossHealthRL : MonoBehaviour, IDamageable
{
    [Header("Health")]
    [SerializeField] private int maxHealth = 1000;

    [SerializeField] private BossHealthBarUI healthBar;


    [Header("Death")]
    [SerializeField] private float destroyAfter = 3f;

    [Tooltip("Turn OFF for RL training so the boss can be revived for the next episode.")]
    [SerializeField] private bool destroyOnDeath = true;

    // Events used by the RL training (anything else can listen too).
    public event Action<int> Damaged;
    public event Action Blocked;
    public event Action Died;
    public event Action HitDodged;


    private int currentHealth;

    private bool isDead;

    [Tooltip("One swing must hurt only once. The sword trigger can re-enter the boss several times during one swing, so hits closer together than this (seconds) count as the same hit.")]
    [SerializeField] private float sameSwingWindow = 0.3f;

    private float lastHitTime = -10f;

    private BossControllerRL controller;

    private Animator animator;


    private void Start()
    {
        currentHealth = maxHealth;

        controller = GetComponent<BossControllerRL>();

        animator = GetComponent<Animator>();

        if (healthBar != null)
        {
            healthBar.SetMaxHealth(maxHealth);

            healthBar.SetHealth(currentHealth);

            // The health bar is NOT shown here.
            // BossControllerRL shows it when the player enters detection range.
        }
    }


    public void TakeDamage(int damage)
    {
        if (isDead)
            return;

        if (damage <= 0)
            return;

        // same swing hitting twice: ignore the repeat
        if (Time.time - lastHitTime < sameSwingWindow)
            return;

        lastHitTime = Time.time;

        // diving out of the way: the hit passes through
        if (controller != null && controller.IsInvulnerable)
        {
            if (HitDodged != null)
                HitDodged();

            return;
        }

        if (controller != null && controller.TryBlock())
        {
            // (log removed: it slows training)

            if (Blocked != null)
                Blocked();

            return;
        }

        currentHealth -= damage;

        currentHealth = Mathf.Max(currentHealth, 0);

        // (log removed: it slows training)

        if (Damaged != null)
            Damaged(damage);

        if (healthBar != null)
        {
            healthBar.SetHealth(currentHealth);
        }

        if (currentHealth <= 0)
        {
            Die();

            return;
        }

        if (controller != null)
        {
            controller.NotifyHit();
        }

        if (animator != null)
        {
            // the controller plays the Hit animation itself (and skips it while the boss has poise)
            if (controller == null)
            {
                animator.ResetTrigger("Hit");

                animator.SetTrigger("Hit");
            }
        }
    }


    public void ShowHealthBar()
    {
        if (isDead)
            return;

        if (healthBar != null)
        {
            healthBar.ShowBar();
        }
    }

/// Revive for a new training episode. newMax <= 0 keeps the current max health.
    public void ResetHealth(int newMax)
    {
        if (newMax > 0)
            maxHealth = newMax;

        currentHealth = maxHealth;

        isDead = false;

        if (healthBar != null)
        {
            healthBar.SetMaxHealth(maxHealth);

            healthBar.SetHealth(currentHealth);
        }
    }

// Avoids Unity's 'Parameter does not exist' warning when the animator has no such trigger.
    private bool HasAnimatorParameter(string parameterName)
    {
        if (animator == null)
            return false;

        foreach (AnimatorControllerParameter parameter in animator.parameters)
        {
            if (parameter.name == parameterName)
                return true;
        }

        return false;
    }




    private void Die()
    {
        if (isDead)
            return;

        isDead = true;

        // Let go of the lock-on right away (the boss health bar keeps its own delay)
        LockOnTarget lockOnTarget = GetComponent<LockOnTarget>();

        if (lockOnTarget != null)
            lockOnTarget.OnTargetDied();

        currentHealth = 0;

        // (log removed: it slows training)

        if (healthBar != null)
        {
            healthBar.SetHealth(0);
        }

        if (animator != null)
        {
            if (HasAnimatorParameter("Death"))
            {
                animator.ResetTrigger("Death");

                animator.SetTrigger("Death");
            }
        }

        Collider col = GetComponent<Collider>();

        if (col != null)
        {
            col.enabled = false;
        }

        if (controller != null)
        {
            controller.Die();
        }

        if (healthBar != null)
        {
            healthBar.HideBarDelayed(5f);
        }

        if (destroyOnDeath)
            Destroy(gameObject, destroyAfter);

        // last on purpose: a listener may reset the boss right away
        if (Died != null)
            Died();
    }


    public int CurrentHealth
    {
        get { return currentHealth; }
    }

    public int MaxHealth
    {
        get { return maxHealth; }
    }

    public bool IsDead
    {
        get { return isDead; }
    }
}
