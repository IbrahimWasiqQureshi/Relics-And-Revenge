using UnityEngine;
using System.Collections;

public class PlayerHealth : MonoBehaviour, IDamageable
{
    [SerializeField] private HealthBarUI healthBar;

    [Header("Health")]
    [SerializeField] private int maxHealth = 100;

    private int currentHealth;

    public int CurrentHealth { get { return currentHealth; } }
    public int MaxHealth { get { return maxHealth; } }
    private bool isDead = false;

    [Header("Invincibility")]
    [SerializeField] private float invincibleTime = 0.5f;

    private bool isInvincible = false;

    [Header("Block")]
    [Tooltip("Invincible time after a blocked hit, so one swing is only blocked once.")]
    [SerializeField] private float blockInvincibleTime = 0.5f;
    [Tooltip("How long the block recoil animation is allowed to play before blocking resumes.")]
    [SerializeField] private float blockRecoilTime = 0.7f;

    private Animator animator;

    [SerializeField] private SkinnedMeshRenderer playerRenderer;

    private PlayerController playerController;
    private StarterAssets.ThirdPersonController thirdPersonController;
    private CharacterController characterController;

    // Healing system
    private HealingFlaskSystem healingFlaskSystem;

    private PlayerStamina stamina;

    private void Awake()
    {
        currentHealth = maxHealth;

        animator = GetComponent<Animator>();
        playerController = GetComponent<PlayerController>();
        thirdPersonController = GetComponent<StarterAssets.ThirdPersonController>();
        characterController = GetComponent<CharacterController>();

        healingFlaskSystem = GetComponent<HealingFlaskSystem>();

        stamina = GetComponent<PlayerStamina>();
    }

    private void Start()
    {
        if (healthBar != null)
        {
            healthBar.SetMaxHealth(maxHealth);
            healthBar.SetHealth(currentHealth);
        }
    }

    // =========================================================
    // DAMAGE
    // =========================================================

    public void TakeDamage(int damage)
    {
        if (isDead || isInvincible)
            return;

        // Dodge i-frames: the hit passes straight through.
        if (playerController != null && playerController.IsDodgeInvulnerable)
            return;

        // =====================================================
        // BLOCKING
        // =====================================================

        if (playerController != null &&
            playerController.isBlocking &&
            ShieldBlock.IsBlocking)
        {
            // STAMINA: with an empty bar the guard breaks and the hit goes through
            bool guardBroken = stamina != null && stamina.GuardBreakWhenEmpty && stamina.IsEmpty;

            if (!guardBroken)
            {
                OnBlockedHit();
                return;
            }

            Debug.Log("Guard broken: no stamina left");
        }

        // =====================================================
        // INTERRUPT HEALING
        // =====================================================

        // If the player is drinking, getting hit cancels it.
        if (healingFlaskSystem != null)
        {
            healingFlaskSystem.InterruptHealing();
        }

        // =====================================================
        // APPLY DAMAGE
        // =====================================================

        currentHealth -= damage;
        currentHealth = Mathf.Max(currentHealth, 0);

        if (healthBar != null)
            healthBar.SetHealth(currentHealth);

        Debug.Log("Player HP: " + currentHealth);

        if (CameraShake.Instance != null)
            CameraShake.Instance.ShakeOnDamage();

        // =====================================================
        // DEATH
        // =====================================================

        if (currentHealth <= 0)
        {
            Die();
            return;
        }

        // =====================================================
        // HIT ANIMATION
        // =====================================================

        if (playerController != null)
            playerController.CancelActionStates();

        if (animator != null)
        {
            // Make sure healing animation trigger is not waiting
            animator.ResetTrigger("DrinkPotion");

            // Play hit animation
            animator.ResetTrigger("Hit");
            animator.SetTrigger("Hit");
        }

        // =====================================================
        // TEMPORARY INVINCIBILITY
        // =====================================================

        StartCoroutine(InvincibilityFrames());
    }

    // =========================================================
    // BLOCKED HIT
    // =========================================================

    /// Heavy hits (boss slams, roars): pushes the player back over 'time' seconds.
    public void Knockback(Vector3 direction, float distance, float time)
    {
        if (isDead || characterController == null) return;
        StartCoroutine(KnockbackRoutine(direction, distance, Mathf.Max(0.05f, time)));
    }

    private IEnumerator KnockbackRoutine(Vector3 direction, float distance, float time)
    {
        direction.y = 0f;
        direction.Normalize();
        float t = 0f;
        while (t < time)
        {
            float dt = Time.deltaTime;
            t += dt;
            // fast at first, then slowing down
            float k = 2f * (1f - t / time) / time;
            if (characterController != null && characterController.enabled && !isDead)
                characterController.Move(direction * distance * k * dt + Vector3.down * 2f * dt);
            yield return null;
        }
    }

    
// ---- projectiles (arrows) ----
    /// True while dodge i-frames are on: projectiles fly straight through.
    public bool IsDodgingNow { get { return playerController != null && playerController.IsDodgeInvulnerable; } }

    /// Can the guard stop something flying in this direction? (holding block, facing it, stamina left)
    public bool CanBlockProjectile(Vector3 travelDir)
    {
        if (isDead || playerController == null || !playerController.isBlocking) return false;
        if (stamina != null && stamina.GuardBreakWhenEmpty && stamina.IsEmpty) return false;
        Vector3 from = -travelDir; from.y = 0f;
        if (from.sqrMagnitude < 0.0001f) return true;
        return Vector3.Angle(transform.forward, from) < 80f;   // only what comes from the front
    }

    /// A projectile hit the guard at 'point': same as a sword hitting the shield.
    public void BlockProjectile(Vector3 point) { BlockProjectile(point, Vector3.zero); }

    public void BlockProjectile(Vector3 point, Vector3 dir)
    {
        if (ShieldBlock.Instance != null) ShieldBlock.Instance.SetContactPoint(point, dir);
        if (isDead) return;
        if (isInvincible)
        {
            // still inside the last block's recovery: just the sparks
            if (ShieldBlock.Instance != null) ShieldBlock.Instance.PlayBlockSparks();
            return;
        }
        OnBlockedHit();
    }

    public void OnBlockedHit()
    {
        if (isDead || isInvincible)
            return;

        Debug.Log("Attack Blocked");

        // STAMINA: holding the shield against a hit costs stamina
        if (stamina != null)
            stamina.Spend(stamina.blockHitCost);

        if (animator != null)
        {
            animator.SetBool("BlockRecoil", true);
            animator.ResetTrigger("BlockHit");
            animator.SetTrigger("BlockHit");
        }

        if (ShieldBlock.Instance != null)
            ShieldBlock.Instance.PlayBlockSparks();

        if (CameraShake.Instance != null)
            CameraShake.Instance.ShakeOnBlock();

        StartCoroutine(BlockInvincibility());
    }

    private IEnumerator BlockInvincibility()
    {
        isInvincible = true;

        yield return new WaitForSeconds(blockInvincibleTime);

        isInvincible = false;

        float rest = blockRecoilTime - blockInvincibleTime;
        if (rest > 0f)
            yield return new WaitForSeconds(rest);

        if (animator != null)
        {
            animator.SetBool("BlockRecoil", false);
            animator.ResetTrigger("BlockHit");
        }
    }

    // =========================================================
    // HEALING
    // =========================================================

    public void Heal(int amount)
    {
        if (isDead)
            return;

        currentHealth += amount;
        currentHealth = Mathf.Min(currentHealth, maxHealth);

        if (healthBar != null)
            healthBar.SetHealth(currentHealth);

        Debug.Log("Player healed. HP: " + currentHealth);
    }

    public bool IsFullHealth()
    {
        return currentHealth >= maxHealth;
    }

    public bool IsDead()
    {
        return isDead;
    }

    // =========================================================
    // DEATH
    // =========================================================

    private void Die()
    {
        if (isDead)
            return;

        // Make absolutely sure healing is cancelled on death
        if (healingFlaskSystem != null)
        {
            healingFlaskSystem.InterruptHealing();
        }

        isDead = true;
        isInvincible = true;

        animator.applyRootMotion = true;
        animator.SetTrigger("Death");

        // Disable player movement
        if (playerController != null)
            playerController.enabled = false;

        if (thirdPersonController != null)
            thirdPersonController.enabled = false;

        // Disable CharacterController after death animation starts
        StartCoroutine(DisableCharacterControllerAfterAnimation());

        // Wait for death animation, then respawn
        StartCoroutine(RespawnAfterDeath());
    }

    private IEnumerator RespawnAfterDeath()
    {
        // "YOU DIED" -> fade to black -> respawn while black -> fade back in
        DeathScreen.Play(RespawnNow);
        yield break;
    }

    private void RespawnNow()
    {
        if (CheckpointManager.Instance != null)
        {
            CheckpointManager.Instance.RespawnPlayer(gameObject);

            ResetPlayerAfterRespawn();
        }
        else
        {
            Debug.LogWarning("CheckpointManager not found. Player cannot respawn.");
        }
    }

    private void ResetPlayerAfterRespawn()
    {
        currentHealth = maxHealth;
        if (healthBar != null)
            healthBar.SetHealth(currentHealth);

        isDead = false;
        isInvincible = false;

        // Reset animation system
        animator.ResetTrigger("Death");
        animator.ResetTrigger("Hit");
        animator.ResetTrigger("DrinkPotion");

        animator.applyRootMotion = false;
        animator.Rebind();
        animator.Update(0f);

        // Re-enable CharacterController
        if (characterController != null)
            characterController.enabled = true;

        // Re-enable player movement
        if (playerController != null)
            playerController.enabled = true;

        if (thirdPersonController != null)
            thirdPersonController.enabled = true;

        // Refill healing flask (not when dying in a boss fight: you keep what you had)
        if (healingFlaskSystem != null && !CheckpointManager.KeepFlasksOnRespawn)
            healingFlaskSystem.RefillFlask();
        CheckpointManager.KeepFlasksOnRespawn = false;

        if (stamina != null)
            stamina.Refill();

        Debug.Log("Player respawned at checkpoint.");
    }

    // =========================================================
    // INVINCIBILITY
    // =========================================================

    private IEnumerator InvincibilityFrames()
    {
        isInvincible = true;

        float elapsed = 0f;

        while (elapsed < invincibleTime)
        {
            if (playerRenderer != null)
                playerRenderer.enabled = false;

            yield return new WaitForSeconds(0.08f);

            if (playerRenderer != null)
                playerRenderer.enabled = true;

            yield return new WaitForSeconds(0.08f);

            elapsed += 0.16f;
        }

        if (playerRenderer != null)
            playerRenderer.enabled = true;

        isInvincible = false;
    }

    private IEnumerator DisableCharacterControllerAfterAnimation()
    {
        yield return new WaitForSeconds(0.2f);

        if (characterController != null)
            characterController.enabled = false;
    }
}