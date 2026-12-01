using UnityEngine;

// =====================================================================
// AncientVoice  =  the subtitle line the Ancient Voice speaks
//
//   AncientVoice.Say("Wisdom opens the path that strength never can.");
//
// Shows a gold, fading line near the bottom of the screen. Works in any scene, nothing to set up.
// (Later you can add a voice-over audio clip here.)
// =====================================================================

public class AncientVoice : MonoBehaviour
{
    private static AncientVoice instance;

    private string text;
    private float startTime;
    private float duration;
    private GUIStyle style;

    public static void Say(string line, float seconds = 5f)
    {
        if (instance == null)
        {
            GameObject go = new GameObject("AncientVoice");

            DontDestroyOnLoad(go);

            instance = go.AddComponent<AncientVoice>();
        }

        instance.text = line;
        instance.startTime = Time.unscaledTime;
        instance.duration = Mathf.Max(1f, seconds);
    }

    private void OnGUI()
    {
        if (string.IsNullOrEmpty(text))
            return;

        if (!GameSettings.Subtitles)   // Settings > Gameplay
            return;

        float t = Time.unscaledTime - startTime;

        if (t > duration)
        {
            text = null;

            return;
        }

        float alpha = Mathf.Clamp01(Mathf.Min(t / 0.8f, (duration - t) / 1.0f));

        if (style == null)
        {
            style = new GUIStyle(GUI.skin.label);
            style.alignment = TextAnchor.MiddleCenter;
            style.fontSize = 32;
        }

        // scale with the screen like the rest of the HUD (designed for 1080p)
        float s = Screen.height / 1080f;
        style.fontSize = Mathf.RoundToInt(32 * s);
        {
            style.fontStyle = FontStyle.Italic;
            style.wordWrap = true;
        }

        // sits just above the interaction prompt (GamePrompt at 88.5%)
        Rect rect = new Rect(Screen.width * 0.1f, Screen.height * 0.78f, Screen.width * 0.8f, 96f * s);

        GUI.color = new Color(0f, 0f, 0f, alpha);
        GUI.Label(new Rect(rect.x + 2f * s, rect.y + 2f * s, rect.width, rect.height), "\u201C" + text + "\u201D", style);

        GUI.color = new Color(1f, 0.85f, 0.5f, alpha);
        GUI.Label(rect, "\u201C" + text + "\u201D", style);

        GUI.color = Color.white;
    }
}
