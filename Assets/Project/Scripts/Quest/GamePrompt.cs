using UnityEngine;

public class GamePrompt : MonoBehaviour
{
    private static GamePrompt instance;
    private string text;
    private int lastFrame = -10;
    private GUIStyle style;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Create()
    {
        if (instance != null) return;
        var go = new GameObject("GamePrompt");
        instance = go.AddComponent<GamePrompt>();
    }

    public static void Show(string message)
    {
        if (instance == null) Create();
        instance.text = message;
        instance.lastFrame = Time.frameCount;
    }

    private void OnGUI()
    {
        if (string.IsNullOrEmpty(text)) return;
        if (Time.frameCount - lastFrame > 1) return;
        if (PauseMenu.IsPaused) return;

        // game font + colours (GameUIStyle), keys shown as "[ E ]" like the HUD
        GameUIStyle ui = GameUIStyle.Get();
        float s = Screen.height / 1080f;

        if (style == null)
        {
            style = new GUIStyle(GUI.skin.label);
            style.alignment = TextAnchor.MiddleCenter;
            style.richText = true;
            style.wordWrap = false;
        }
        if (ui.bodyFont != null) style.font = ui.bodyFont;
        style.fontStyle = FontStyle.Normal;
        style.fontSize = Mathf.RoundToInt(32 * s);

        string shown = GameUIStyle.FormatPrompt(text);

        // controller: the prompt starts with a button icon -> draw it as a picture
        Sprite icon = null;
        System.Text.RegularExpressions.Match sm = System.Text.RegularExpressions.Regex.Match(shown, "<sprite name=\"(\\w+)\">");
        if (sm.Success)
        {
            icon = GameInput.IconSprite(sm.Groups[1].Value);
            shown = shown.Remove(sm.Index, sm.Length).TrimStart();
        }
        float iconSize = icon != null ? 42f * s : 0f;
        float iconGap = icon != null ? 12f * s : 0f;

        string plain = System.Text.RegularExpressions.Regex.Replace(shown, "<.*?>", "");
        float textW = style.CalcSize(new GUIContent(plain)).x;
        float w = textW + iconSize + iconGap + 120 * s;
        float h = 56 * s;
        // just below the subtitle line (AncientVoice / merchant), so they never overlap
        Rect r = new Rect((Screen.width - w) * 0.5f, Screen.height * 0.885f, w, h);

        // soft dark band that fades out at the ends, thin gold line under it
        int steps = 12;
        for (int i = 0; i < steps; i++)
        {
            float t = i / (float)(steps - 1);
            float a = Mathf.Sin(t * Mathf.PI);
            GUI.color = new Color(ui.panel.r, ui.panel.g, ui.panel.b, ui.panel.a * 0.85f * a);
            GUI.DrawTexture(new Rect(r.x + r.width * i / steps, r.y, r.width / steps + 1, r.height), Texture2D.whiteTexture);
            GUI.color = new Color(ui.accent.r, ui.accent.g, ui.accent.b, 0.55f * a);
            GUI.DrawTexture(new Rect(r.x + r.width * i / steps, r.yMax - 1.5f * s, r.width / steps + 1, 1.5f * s), Texture2D.whiteTexture);
        }

        GUI.color = Color.white;
        Rect tr = r;
        if (icon != null)
        {
            float x0 = r.x + (r.width - (iconSize + iconGap + textW)) * 0.5f;
            Rect ir = new Rect(x0, r.y + (r.height - iconSize) * 0.5f, iconSize, iconSize);
            Texture2D tex = icon.texture;
            Rect tc = icon.textureRect;
            GUI.DrawTextureWithTexCoords(ir, tex, new Rect(tc.x / tex.width, tc.y / tex.height, tc.width / tex.width, tc.height / tex.height));
            tr = new Rect(ir.xMax + iconGap, r.y, textW + 4f, r.height);
        }
        style.normal.textColor = new Color(0f, 0f, 0f, 0.6f);
        GUI.Label(new Rect(tr.x + 1.5f * s, tr.y + 1.5f * s, tr.width, tr.height), plain, style);
        style.normal.textColor = ui.text;
        GUI.Label(tr, shown, style);
    }
}
