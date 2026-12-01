using UnityEngine;

// =====================================================================
// PlayerDamageWatcher  =  remembers WHEN the player last took damage.
// Used for "flawless kills" (enemy killed without it hurting you).
// Created automatically, works with Player and Player 2.
// =====================================================================

public class PlayerDamageWatcher : MonoBehaviour
{
    private static PlayerDamageWatcher instance;

    /// Time.time of the last hit the player took (-infinity if never).
    public static float LastDamageTime { get; private set; }

    private PlayerHealth health;
    private int lastHealth;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatic()
    {
        instance = null;
        LastDamageTime = float.NegativeInfinity;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Create()
    {
        if (instance != null) return;
        var go = new GameObject("Player Damage Watcher");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<PlayerDamageWatcher>();
    }

    private void Update()
    {
        if (health == null || !health.isActiveAndEnabled)
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            health = p != null ? p.GetComponent<PlayerHealth>() : null;
            if (health != null) lastHealth = health.CurrentHealth;
            return;
        }

        int now = health.CurrentHealth;
        if (now < lastHealth) LastDamageTime = Time.time;
        lastHealth = now;
    }
}
