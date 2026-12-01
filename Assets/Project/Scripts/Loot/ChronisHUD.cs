using UnityEngine;

// =====================================================================
// ChronisHUD  =  the Chronis counter in the bottom-right corner,
// with a "+25" that pops up and counts in when you pick some up.
// Created automatically - nothing to put in a scene.
// =====================================================================

public class ChronisHUD : MonoBehaviour
{
    private static ChronisHUD instance;

    private int pending;          // gained recently, shown as "+N"
    private float pendingTime;
    private float shownAmount;    // counts up smoothly
    private GUIStyle numberStyle, gainStyle;
    private GUIStyle bannerStyle, bannerSubStyle;
    private string bannerTitle, bannerSub;
    private float bannerTime = -99f;

    /// Big centred banner, e.g. ChronisHUD.Flash("FLAWLESS", "+29 bonus Chronis").
    public static void Flash(string title, string subtitle)
    {
        Create();
        instance.bannerTitle = title;
        instance.bannerSub = subtitle;
        instance.bannerTime = Time.unscaledTime;
    }


    private static readonly Color Gold = new Color(0.95f, 0.78f, 0.35f);
    private static readonly Color Cream = new Color(0.92f, 0.84f, 0.66f);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatic() { instance = null; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Create()
    {
        if (instance != null) return;
        var go = new GameObject("Chronis HUD");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<ChronisHUD>();
    }

    private void OnEnable()
    {
        Chronis.Gained += OnGained;
        shownAmount = Chronis.Amount;
    }

    private void OnDisable()
    {
        Chronis.Gained -= OnGained;
    }

    private void OnGained(int amount)
    {
        // keep adding while the popup is still visible
        if (Time.unscaledTime - pendingTime > 2.5f) pending = 0;
        pending += amount;
        pendingTime = Time.unscaledTime;
    }

    private void Update()
    {
        int real = Chronis.Amount;
        // count up after the "+N" has been on screen briefly
        if (Time.unscaledTime - pendingTime > 0.6f || shownAmount > real)
            shownAmount = Mathf.MoveTowards(shownAmount, real, Mathf.Max(40f, Mathf.Abs(real - shownAmount) * 4f) * Time.unscaledDeltaTime);
    }

    private void OnGUI()
    {
        if (PauseMenu.IsPaused || MainMenu.IsOpen) return;

        float s = Screen.height / 1080f;
        if (numberStyle == null)
        {
            numberStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleRight, fontStyle = FontStyle.Bold };
            gainStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleRight, fontStyle = FontStyle.Bold };
        }
        numberStyle.fontSize = Mathf.RoundToInt(32 * s);
        Font gameFont = GameUIStyle.Get().bodyFont;
        if (gameFont != null) { numberStyle.font = gameFont; gainStyle.font = gameFont; }
        gainStyle.fontSize = Mathf.RoundToInt(28 * s);

        float w = 300 * s, h = 54 * s;
        Rect r = new Rect(Screen.width - w - 40 * s, Screen.height - h - 40 * s, w, h);

        // dark plate with gold edge
        GUI.color = new Color(0.07f, 0.06f, 0.05f, 0.78f);
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = new Color(0.76f, 0.60f, 0.34f);
        GUI.DrawTexture(new Rect(r.xMax - 3 * s, r.y, 3 * s, r.height), Texture2D.whiteTexture);

        // gold diamond (the coin icon)
        float d = 18 * s;
        Vector2 c = new Vector2(r.x + 30 * s, r.center.y);
        Matrix4x4 m = GUI.matrix;
        GUIUtility.RotateAroundPivot(45f, c);
        GUI.color = Gold;
        GUI.DrawTexture(new Rect(c.x - d / 2f, c.y - d / 2f, d, d), Texture2D.whiteTexture);
        GUI.color = new Color(0.45f, 0.30f, 0.10f);
        GUI.DrawTexture(new Rect(c.x - d / 5f, c.y - d / 5f, d / 2.5f, d / 2.5f), Texture2D.whiteTexture);
        GUI.matrix = m;

        // amount
        numberStyle.normal.textColor = Cream;
        GUI.color = Color.white;
        GUI.Label(new Rect(r.x, r.y, r.width - 20 * s, r.height), Mathf.RoundToInt(shownAmount).ToString("N0"), numberStyle);

        // "+N" above, fading out
        float age = Time.unscaledTime - pendingTime;
        if (pending > 0 && age < 2.5f)
        {
            float a = Mathf.Clamp01(age * 6f) * Mathf.Clamp01((2.5f - age) * 2f);
            float rise = Mathf.Clamp01(age * 4f) * 10f * s;
            gainStyle.normal.textColor = new Color(Gold.r, Gold.g, Gold.b, a);
            GUI.Label(new Rect(r.x, r.y - 44 * s - rise, r.width - 20 * s, 40 * s), "+" + pending.ToString("N0"), gainStyle);
        }
        DrawBanner(s);
        
GUI.color = Color.white;
    }


    private void DrawBanner(float s)
    {
        float age = Time.unscaledTime - bannerTime;
        const float duration = 2.2f;
        if (string.IsNullOrEmpty(bannerTitle) || age > duration) return;

        if (bannerStyle == null)
        {
            bannerStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            bannerSubStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter };
        }
        float pop = 1f + Mathf.Clamp01(1f - age * 5f) * 0.4f;            // starts big, settles
        bannerStyle.fontSize = Mathf.RoundToInt(64 * s * pop);
        bannerSubStyle.fontSize = Mathf.RoundToInt(28 * s);
        float a = Mathf.Clamp01(age * 8f) * Mathf.Clamp01((duration - age) * 2.5f);

        float y = Screen.height * 0.22f;
        // thin gold lines either side
        GUI.color = new Color(0.76f, 0.60f, 0.34f, a * 0.8f);
        GUI.DrawTexture(new Rect(Screen.width * 0.5f - 300 * s, y + 46 * s, 600 * s, 2 * s), Texture2D.whiteTexture);

        GUI.color = Color.white;
        bannerStyle.normal.textColor = new Color(0f, 0f, 0f, a * 0.7f);
        GUI.Label(new Rect(3 * s, y - 40 * s + 3 * s, Screen.width, 90 * s), bannerTitle, bannerStyle);
        bannerStyle.normal.textColor = new Color(Gold.r, Gold.g, Gold.b, a);
        GUI.Label(new Rect(0, y - 40 * s, Screen.width, 90 * s), bannerTitle, bannerStyle);
        bannerSubStyle.normal.textColor = new Color(Cream.r, Cream.g, Cream.b, a);
        GUI.Label(new Rect(0, y + 52 * s, Screen.width, 40 * s), bannerSub, bannerSubStyle);
        GUI.color = Color.white;
    }
}
