using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

// =====================================================================
// ReputationManager  =  the player's reputation + world memory
//
// Created automatically (you never put it in a scene) and kept between
// scenes. It remembers:
//   - reputation points and tier (Hated ... Hero)
//   - every quest's state, which villagers you helped, which are dead
//   - your weapon upgrade level
// and saves all of it to a file (plus your coins).
//
// From any script:
//   ReputationManager.Instance.Add(+15, "Helped Amira");
//   ReputationManager.Instance.CurrentTier
//   ReputationManager.Instance.Changed += (delta, reason) => { ... };
// =====================================================================

public enum ReputationTier { Hated, Distrusted, Neutral, Respected, Hero }
public enum QuestState { NotStarted, Active, Completed, Failed, Declined }

public class ReputationManager : MonoBehaviour
{
    [Serializable]
    private class QuestEntry { public string id; public QuestState state; }

    [Serializable]
    private class SaveData
    {
        public int reputation;
        public int coins;
        public int weaponLevel;
        public List<QuestEntry> quests = new List<QuestEntry>();
        public List<string> deadNPCs = new List<string>();
        public List<string> helpedNPCs = new List<string>();
    }

    private static ReputationManager instance;

    public static ReputationManager Instance
    {
        get
        {
            if (instance == null) Create();
            return instance;
        }
    }

    [Header("Saving")]
    [Tooltip("Load the save file when the game starts. Turn off while testing to always start fresh.")]
    public bool loadSaveOnStart = true;

    [Header("Live values (read-only while playing)")]
    [SerializeField] private int reputation;
    [SerializeField] private int weaponLevel;
    [SerializeField] private List<QuestEntry> quests = new List<QuestEntry>();
    [SerializeField] private List<string> deadNPCs = new List<string>();
    [SerializeField] private List<string> helpedNPCs = new List<string>();

    /// (change, reason). Fired whenever reputation changes.
    public event Action<int, string> Changed;
    /// Quest id + new state.
    public event Action<string, QuestState> QuestChanged;

    public int Reputation { get { return reputation; } }
    public int WeaponLevel { get { return weaponLevel; } }
    public ReputationConfig Config { get { return ReputationConfig.Get(); } }
    public ReputationTier CurrentTier { get { return TierFor(reputation); } }

    private bool dirty;
    private float saveTimer;

    private static string SavePath { get { return Path.Combine(Application.persistentDataPath, "reputation_save.json"); } }

    // =================================================================

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatic() { instance = null; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Create()
    {
        if (instance != null) return;
        var go = new GameObject("Reputation Manager");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<ReputationManager>();
        instance.Setup();
    }

    private void Setup()
    {
        reputation = Config.startingReputation;
        if (loadSaveOnStart) Load();
        SceneManager.sceneLoaded += OnSceneLoaded;
        ApplyWeaponLevel();
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSceneLoaded(Scene s, LoadSceneMode m)
    {
        ApplyWeaponLevel();
    }

    private void Update()
    {
        if (!dirty) return;
        saveTimer -= Time.unscaledDeltaTime;
        if (saveTimer <= 0f) Save();
    }

    private void OnApplicationQuit()
    {
        Save();
    }

    private void MarkDirty()
    {
        dirty = true;
        saveTimer = 1f; // save one second after the last change
    }

    // =================================================================
    // REPUTATION
    // =================================================================

    public void Add(int amount, string reason)
    {
        if (amount == 0) return;

        ReputationTier before = CurrentTier;
        reputation = Mathf.Clamp(reputation + amount, Config.minReputation, Config.maxReputation);
        MarkDirty();

        string sign = amount > 0 ? "+" : "";
        PickupNotice.Show("Reputation " + sign + amount + (string.IsNullOrEmpty(reason) ? "" : "  -  " + reason));

        if (CurrentTier != before)
            PickupNotice.Show("You are now " + TierName(CurrentTier).ToUpper());

        if (Changed != null) Changed(amount, reason);
    }

    public ReputationTier TierFor(int value)
    {
        ReputationConfig c = Config;
        if (value >= c.heroAt) return ReputationTier.Hero;
        if (value >= c.respectedAt) return ReputationTier.Respected;
        if (value <= c.hatedAt) return ReputationTier.Hated;
        if (value <= c.distrustedAt) return ReputationTier.Distrusted;
        return ReputationTier.Neutral;
    }

    public static string TierName(ReputationTier t)
    {
        return t.ToString();
    }

    public static Color TierColor(ReputationTier t)
    {
        switch (t)
        {
            case ReputationTier.Hero: return new Color(0.95f, 0.80f, 0.35f);
            case ReputationTier.Respected: return new Color(0.55f, 0.85f, 0.50f);
            case ReputationTier.Distrusted: return new Color(0.90f, 0.55f, 0.30f);
            case ReputationTier.Hated: return new Color(0.90f, 0.20f, 0.20f);
            default: return new Color(0.85f, 0.85f, 0.85f);
        }
    }

    /// Price multiplier for shops (0.8 = 20% discount). Returns -1 if the shop refuses you.
    public float PriceMultiplier()
    {
        ReputationConfig c = Config;
        switch (CurrentTier)
        {
            case ReputationTier.Hero: return c.heroPrice;
            case ReputationTier.Respected: return c.respectedPrice;
            case ReputationTier.Distrusted: return c.distrustedPrice;
            case ReputationTier.Hated: return c.shopsRefuseHated ? -1f : c.distrustedPrice;
            default: return c.neutralPrice;
        }
    }

    // =================================================================
    // QUESTS / NPC MEMORY
    // =================================================================

    public QuestState GetQuestState(string questId)
    {
        foreach (var q in quests) if (q.id == questId) return q.state;
        return QuestState.NotStarted;
    }

    public void SetQuestState(string questId, QuestState state)
    {
        QuestEntry entry = null;
        foreach (var q in quests) if (q.id == questId) entry = q;
        if (entry == null) { entry = new QuestEntry { id = questId }; quests.Add(entry); }
        entry.state = state;
        MarkDirty();
        if (QuestChanged != null) QuestChanged(questId, state);
    }

    public bool IsNPCDead(string npcId) { return !string.IsNullOrEmpty(npcId) && deadNPCs.Contains(npcId); }
    public bool IsNPCHelped(string npcId) { return !string.IsNullOrEmpty(npcId) && helpedNPCs.Contains(npcId); }

    public void MarkNPCDead(string npcId)
    {
        if (string.IsNullOrEmpty(npcId) || deadNPCs.Contains(npcId)) return;
        deadNPCs.Add(npcId);
        MarkDirty();
    }

    public void MarkNPCHelped(string npcId)
    {
        if (string.IsNullOrEmpty(npcId) || helpedNPCs.Contains(npcId)) return;
        helpedNPCs.Add(npcId);
        MarkDirty();
    }

    // =================================================================
    // WEAPON UPGRADES
    // =================================================================

    public bool CanUpgradeWeapon { get { return weaponLevel < Config.maxWeaponLevel; } }

    public void UpgradeWeapon()
    {
        if (!CanUpgradeWeapon) return;
        weaponLevel++;
        MarkDirty();
        ApplyWeaponLevel();
    }

    /// Sets the damage multiplier on every PLAYER weapon (weapons that hit tag "Enemy"), active or not.
    public void ApplyWeaponLevel()
    {
        float multiplier = 1f + weaponLevel * Config.damagePerLevel;
        var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        var tagField = typeof(WeaponDamage).GetField("targetTag", flags);

        foreach (WeaponDamage w in FindObjectsByType<WeaponDamage>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            string target = tagField != null ? (string)tagField.GetValue(w) : "Enemy";
            if (target == "Enemy") w.DamageMultiplier = multiplier;
        }
    }

    // =================================================================
    // SAVE / LOAD
    // =================================================================

    public void Save()
    {
        dirty = false;
        try
        {
            var data = new SaveData
            {
                reputation = reputation,
                coins = Wallet.Coins,
                weaponLevel = weaponLevel,
                quests = quests,
                deadNPCs = deadNPCs,
                helpedNPCs = helpedNPCs
            };
            File.WriteAllText(SavePath, JsonUtility.ToJson(data, true));
        }
        catch (Exception e)
        {
            Debug.LogWarning("Reputation save failed: " + e.Message);
        }
    }

    private void Load()
    {
        if (!File.Exists(SavePath)) return;
        try
        {
            var data = JsonUtility.FromJson<SaveData>(File.ReadAllText(SavePath));
            if (data == null) return;
            reputation = data.reputation;
            weaponLevel = data.weaponLevel;
            quests = data.quests ?? new List<QuestEntry>();
            deadNPCs = data.deadNPCs ?? new List<string>();
            helpedNPCs = data.helpedNPCs ?? new List<string>();
            Wallet.SetCoins(data.coins);
        }
        catch (Exception e)
        {
            Debug.LogWarning("Reputation save could not be read: " + e.Message);
        }
    }

    /// Deletes the save file and resets everything (used by Tools > Relics > Reset Reputation Save).
    public static void DeleteSave()
    {
        if (File.Exists(SavePath)) File.Delete(SavePath);
        if (instance != null)
        {
            instance.reputation = instance.Config.startingReputation;
            instance.weaponLevel = 0;
            instance.quests.Clear();
            instance.deadNPCs.Clear();
            instance.helpedNPCs.Clear();
            instance.ApplyWeaponLevel();
        }
        Debug.Log("Reputation save deleted.");
    }
}
