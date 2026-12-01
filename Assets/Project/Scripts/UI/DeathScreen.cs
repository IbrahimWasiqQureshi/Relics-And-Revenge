using System;
using System.Collections;
using UnityEngine;

// =====================================================================
// DeathScreen  =  the "YOU DIED" screen
//
// Created automatically, nothing to place in a scene.
// PlayerHealth calls DeathScreen.Play(respawn) when the player dies:
//
//   1. short pause while the death animation plays
//   2. a dark band fades in across the middle, "YOU DIED" in deep red
//      slowly growing a little
//   3. the screen fades to black
//   4. respawn happens while it's black (callback)
//   5. the screen fades back in at the checkpoint
//
// Timings and texts can be changed on the "Death Screen" object while
// playing, or here in code.
// =====================================================================

public class DeathScreen : MonoBehaviour
{
    [Header("Text")]
    public string title = "YOU DIED";
    public float titleSize = 120f;          // at 1080p
    public Color titleColor = new Color(0.62f, 0.07f, 0.05f, 1f);

    [Header("Timing (seconds)")]
    public float delayBeforeShow = 1.2f;    // let the death animation start
    public float textFadeIn = 1.2f;
    public float textHold = 2.2f;
    public float fadeToBlack = 1.0f;
    public float blackHold = 0.6f;
    public float fadeFromBlack = 1.2f;

    private static DeathScreen instance;

    private float bandAlpha;
    private float textAlpha;
    private float textScale = 1f;
    private float blackAlpha;
    [System.NonSerialized] private GUIStyle style;

    public static bool IsShowing { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatic()
    {
        instance = null;
        IsShowing = false;
    }

    private static DeathScreen Instance
    {
        get
        {
            if (instance == null)
            {
                GameObject go = new GameObject("Death Screen");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<DeathScreen>();
            }
            return instance;
        }
    }

    /// Plays the death screen. onBlack runs while the screen is fully black (respawn there).
    public static void Play(Action onBlack)
    {
        DeathScreen s = Instance;
        s.StopAllCoroutines();
        s.StartCoroutine(s.Run(onBlack));
    }

    private IEnumerator Run(Action onBlack)
    {
        IsShowing = true;
        bandAlpha = textAlpha = blackAlpha = 0f;
        textScale = 1f;

        yield return new WaitForSecondsRealtime(delayBeforeShow);

        // "YOU DIED" fades in and keeps growing slowly until the screen is black
        float total = textFadeIn + textHold + fadeToBlack;
        float t = 0f;
        while (t < total)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / textFadeIn);
            k = k * k * (3f - 2f * k);
            bandAlpha = k;
            textAlpha = k;
            textScale = 1f + 0.08f * Mathf.Clamp01(t / total);

            float b = Mathf.Clamp01((t - textFadeIn - textHold) / fadeToBlack);
            blackAlpha = b;
            yield return null;
        }

        blackAlpha = 1f;
        bandAlpha = 0f;
        textAlpha = 0f;

        if (onBlack != null)
        {
            try { onBlack(); }
            catch (Exception e) { Debug.LogException(e); }
        }

        yield return new WaitForSecondsRealtime(blackHold);

        t = 0f;
        while (t < fadeFromBlack)
        {
            t += Time.unscaledDeltaTime;
            blackAlpha = 1f - Mathf.Clamp01(t / fadeFromBlack);
            yield return null;
        }

        blackAlpha = 0f;
        IsShowing = false;
    }

    private static Texture2D bandTex;

    // black, soft at the top and bottom edges (one smooth gradient, no stripes)
    private static Texture2D BandTexture()
    {
        if (bandTex != null) return bandTex;
        const int h = 128;
        bandTex = new Texture2D(1, h, TextureFormat.RGBA32, false);
        bandTex.wrapMode = TextureWrapMode.Clamp;
        bandTex.filterMode = FilterMode.Bilinear;
        for (int i = 0; i < h; i++)
        {
            float v = i / (h - 1f);
            float edge = Mathf.Min(v, 1f - v) / 0.3f;   // 0 at the edges, 1 in the middle
            edge = Mathf.Clamp01(edge);
            edge = edge * edge * (3f - 2f * edge);
            bandTex.SetPixel(0, i, new Color(0f, 0f, 0f, 0.78f * edge));
        }
        bandTex.Apply();
        return bandTex;
    }

    
private void OnGUI()
    {
        if (!IsShowing && blackAlpha <= 0f)
            return;

        GUI.depth = -1000; // on top of every other HUD drawn from code
        float s = Screen.height / 1080f;
        Texture2D white = Texture2D.whiteTexture;

        // dark band across the middle, soft at top and bottom
        if (bandAlpha > 0f)
        {
            float bandH = 300f * s;
            float y = Screen.height * 0.5f - bandH * 0.5f;
            GUI.color = new Color(1f, 1f, 1f, bandAlpha);
            GUI.DrawTexture(new Rect(0, y, Screen.width, bandH), BandTexture());
        }

        // YOU DIED
        if (textAlpha > 0f)
        {
            if (style == null)
            {
                style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter };
                Font f = GameUIStyle.Get().titleFont;
                if (f != null) style.font = f;
            }
            style.fontSize = Mathf.RoundToInt(titleSize * s * textScale);

            Rect r = new Rect(0, Screen.height * 0.5f - 120f * s, Screen.width, 240f * s);

            // soft dark glow behind the letters
            style.normal.textColor = new Color(0f, 0f, 0f, 0.55f * textAlpha);
            GUI.color = Color.white;
            float o = 3f * s;
            GUI.Label(new Rect(r.x + o, r.y + o, r.width, r.height), title, style);
            GUI.Label(new Rect(r.x - o, r.y + o, r.width, r.height), title, style);

            style.normal.textColor = new Color(titleColor.r, titleColor.g, titleColor.b, textAlpha);
            GUI.Label(r, title, style);
        }

        // fade to black
        if (blackAlpha > 0f)
        {
            GUI.color = new Color(0f, 0f, 0f, blackAlpha);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), white);
        }

        GUI.color = Color.white;
    }
}
