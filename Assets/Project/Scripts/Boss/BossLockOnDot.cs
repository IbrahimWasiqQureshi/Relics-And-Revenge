using UnityEngine;

// =====================================================================
// BossLockOnDot  =  the glowing lock-on dot on a boss (souls style)
//
// On a boss's LockOnTarget (isBoss = true). While you're locked onto
// this boss, a soft white dot with a warm glow sits on its chest
// (the target point). Normal enemies keep the outline.
// =====================================================================

[RequireComponent(typeof(LockOnTarget))]
public class BossLockOnDot : MonoBehaviour
{
    public float dotSize = 16f;       // core, at 1080p
    public float glowSize = 64f;      // soft halo
    public Color glowColor = new Color(1f, 0.55f, 0.45f, 0.55f);

    private LockOnTarget target;
    private LockOnManager manager;
    private static Texture2D tex;

    private void Awake()
    {
        target = GetComponent<LockOnTarget>();
    }

    private void OnGUI()
    {
        return;   // the lock-on dot is drawn by LockOnManager for every enemy now
#pragma warning disable 0162
        if (Event.current.type != EventType.Repaint) return;
        if (PauseMenu.IsPaused) return;
        if (manager == null) manager = FindFirstObjectByType<LockOnManager>();
        if (manager == null || !manager.IsLockedOn || manager.currentTarget != target || target.IsDead) return;

        Camera cam = manager.playerCamera != null ? manager.playerCamera : Camera.main;
        if (cam == null) return;
        Transform point = target.targetPoint != null ? target.targetPoint : transform;
        Vector3 sp = cam.WorldToScreenPoint(point.position);
        if (sp.z <= 0f) return;

        if (tex == null) tex = MakeDot();
        float s = Screen.height / 1080f;
        float pulse = 1f + 0.06f * Mathf.Sin(Time.unscaledTime * 4f);
        Vector2 c = new Vector2(sp.x, Screen.height - sp.y);

        float g = glowSize * s * pulse;
        GUI.color = glowColor;
        GUI.DrawTexture(new Rect(c.x - g * 0.5f, c.y - g * 0.5f, g, g), tex);

        float d = dotSize * s * pulse;
        GUI.color = new Color(1f, 0.97f, 0.95f, 1f);
        GUI.DrawTexture(new Rect(c.x - d * 0.5f, c.y - d * 0.5f, d, d), tex);
        GUI.color = Color.white;
#pragma warning restore 0162
    }

    // a round dot: solid centre, soft edge
    private static Texture2D MakeDot()
    {
        const int n = 64;
        Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, false);
        t.wrapMode = TextureWrapMode.Clamp;
        float r = n * 0.5f;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r)) / r;
                float a = Mathf.Clamp01(1f - d);
                a = Mathf.Pow(a, 1.6f) * 1.8f;
                t.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(a)));
            }
        t.Apply();
        return t;
    }
}
