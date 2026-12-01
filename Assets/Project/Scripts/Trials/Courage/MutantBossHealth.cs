using UnityEngine;

// =====================================================================
// MutantBossHealth  =  the Mutant's health, using the same boss health
// bar as Boss 1 (BossHealthBarUI). The player's sword calls TakeDamage.
// MutantBossAI is told about every hit so it can stagger, change phase
// or die.
// =====================================================================

[RequireComponent(typeof(MutantBossAI))]
public class MutantBossHealth : MonoBehaviour, IDamageable
{
    [Header("Health")]
    [SerializeField] private int maxHealth = 900;

    [Header("Boss health bar (same as Boss 1)")]
    [SerializeField] private BossHealthBarUI healthBar;

    private int currentHealth;
    private bool isDead;
    private MutantBossAI ai;

    public int CurrentHealth { get { return currentHealth; } }
    public int MaxHealth { get { return maxHealth; } }
    public bool IsDead { get { return isDead; } }

    /// 1 = full health, 0 = dead.
    public float Fraction { get { return maxHealth > 0 ? currentHealth / (float)maxHealth : 0f; } }

    private void Awake()
    {
        currentHealth = maxHealth;
        ai = GetComponent<MutantBossAI>();
    }

    private void Start()
    {
        if (healthBar != null)
        {
            healthBar.SetMaxHealth(maxHealth);
            healthBar.SetHealth(currentHealth);

            // hidden until the fight begins
            healthBar.HideBar();
        }
    }

    public void ShowHealthBar()
    {
        if (!isDead && healthBar != null)
            healthBar.ShowBar();
    }

    public void TakeDamage(int damage)
    {
        if (isDead || damage <= 0)
            return;

        // asleep in the prison, mid-dodge or roaring into a new phase
        if (ai != null && !ai.CanBeDamaged)
            return;

        currentHealth = Mathf.Max(0, currentHealth - damage);

        if (healthBar != null)
            healthBar.SetHealth(currentHealth);

        if (currentHealth <= 0)
        {
            Die();
            return;
        }

        if (ai != null)
            ai.OnDamaged(damage, Fraction);
    }

    /// Instantly kills the Mutant (used for testing).
    public void Kill()
    {
        if (isDead)
            return;

        currentHealth = 0;

        if (healthBar != null)
            healthBar.SetHealth(0);

        Die();
    }

    private void Die()
    {
        if (isDead)
            return;

        isDead = true;

        LockOnTarget lockOn = GetComponent<LockOnTarget>();

        if (lockOn != null)
            lockOn.OnTargetDied();

        if (healthBar != null)
            healthBar.HideBarDelayed(4f);

        if (ai != null)
            ai.OnKilled();
    }
}
