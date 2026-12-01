using UnityEngine;

/// <summary>
/// Put this on any enemy. It builds a 0..1 "detection" meter:
///  - Player inside the warning range AND in the enemy's view cone with clear line of sight -> meter slowly rises (gray -> white).
///  - Player inside the enemy's real detection range -> alerted (red). This matches when your enemy AI starts chasing.
///  - Otherwise the meter slowly drains.
/// The on-screen arc is drawn by DetectionIndicatorUI (one in the scene).
/// </summary>
public class EnemyDetectionIndicator : MonoBehaviour
{
    [Header("Ranges")]
    [Tooltip("ON (recommended): Alert Range is always copied from the enemy AI's 'detectionRange', so the red arc appears exactly when the enemy starts chasing. Turn OFF to type your own value.")]
    [SerializeField] private bool matchEnemyAIRange = true;

    [Tooltip("Distance at which the enemy fully detects you. If 0, it is read automatically from the enemy AI's 'detectionRange' field.")]
    [SerializeField] private float alertRange = 0f;
    [Tooltip("Warning range = alert range x this value. Inside it the meter starts filling.")]
    [SerializeField] private float warningRangeMultiplier = 1.8f;

    [Header("Vision")]
    [SerializeField] private float viewAngle = 140f;
    [SerializeField] private float eyeHeight = 1.6f;
    [Tooltip("Layers that block the enemy's sight (walls, pillars). Leave as Default for most scenes.")]
    [SerializeField] private LayerMask sightBlockers = 1;

    [Header("Speeds")]
    [SerializeField] private float fillSpeed = 0.6f;   // per second when very close
    [SerializeField] private float drainSpeed = 0.35f; // per second
    [Tooltip("Fill speed when the enemy can't see you (facing away, walking back to his post, or behind a wall). 0 = sight only.")]
    [Range(0f, 1f)] [SerializeField] private float unseenFillMultiplier = 0.5f;


    [Header("Player")]
    [SerializeField] private string playerTag = "Player";

    public float Detection01 { get; private set; }
    public bool IsAlerted { get; private set; }
    public bool IsDeadOrDisabled { get; private set; }

    private Transform player;
    private float forcedAlertTimer;

    private void OnEnable()  { DetectionIndicatorUI.Register(this); }
    private void OnDisable() { DetectionIndicatorUI.Unregister(this); }

    private void Start()
    {
        ResolvePlayer();

        if (matchEnemyAIRange || alertRange <= 0f)
            alertRange = ReadFloatFromEnemyAI("detectionRange", alertRange > 0f ? alertRange : 10f);
    }

    /// <summary>Uses the same player the enemy AI targets; if none, the nearest active object tagged Player (works with Player and Player 2).</summary>
    private void ResolvePlayer()
    {
        var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
        foreach (MonoBehaviour m in GetComponents<MonoBehaviour>())
        {
            if (m == null || m == this) continue;
            var field = m.GetType().GetField("player", flags);
            if (field != null && field.FieldType == typeof(Transform))
            {
                var t = (Transform)field.GetValue(m);
                if (t != null && t.gameObject.activeInHierarchy) { player = t; return; }
            }
        }

        float best = float.MaxValue;
        player = null;
        foreach (GameObject p in GameObject.FindGameObjectsWithTag(playerTag))
        {
            float d = (p.transform.position - transform.position).sqrMagnitude;
            if (d < best) { best = d; player = p.transform; }
        }
    }

    /// <summary>Call this from other scripts (e.g. when the enemy gets hit or an NPC reports you) to force the red alert.</summary>
    public void ForceAlert(float seconds = 3f)
    {
        forcedAlertTimer = Mathf.Max(forcedAlertTimer, seconds);
    }

    private void Update()
    {
        if (player == null || !player.gameObject.activeInHierarchy) ResolvePlayer();
        IsDeadOrDisabled = IsEnemyDead();
        if (IsDeadOrDisabled || player == null)
        {
            Detection01 = 0f;
            IsAlerted = false;
            return;
        }

        Vector3 toPlayer = player.position - transform.position;
        toPlayer.y = 0f;
        float distance = toPlayer.magnitude;
        float warningRange = alertRange * warningRangeMultiplier;

        if (forcedAlertTimer > 0f) forcedAlertTimer -= Time.deltaTime;

        if (distance <= alertRange || forcedAlertTimer > 0f)
        {
            IsAlerted = true;
            Detection01 = 1f;
            return;
        }

        IsAlerted = false;

        if (distance <= warningRange)
        {
            // Seen = full speed. Not seen (back turned / returning to post / behind wall) = slower, like hearing footsteps.
            float sense = CanSeePlayer(toPlayer, distance) ? 1f : unseenFillMultiplier;
            if (sense > 0f)
            {
                // Closer = faster fill. Never reaches full red until the enemy really detects you.
                float closeness = 1f - Mathf.InverseLerp(alertRange, warningRange, distance);
                Detection01 = Mathf.Min(0.95f, Detection01 + fillSpeed * sense * (0.25f + closeness) * Time.deltaTime);
                return;
            }
        }

        Detection01 = Mathf.Max(0f, Detection01 - drainSpeed * Time.deltaTime);
    }

    private bool CanSeePlayer(Vector3 flatToPlayer, float distance)
    {
        if (distance > 0.01f && Vector3.Angle(transform.forward, flatToPlayer) > viewAngle * 0.5f)
            return false;

        Vector3 eye = transform.position + Vector3.up * eyeHeight;
        Vector3 target = player.position + Vector3.up * 1.2f;
        if (Physics.Linecast(eye, target, out RaycastHit hit, sightBlockers, QueryTriggerInteraction.Ignore))
        {
            // Hit something that is not the player or this enemy -> view blocked.
            if (!hit.transform.IsChildOf(player) && !hit.transform.IsChildOf(transform))
                return false;
        }
        return true;
    }

    // ---- Works with any enemy script without editing it ----
    private bool IsEnemyDead()
    {
        foreach (MonoBehaviour m in GetComponents<MonoBehaviour>())
        {
            if (m == null || m == this) continue;
            System.Type t = m.GetType();
            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;

            var prop = t.GetProperty("IsDead", flags);
            if (prop != null && prop.PropertyType == typeof(bool) && (bool)prop.GetValue(m)) return true;

            foreach (string name in new[] { "isDead", "dead", "IsDead" })
            {
                var field = t.GetField(name, flags);
                if (field != null && field.FieldType == typeof(bool) && (bool)field.GetValue(m)) return true;
            }
        }
        return false;
    }

    private float ReadFloatFromEnemyAI(string fieldName, float fallback)
    {
        var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
        foreach (MonoBehaviour m in GetComponents<MonoBehaviour>())
        {
            if (m == null || m == this) continue;
            var field = m.GetType().GetField(fieldName, flags);
            if (field != null && field.FieldType == typeof(float)) return (float)field.GetValue(m);
        }
        return fallback;
    }

#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        float r = alertRange > 0f ? alertRange : 10f;
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, r);
        Gizmos.color = Color.white;
        Gizmos.DrawWireSphere(transform.position, r * warningRangeMultiplier);
    }
#endif
}
