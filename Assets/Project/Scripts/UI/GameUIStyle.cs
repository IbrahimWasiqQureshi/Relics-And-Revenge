using UnityEngine;

// =====================================================================
// GameUIStyle  =  the game's fonts and colours in one place, for UI that
// is drawn from code (prompts, pickup notices, the Chronis counter).
//
// Asset: Assets/Project/Resources/GameUIStyle.asset
// Matches the HUD / pause menu:  Cormorant Garamond for text,
// Cinzel for titles, parchment colours, keys written as "[ E ]".
// =====================================================================

[CreateAssetMenu(menuName = "Relics/UI/Game UI Style", fileName = "GameUIStyle")]
public class GameUIStyle : ScriptableObject
{
    [Header("Fonts")]
    public Font bodyFont;    // Cormorant Garamond
    public Font titleFont;   // Cinzel
    public TMPro.TMP_FontAsset titleTMP;   // Cinzel SDF (screens built from code)
    public TMPro.TMP_FontAsset bodyTMP;    // CormorantGaramond SDF

    [Header("Colours")]
    public Color text = new Color32(0xD1, 0xC7, 0xB5, 0xFF);      // main text
    public Color textDim = new Color32(0xA8, 0x9E, 0x8F, 0xFF);   // secondary text
    public Color key = new Color32(0x8A, 0x81, 0x74, 0xFF);       // "[ E ]"
    public Color gold = new Color32(0xDB, 0xBD, 0x85, 0xFF);      // titles / highlights
    public Color panel = new Color(0.07f, 0.06f, 0.05f, 0.82f);    // dark plates
    public Color accent = new Color(0.76f, 0.60f, 0.34f, 1f);      // thin gold edges

    private static GameUIStyle cached;

    public static GameUIStyle Get()
    {
        if (cached == null)
        {
            cached = Resources.Load<GameUIStyle>("GameUIStyle");
            if (cached == null) cached = CreateInstance<GameUIStyle>();
        }
        return cached;
    }

    /// "#8A8174" style hex for rich text.
    public static string Hex(Color c) { return "#" + ColorUtility.ToHtmlStringRGB(c); }

    /// Turns "Press E to pick up 10 Chronis" into "[ E ]  Pick up 10 Chronis" (key in the key colour),
    /// the same way the HUD writes "[ Q ]  Use selected consumable".
    public static string FormatPrompt(string message)
    {
        if (string.IsNullOrEmpty(message)) return message;
        var m = System.Text.RegularExpressions.Regex.Match(message, @"^\s*Press\s+\[?\s*([A-Za-z0-9]+)\s*\]?\s+(?:to\s+)?(.*)$", System.Text.RegularExpressions.RegexOptions.Singleline);
        if (!m.Success) return message;

        string key = m.Groups[1].Value.ToUpper();
        if (key.StartsWith("ALPHA")) key = key.Substring(5);
        string rest = m.Groups[2].Value;
        if (rest.Length > 0) rest = char.ToUpper(rest[0]) + rest.Substring(1);
        // on a controller the key becomes the pad button (X / Square ...)
        Act act = GameInput.ActForKey(key);
        if (GameInput.UsingPad && act != Act.None)
            return GameInput.Key(act, key) + "  " + rest;
        return "<color=" + Hex(Get().key) + ">[ " + key + " ]</color>  " + rest;
    }
}
