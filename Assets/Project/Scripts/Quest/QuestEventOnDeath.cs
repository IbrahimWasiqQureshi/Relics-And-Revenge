using UnityEngine;

// =====================================================================
// QuestEventOnDeath  =  when this enemy / boss dies -> Chapters.Notify(eventId)
// (e.g. "kill_commander"). Works with any health script that has a
// CurrentHealth / currentHealth value or an isDead flag.
// =====================================================================

public class QuestEventOnDeath : MonoBehaviour
{
    public string eventId = "kill_commander";

    private Component health;
    private System.Reflection.PropertyInfo healthProp;
    private System.Reflection.FieldInfo healthField;
    private System.Reflection.FieldInfo deadField;
    private bool sent;

    private void Start()
    {
        const System.Reflection.BindingFlags flags =
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;

        foreach (MonoBehaviour mb in GetComponents<MonoBehaviour>())
        {
            if (mb == null || mb == this) continue;
            System.Type t = mb.GetType();
            if (!t.Name.Contains("Health")) continue;

            var dead = t.GetField("isDead", flags);
            var prop = t.GetProperty("CurrentHealth", flags);
            var field = prop == null ? t.GetField("currentHealth", flags) : null;
            if (dead == null && prop == null && field == null) continue; // e.g. a health BAR script

            health = mb;
            deadField = dead;
            healthProp = prop;
            healthField = field;
            break;
        }

        if (health == null)
            Debug.LogWarning("QuestEventOnDeath: no health script found on " + name);
    }

    private void Update()
    {
        if (sent || health == null) return;
        if (IsDead()) Send();
    }

    private void OnDestroy()
    {
        // destroyed before the check ran (e.g. removed right after dying)
        if (!sent && health != null && Application.isPlaying && gameObject.scene.isLoaded && IsDead()) Send();
    }

    private bool IsDead()
    {
        if (deadField != null && deadField.FieldType == typeof(bool) && (bool)deadField.GetValue(health)) return true;
        if (healthProp != null) return System.Convert.ToSingle(healthProp.GetValue(health, null)) <= 0f;
        if (healthField != null) return System.Convert.ToSingle(healthField.GetValue(health)) <= 0f;
        return false;
    }

    private void Send()
    {
        sent = true;
        Chapters.Notify(eventId);
    }
}
