using System.Collections.Generic;
using UnityEngine;

// =====================================================================
// PickupNotice  =  the small "+ Healing Flask" message on the right side
// of the screen when something goes into the inventory.
//
// Works on its own:  PickupNotice.Show(item, amount)  or  PickupNotice.Show("text")
// (ItemPickup, the healing flask and the key call it when picked up.)
// =====================================================================

public class PickupNotice : MonoBehaviour
{
    private class Line
    {
        public string text;
        public Sprite icon;
        public Color iconColor;
        public float time;
    }

    private static PickupNotice instance;

    private readonly List<Line> lines = new List<Line>();
    private const float Duration = 3.2f;
    private GUIStyle style;
    private bool listening;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatic()
    {
        instance = null;
    }

    private static PickupNotice Get()
    {
        if (instance == null)
        {
            GameObject go = new GameObject("Pickup Notice");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<PickupNotice>();
        }

        return instance;
    }

    public static void Show(ItemData item, int amount)
    {
        if (item == null) return;

        string text = amount > 1 ? item.displayName + "  x" + amount : item.displayName;
        Get().Push(text, item.icon, item.iconColor);
    }

    public static void Show(string message)
    {
        Get().Push(message, null, Color.white);
    }

    private void Push(string text, Sprite icon, Color color)
    {
        lines.Add(new Line { text = text, icon = icon, iconColor = color, time = Time.unscaledTime });

        if (lines.Count > 4)
            lines.RemoveAt(0);
    }

    private void OnGUI()
    {
        if (lines.Count == 0 || PauseMenu.IsPaused)
            return;

        float scale = Screen.height / 1080f;

        if (style == null)
        {
            style = new GUIStyle(GUI.skin.label);
            style.alignment = TextAnchor.MiddleLeft;
            style.normal.textColor = new Color(0.92f, 0.84f, 0.66f);
        }

        style.fontSize = Mathf.RoundToInt(30 * scale);
        if (GameUIStyle.Get().bodyFont != null) style.font = GameUIStyle.Get().bodyFont; // game font

        float w = 420 * scale, h = 50 * scale;
        float x = Screen.width - w - 40 * scale;
        float y = Screen.height * 0.62f;

        for (int i = lines.Count - 1; i >= 0; i--)
        {
            float age = Time.unscaledTime - lines[i].time;

            if (age > Duration)
            {
                lines.RemoveAt(i);
                continue;
            }
        }

        for (int i = 0; i < lines.Count; i++)
        {
            Line line = lines[i];
            float age = Time.unscaledTime - line.time;
            float alpha = Mathf.Clamp01(age * 5f) * Mathf.Clamp01((Duration - age) * 2f);
            float slide = (1f - Mathf.Clamp01(age * 5f)) * 30f * scale;

            Rect r = new Rect(x + slide, y + i * (h + 6 * scale), w, h);

            GUI.color = new Color(0.07f, 0.06f, 0.05f, 0.82f * alpha);
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = new Color(0.76f, 0.60f, 0.34f, alpha);
            GUI.DrawTexture(new Rect(r.x, r.y, 3 * scale, r.height), Texture2D.whiteTexture);

            float textX = r.x + 18 * scale;

            if (line.icon != null)
            {
                Rect ir = new Rect(r.x + 14 * scale, r.y + 9 * scale, 32 * scale, 32 * scale);
                GUI.color = new Color(line.iconColor.r, line.iconColor.g, line.iconColor.b, alpha);
                Rect uv = line.icon.textureRect;
                Texture tex = line.icon.texture;
                GUI.DrawTextureWithTexCoords(ir, tex, new Rect(uv.x / tex.width, uv.y / tex.height, uv.width / tex.width, uv.height / tex.height));
                textX = ir.xMax + 14 * scale;
            }

            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.Label(new Rect(textX, r.y, r.xMax - textX - 8 * scale, r.height), line.text, style);
        }

        GUI.color = Color.white;
    }
}
