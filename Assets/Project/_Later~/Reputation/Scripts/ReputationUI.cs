using System;
using System.Collections.Generic;
using UnityEngine;

// =====================================================================
// ReputationUI  =  everything on screen for the reputation system
//   - top-right: coins + reputation tier with a bar
//   - quest tracker (active quests and their objective)
//   - dialogue box with keyboard choices  ([Y] Accept  [N] Decline ...)
//
// Created automatically. Other scripts just call:
//   ReputationUI.OpenDialogue("Amira", "Please help!", options, closeIfFartherThan, fromTransform);
//   ReputationUI.SetObjective("raid_amira", "Defeat the raiders (2/3)");
//   ReputationUI.ClearObjective("raid_amira");
// Drawn with the same dark/gold style as the pickup messages.
// =====================================================================

public class ReputationUI : MonoBehaviour
{
    public class Option
    {
        public KeyCode key;
        public string label;
        public Action onChosen;
        public bool enabled = true;

        public Option(KeyCode key, string label, Action onChosen, bool enabled = true)
        {
            this.key = key; this.label = label; this.onChosen = onChosen; this.enabled = enabled;
        }
    }

    private static ReputationUI instance;

    private string speaker;
    private string body;
    private List<Option> options = new List<Option>();
    private Transform dialogueAnchor;
    private float dialogueMaxDistance;
    private bool dialogueOpen;
    private int openedFrame;

    private readonly Dictionary<string, string> objectives = new Dictionary<string, string>();

    private GUIStyle small, title, text, optionStyle;
    private static readonly Color Gold = new Color(0.76f, 0.60f, 0.34f);
    private static readonly Color Panel = new Color(0.07f, 0.06f, 0.05f, 0.88f);
    private static readonly Color Cream = new Color(0.92f, 0.84f, 0.66f);

    public static bool DialogueOpen { get { return instance != null && instance.dialogueOpen; } }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatic() { instance = null; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoCreate() { Get(); }

    private static ReputationUI Get()
    {
        if (instance == null)
        {
            var go = new GameObject("Reputation UI");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<ReputationUI>();
        }
        return instance;
    }

    // ---------------- API ----------------

    public static void OpenDialogue(string speaker, string body, List<Option> options, Transform anchor = null, float maxDistance = 6f)
    {
        var ui = Get();
        ui.speaker = speaker;
        ui.body = body;
        ui.options = options ?? new List<Option>();
        ui.dialogueAnchor = anchor;
        ui.dialogueMaxDistance = maxDistance;
        ui.dialogueOpen = true;
        ui.openedFrame = Time.frameCount;
    }

    public static void CloseDialogue()
    {
        if (instance != null) instance.dialogueOpen = false;
    }

    public static void SetObjective(string id, string line) { Get().objectives[id] = line; }
    public static void ClearObjective(string id) { if (instance != null) instance.objectives.Remove(id); }

    // ---------------- input ----------------

    private void Update()
    {
        if (!dialogueOpen) return;
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (dialogueAnchor != null && player != null &&
            Vector3.Distance(player.transform.position, dialogueAnchor.position) > dialogueMaxDistance)
        {
            dialogueOpen = false;
            return;
        }

        if (Time.frameCount == openedFrame) return; // don't take the key that opened it

        foreach (var o in options)
        {
            if (o.enabled && Input.GetKeyDown(o.key))
            {
                dialogueOpen = false;
                if (o.onChosen != null) o.onChosen();
                break;
            }
        }
    }

    // ---------------- drawing ----------------

    private void OnGUI()
    {
        if (PauseMenu.IsPaused) return;

        float s = Screen.height / 1080f;
        BuildStyles(s);

        DrawStatus(s);
        DrawObjectives(s);
        if (dialogueOpen) DrawDialogue(s);
    }

    private void BuildStyles(float s)
    {
        if (small == null)
        {
            small = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleRight };
            title = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold };
            text = new GUIStyle(GUI.skin.label) { wordWrap = true };
            optionStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold };
        }
        small.fontSize = Mathf.RoundToInt(22 * s);
        title.fontSize = Mathf.RoundToInt(30 * s);
        text.fontSize = Mathf.RoundToInt(25 * s);
        optionStyle.fontSize = Mathf.RoundToInt(24 * s);
    }

    private void DrawStatus(float s)
    {
        var rep = ReputationManager.Instance;
        var tier = rep.CurrentTier;
        var cfg = rep.Config;

        float w = 330 * s, h = 92 * s;
        Rect r = new Rect(Screen.width - w - 30 * s, 30 * s, w, h);
        Box(r);

        small.normal.textColor = Cream;
        GUI.Label(new Rect(r.x, r.y + 8 * s, r.width - 16 * s, 30 * s), Wallet.Coins + "  " + Wallet.CurrencyName, small);

        small.normal.textColor = ReputationManager.TierColor(tier);
        string sign = rep.Reputation > 0 ? "+" : "";
        GUI.Label(new Rect(r.x, r.y + 36 * s, r.width - 16 * s, 28 * s), ReputationManager.TierName(tier) + "  (" + sign + rep.Reputation + ")", small);

        // bar: centre = 0
        Rect bar = new Rect(r.x + 16 * s, r.y + h - 20 * s, r.width - 32 * s, 7 * s);
        GUI.color = new Color(1f, 1f, 1f, 0.12f);
        GUI.DrawTexture(bar, Texture2D.whiteTexture);
        float centre = bar.x + bar.width * 0.5f;
        float t = rep.Reputation >= 0 ? rep.Reputation / (float)cfg.maxReputation : rep.Reputation / (float)-cfg.minReputation;
        float fillW = Mathf.Abs(t) * bar.width * 0.5f;
        GUI.color = ReputationManager.TierColor(tier);
        GUI.DrawTexture(new Rect(t >= 0 ? centre : centre - fillW, bar.y, fillW, bar.height), Texture2D.whiteTexture);
        GUI.color = Cream;
        GUI.DrawTexture(new Rect(centre - 1 * s, bar.y - 3 * s, 2 * s, bar.height + 6 * s), Texture2D.whiteTexture);
        GUI.color = Color.white;
    }

    private void DrawObjectives(float s)
    {
        if (objectives.Count == 0) return;

        float w = 420 * s, lineH = 32 * s;
        float h = 44 * s + objectives.Count * lineH;
        Rect r = new Rect(Screen.width - w - 30 * s, 140 * s, w, h);
        Box(r);

        title.fontSize = Mathf.RoundToInt(22 * s);
        title.normal.textColor = Gold;
        GUI.Label(new Rect(r.x + 16 * s, r.y + 6 * s, r.width, 32 * s), "QUESTS", title);

        text.fontSize = Mathf.RoundToInt(21 * s);
        text.normal.textColor = Cream;
        int i = 0;
        foreach (var kv in objectives)
        {
            GUI.Label(new Rect(r.x + 16 * s, r.y + 40 * s + i * lineH, r.width - 24 * s, lineH), "• " + kv.Value, text);
            i++;
        }
        title.fontSize = Mathf.RoundToInt(30 * s);
        text.fontSize = Mathf.RoundToInt(25 * s);
    }

    private void DrawDialogue(float s)
    {
        float w = 900 * s, rowH = 40 * s, pad = 28 * s;

        // lay the options out in rows so long shop lines never run off the box
        var rows = new List<List<KeyValuePair<Option, float>>>();
        var row = new List<KeyValuePair<Option, float>>();
        float x = 0f, maxW = w - pad * 2f;
        foreach (var o in options)
        {
            float ow = optionStyle.CalcSize(new GUIContent("[" + o.key + "]  " + o.label)).x + 36 * s;
            if (row.Count > 0 && x + ow > maxW) { rows.Add(row); row = new List<KeyValuePair<Option, float>>(); x = 0f; }
            row.Add(new KeyValuePair<Option, float>(o, ow));
            x += ow;
        }
        if (row.Count > 0) rows.Add(row);

        float h = 210 * s + Mathf.Max(0, rows.Count - 1) * rowH;
        Rect r = new Rect((Screen.width - w) * 0.5f, Screen.height - h - 60 * s, w, h);
        Box(r);

        title.normal.textColor = Gold;
        GUI.Label(new Rect(r.x + pad, r.y + 16 * s, r.width, 40 * s), speaker, title);

        text.normal.textColor = Cream;
        GUI.Label(new Rect(r.x + pad, r.y + 60 * s, r.width - pad * 2f, 100 * s), body, text);

        float y = r.y + 160 * s;
        foreach (var line in rows)
        {
            float ox = r.x + pad;
            foreach (var kv in line)
            {
                optionStyle.normal.textColor = kv.Key.enabled ? Color.white : new Color(1f, 1f, 1f, 0.35f);
                GUI.Label(new Rect(ox, y, kv.Value, rowH), "[" + kv.Key.key + "]  " + kv.Key.label, optionStyle);
                ox += kv.Value;
            }
            y += rowH;
        }
    }

    private void Box(Rect r)
    {
        GUI.color = Panel;
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = Gold;
        GUI.DrawTexture(new Rect(r.x, r.y, 3, r.height), Texture2D.whiteTexture);
        GUI.color = Color.white;
    }
}
