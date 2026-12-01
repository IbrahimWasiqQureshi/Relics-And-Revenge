using UnityEngine;

// =====================================================================
// ReputationConfig  =  all the numbers of the reputation system in ONE asset.
//
// The asset lives at  Assets/Project/Resources/ReputationConfig.asset
// Change values there (no code changes needed). If the asset is missing,
// the defaults below are used.
// =====================================================================

[CreateAssetMenu(menuName = "Relics/Reputation/Reputation Config", fileName = "ReputationConfig")]
public class ReputationConfig : ScriptableObject
{
    [Header("Range")]
    public int minReputation = -100;
    public int maxReputation = 100;
    public int startingReputation = 0;

    [Header("Tier thresholds (reputation needed)")]
    [Tooltip("At or above this = Hero")] public int heroAt = 60;
    [Tooltip("At or above this = Respected")] public int respectedAt = 20;
    [Tooltip("At or below this = Distrusted")] public int distrustedAt = -20;
    [Tooltip("At or below this = Hated")] public int hatedAt = -60;

    [Header("Penalties")]
    [Tooltip("Hitting a villager")] public int hitNPC = -20;
    [Tooltip("Killing a villager")] public int killNPC = -50;

    [Header("Shop price multipliers per tier")]
    public float heroPrice = 0.8f;
    public float respectedPrice = 0.9f;
    public float neutralPrice = 1f;
    public float distrustedPrice = 1.25f;
    [Tooltip("Hated players are refused by shopkeepers.")]
    public bool shopsRefuseHated = true;

    [Header("Informants")]
    [Tooltip("How far a witness can see a crime.")] public float witnessRange = 25f;
    [Tooltip("Enemies within this distance of the player are told where you are.")] public float reportRadius = 45f;
    [Tooltip("How long enemies keep hunting you after a report (seconds).")] public float reportDuration = 15f;
    [Tooltip("When Hated, villagers who see you report you every this many seconds.")] public float hatedReportCooldown = 25f;

    [Header("Weapon upgrades")]
    public int maxWeaponLevel = 5;
    [Tooltip("Extra damage per upgrade level (0.15 = +15%).")] public float damagePerLevel = 0.15f;

    private static ReputationConfig cached;

    public static ReputationConfig Get()
    {
        if (cached == null)
        {
            cached = Resources.Load<ReputationConfig>("ReputationConfig");
            if (cached == null)
                cached = CreateInstance<ReputationConfig>(); // defaults
        }
        return cached;
    }
}
