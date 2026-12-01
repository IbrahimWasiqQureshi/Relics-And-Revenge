using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;

// =====================================================================
// InputHintText  =  a hint line that follows the device you play with
//
// Write the template with keyboard keys in braces:
//     "{Q / E}  Tabs        {↑↓←→}  Navigate        {F}  Inspect"
// It shows "[ Q / E ]" on keyboard and "[ LB / RB ]" / "[ L1 / R1 ]" on a
// controller, and redraws itself when you switch devices.
// =====================================================================

[RequireComponent(typeof(TMP_Text))]
public class InputHintText : MonoBehaviour
{
    [TextArea(1, 3)] public string template;

    private TMP_Text text;
    private static readonly Regex Token = new Regex(@"\{([^}]+)\}");

    private void OnEnable()
    {
        GameInput.DeviceChanged += Render;
        Render();
    }

    private void OnDisable()
    {
        GameInput.DeviceChanged -= Render;
    }

    public void Set(string newTemplate)
    {
        template = newTemplate;
        Render();
    }

    public void Render()
    {
        if (text == null) text = GetComponent<TMP_Text>();
        if (text == null || string.IsNullOrEmpty(template)) return;
        text.richText = true;
        text.text = Token.Replace(template, m => GameInput.Hint(m.Groups[1].Value));
    }

    /// Adds (or finds) the component on a text and sets its template.
    public static InputHintText On(TMP_Text t, string template)
    {
        InputHintText h = t.GetComponent<InputHintText>();
        if (h == null) h = t.gameObject.AddComponent<InputHintText>();
        h.Set(template);
        return h;
    }
}
