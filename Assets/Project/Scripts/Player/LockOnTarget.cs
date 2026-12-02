using UnityEngine;

public class LockOnTarget : MonoBehaviour
{
    public Transform targetPoint;

    [Tooltip("Bosses show a glowing lock-on dot instead of the outline.")]
    public bool isBoss;

    [Tooltip("0 = normal. Otherwise you can only lock onto this enemy when you are within this many metres (e.g. archers: only in close fighting).")]
    public float maxLockRange = 0f;

    // True once the enemy has died. Dead enemies can no longer be selected or locked onto.
    public bool IsDead { get; private set; }

    // A boss that resets (you died in its fight) can be targeted again.
    public void Revive()
    {
        IsDead = false;
    }

    
// Call this the moment the enemy dies: it releases the lock-on right away.
    public void OnTargetDied()
    {
        IsDead = true;

        LockOnManager manager = FindFirstObjectByType<LockOnManager>();

        if (manager != null)
            manager.ReleaseIfTarget(this);
    }
}