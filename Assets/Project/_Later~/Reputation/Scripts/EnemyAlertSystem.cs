using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// =====================================================================
// EnemyAlertSystem  =  "a villager told the guards where you are"
//
//   EnemyAlertSystem.ReportPlayer(playerPosition, "Amira");
//
// Every enemy near the player starts hunting you for a while.
// Works with your existing enemy AIs without editing them: it temporarily
// raises their 'detectionRange' so they chase you, then puts it back.
// =====================================================================

public class EnemyAlertSystem : MonoBehaviour
{
    private static EnemyAlertSystem runner;

    // enemy script -> its original detection range
    private static readonly Dictionary<MonoBehaviour, float> boosted = new Dictionary<MonoBehaviour, float>();
    private static readonly Dictionary<MonoBehaviour, float> boostEnds = new Dictionary<MonoBehaviour, float>();

    private const System.Reflection.BindingFlags Flags =
        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatic()
    {
        runner = null;
        boosted.Clear();
        boostEnds.Clear();
    }

    /// Tell all enemies within the config's report radius where the player is.
    /// Returns how many enemies were alerted.
    public static int ReportPlayer(Vector3 playerPosition, string informantName)
    {
        ReputationConfig cfg = ReputationConfig.Get();
        int count = 0;

        foreach (MonoBehaviour m in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
        {
            if (m == null || m is LockOnManager) continue;
            var field = m.GetType().GetField("detectionRange", Flags);
            if (field == null || field.FieldType != typeof(float)) continue;
            if (IsDead(m)) continue;

            float distance = Vector3.Distance(m.transform.position, playerPosition);
            if (distance > cfg.reportRadius) continue;

            if (!boosted.ContainsKey(m))
                boosted[m] = (float)field.GetValue(m);

            // big enough that the enemy "knows" where you are and comes for you
            field.SetValue(m, Mathf.Max(boosted[m], distance + 15f));
            boostEnds[m] = Time.time + cfg.reportDuration;

            var indicator = m.GetComponent<EnemyDetectionIndicator>();
            if (indicator != null) indicator.ForceAlert(cfg.reportDuration);

            count++;
        }

        if (count > 0)
        {
            PickupNotice.Show(informantName + " gave away your location!");
            GetRunner();
        }
        return count;
    }

    private static bool IsDead(MonoBehaviour m)
    {
        var f = m.GetType().GetField("isDead", Flags);
        if (f != null && f.FieldType == typeof(bool)) return (bool)f.GetValue(m);
        var p = m.GetType().GetProperty("IsDead", Flags);
        if (p != null && p.PropertyType == typeof(bool)) return (bool)p.GetValue(m);
        return false;
    }

    private static void GetRunner()
    {
        if (runner != null) return;
        var go = new GameObject("Enemy Alert System");
        runner = go.AddComponent<EnemyAlertSystem>();
    }

    // restores detection ranges when the report wears off
    private void Update()
    {
        if (boostEnds.Count == 0) return;

        var finished = new List<MonoBehaviour>();
        foreach (var kv in boostEnds)
            if (kv.Key == null || Time.time >= kv.Value) finished.Add(kv.Key);

        foreach (var m in finished)
        {
            if (m != null)
            {
                var field = m.GetType().GetField("detectionRange", Flags);
                if (field != null) field.SetValue(m, boosted[m]);
            }
            boosted.Remove(m);
            boostEnds.Remove(m);
        }
    }

    private void OnDestroy()
    {
        // scene unloaded: put every range back
        foreach (var kv in boosted)
        {
            if (kv.Key == null) continue;
            var field = kv.Key.GetType().GetField("detectionRange", Flags);
            if (field != null) field.SetValue(kv.Key, kv.Value);
        }
        boosted.Clear();
        boostEnds.Clear();
        if (runner == this) runner = null;
    }
}
