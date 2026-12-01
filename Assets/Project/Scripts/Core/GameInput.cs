using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

// =====================================================================
// GameInput  =  keyboard / mouse AND controller (Xbox + PlayStation)
//
// Every script keeps its keyboard key; GameInput adds the controller
// button for the same action:
//      if (GameInput.Down(KeyCode.E, Act.Interact)) ...
//
// It also knows what you're playing with right now (the last device you
// touched) and whether the pad is Xbox or PlayStation, so prompts and
// hints can show the right button:
//      GameInput.Key(Act.Interact)  ->  "[ E ]"  /  "[ X ]"  /  "[ Square ]"
//      GameInput.DeviceChanged      ->  event when you switch
//
// CONTROLLER LAYOUT (souls style)
//   Left stick move · Right stick camera · L3 sprint · R3 lock-on
//   RB/R1 attack (hold = heavy) · RT/R2 heavy attack
//   LB/L1 block · LT/L2 kick · B/Circle dodge · A/Cross jump
//   X/Square interact / pick up · Y/Triangle use item (flask)
//   D-pad up draw/sheathe weapon · D-pad left/right quick slot
//   Start/Options pause · View/Touchpad inventory · D-pad down journal
//   Menus: D-pad / left stick move, A/Cross select, B/Circle back,
//          LB/RB (L1/R1) change tab, Y/Triangle special (defaults, inspect)
// =====================================================================

public enum Act
{
    None,
    // gameplay
    Attack, HeavyAttack, Block, Kick, Dodge, Jump, Sprint, Interact, UseItem, Equip, LockOn,
    QuickPrev, QuickNext, Pause, Inventory, Journal,
    // menus
    Up, Down, Left, Right, Submit, Cancel, TabPrev, TabNext, Special, Recenter, ZoomIn, ZoomOut
}

public enum InputKind { KeyboardMouse, Xbox, PlayStation }

[DefaultExecutionOrder(-1000)]
public class GameInput : MonoBehaviour
{
    public static InputKind Kind { get; private set; } = InputKind.KeyboardMouse;
    public static bool UsingPad { get { return Kind != InputKind.KeyboardMouse; } }
    public static event Action DeviceChanged;

    private static GameInput instance;

    // stick-as-d-pad for menus (edge + repeat)
    private static Vector2Int navNow, navPrev;
    private static float navRepeatAt;
    private static Vector2Int navPulse;

    // ===============================================================

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatic()
    {
        instance = null;
        DeviceChanged = null;
        Kind = InputKind.KeyboardMouse;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Create()
    {
        if (instance != null) return;
        GameObject go = new GameObject("Game Input");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<GameInput>();
    }

    private void Update()
    {
        DetectDevice();
        UpdateNav();
    }

    // ---------------------------------------------------------------
    // which device is in use
    // ---------------------------------------------------------------

    private static void DetectDevice()
    {
        Gamepad pad = Gamepad.current;
        bool padUsed = pad != null && PadTouched(pad);

        bool kbmUsed = false;
        if (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame) kbmUsed = true;
        Mouse m = Mouse.current;
        if (m != null && (m.leftButton.wasPressedThisFrame || m.rightButton.wasPressedThisFrame || m.delta.ReadValue().sqrMagnitude > 16f))
            kbmUsed = true;

        InputKind want = Kind;
        if (padUsed) want = PadKind(pad);
        else if (kbmUsed) want = InputKind.KeyboardMouse;
        else if (Kind != InputKind.KeyboardMouse && pad == null) want = InputKind.KeyboardMouse; // pad unplugged

        if (want != Kind)
        {
            Kind = want;
            if (DeviceChanged != null) DeviceChanged();
        }
    }

    private static bool PadTouched(Gamepad pad)
    {
        if (pad.leftStick.ReadValue().sqrMagnitude > 0.16f || pad.rightStick.ReadValue().sqrMagnitude > 0.16f) return true;
        if (pad.leftTrigger.ReadValue() > 0.4f || pad.rightTrigger.ReadValue() > 0.4f) return true;
        foreach (InputControl c in pad.allControls)
        {
            ButtonControl b = c as ButtonControl;
            if (b != null && b.wasPressedThisFrame && !b.synthetic) return true;
        }
        return false;
    }

    private static InputKind PadKind(Gamepad pad)
    {
        if (pad is UnityEngine.InputSystem.DualShock.DualShockGamepad) return InputKind.PlayStation;
        string n = (pad.description.manufacturer + " " + pad.description.product + " " + pad.name).ToLowerInvariant();
        if (n.Contains("sony") || n.Contains("dualshock") || n.Contains("dualsense") || n.Contains("playstation") || n.Contains("wireless controller"))
            return InputKind.PlayStation;
        return InputKind.Xbox;
    }

    // ---------------------------------------------------------------
    // queries
    // ---------------------------------------------------------------

    /// Keyboard key OR controller button pressed this frame.
    public static bool Down(KeyCode key, Act act)
    {
        return (key != KeyCode.None && Input.GetKeyDown(key)) || PadDown(act);
    }

    /// Keyboard key OR controller button held.
    public static bool Held(KeyCode key, Act act)
    {
        return (key != KeyCode.None && Input.GetKey(key)) || PadHeld(act);
    }

    public static bool PadDown(Act act)
    {
        Gamepad pad = Gamepad.current;
        if (pad == null) return false;
        switch (act)
        {
            case Act.Up: return navPulse.y > 0;
            case Act.Down: return navPulse.y < 0;
            case Act.Left: return navPulse.x < 0;
            case Act.Right: return navPulse.x > 0;
            case Act.HeavyAttack: return pad.rightTrigger.wasPressedThisFrame;
            case Act.Kick: return pad.leftTrigger.wasPressedThisFrame;
        }
        ButtonControl b = Button(pad, act);
        return b != null && b.wasPressedThisFrame;
    }

    public static bool PadHeld(Act act)
    {
        Gamepad pad = Gamepad.current;
        if (pad == null) return false;
        switch (act)
        {
            case Act.Up: return navNow.y > 0;
            case Act.Down: return navNow.y < 0;
            case Act.Left: return navNow.x < 0;
            case Act.Right: return navNow.x > 0;
        }
        ButtonControl b = Button(pad, act);
        return b != null && b.isPressed;
    }

    private static ButtonControl Button(Gamepad pad, Act act)
    {
        switch (act)
        {
            case Act.Attack: return pad.rightShoulder;
            case Act.HeavyAttack: return pad.rightTrigger;
            case Act.Block: return pad.leftShoulder;
            case Act.Kick: return pad.leftTrigger;
            case Act.Dodge: return pad.buttonEast;
            case Act.Jump: return pad.buttonSouth;
            case Act.Sprint: return pad.leftStickButton;
            case Act.Interact: return pad.buttonWest;
            case Act.UseItem: return pad.buttonNorth;
            case Act.Equip: return pad.dpad.up;
            case Act.LockOn: return pad.rightStickButton;
            case Act.QuickPrev: return pad.dpad.left;
            case Act.QuickNext: return pad.dpad.right;
            case Act.Pause: return pad.startButton;
            case Act.Inventory: return pad.selectButton;
            case Act.Journal: return pad.dpad.down;
            case Act.Submit: return pad.buttonSouth;
            case Act.Cancel: return pad.buttonEast;
            case Act.TabPrev: return pad.leftShoulder;
            case Act.TabNext: return pad.rightShoulder;
            case Act.Special: return pad.buttonNorth;
            case Act.Recenter: return pad.rightStickButton;
            case Act.ZoomIn: return pad.rightTrigger;
            case Act.ZoomOut: return pad.leftTrigger;
        }
        return null;
    }

    /// uGUI menus (pause menu, inventory): controller moves the selection and presses buttons.
    public static void NavigateUI()
    {
        if (Gamepad.current == null) return;
        UnityEngine.EventSystems.EventSystem es = UnityEngine.EventSystems.EventSystem.current;
        if (es == null) return;

        GameObject curGo = es.currentSelectedGameObject;
        UnityEngine.UI.Selectable cur = curGo != null && curGo.activeInHierarchy ? curGo.GetComponent<UnityEngine.UI.Selectable>() : null;
        bool dir = PadDown(Act.Up) || PadDown(Act.Down) || PadDown(Act.Left) || PadDown(Act.Right);

        if (cur == null)
        {
            if (!dir && !PadDown(Act.Submit)) return;
            foreach (UnityEngine.UI.Selectable s in UnityEngine.UI.Selectable.allSelectablesArray)
                if (s != null && s.IsInteractable() && s.gameObject.activeInHierarchy) { es.SetSelectedGameObject(s.gameObject); return; }
            return;
        }

        UnityEngine.UI.Selectable next = null;
        if (PadDown(Act.Up)) next = cur.FindSelectableOnUp();
        else if (PadDown(Act.Down)) next = cur.FindSelectableOnDown();
        else if (PadDown(Act.Left)) next = cur.FindSelectableOnLeft();
        else if (PadDown(Act.Right)) next = cur.FindSelectableOnRight();
        if (next != null) es.SetSelectedGameObject(next.gameObject);

        if (PadDown(Act.Submit))
            UnityEngine.EventSystems.ExecuteEvents.Execute(cur.gameObject, new UnityEngine.EventSystems.BaseEventData(es), UnityEngine.EventSystems.ExecuteEvents.submitHandler);
    }

    /// Left stick (menus / map panning), zero without a pad.
    public static Vector2 PadStick()
    {
        Gamepad pad = Gamepad.current;
        if (pad == null) return Vector2.zero;
        Vector2 v = pad.leftStick.ReadValue();
        return v.sqrMagnitude < 0.04f ? Vector2.zero : v;
    }

    // d-pad and left stick as one 8-way direction, with key-repeat when held
    private static void UpdateNav()
    {
        navPrev = navNow;
        navNow = Vector2Int.zero;
        navPulse = Vector2Int.zero;
        Gamepad pad = Gamepad.current;
        if (pad == null) return;

        Vector2 s = pad.leftStick.ReadValue();
        int x = pad.dpad.left.isPressed || s.x < -0.55f ? -1 : pad.dpad.right.isPressed || s.x > 0.55f ? 1 : 0;
        int y = pad.dpad.down.isPressed || s.y < -0.55f ? -1 : pad.dpad.up.isPressed || s.y > 0.55f ? 1 : 0;
        navNow = new Vector2Int(x, y);

        if (navNow != navPrev && navNow != Vector2Int.zero)
        {
            navPulse = navNow;
            navRepeatAt = Time.unscaledTime + 0.38f;
        }
        else if (navNow != Vector2Int.zero && Time.unscaledTime >= navRepeatAt)
        {
            navPulse = navNow;
            navRepeatAt = Time.unscaledTime + 0.11f;
        }
    }

    // ---------------------------------------------------------------
    // labels for prompts and hints
    // ---------------------------------------------------------------

    /// "[ E ]" on keyboard, the pad button on a controller (coloured face buttons).
    public static string Key(Act act, string keyboardLabel)
    {
        // controller: the button's icon (TMP sprite from Resources/Input/InputIcons)
        if (UsingPad && act != Act.None)
        {
            string icon = IconFor(act);
            if (!string.IsNullOrEmpty(icon)) return Sprite(icon);
        }

        string name = UsingPad && act != Act.None ? PadName(act) : keyboardLabel;
        if (string.IsNullOrEmpty(name)) name = keyboardLabel;
        return "<color=#8A8174>[ </color>" + Tint(act, name) + "<color=#8A8174> ]</color>";
    }

    /// Same, with the game's default keyboard key for that action.
    public static string Key(Act act)
    {
        return Key(act, DefaultKeyLabel(act));
    }

    public static string PadName(Act act)
    {
        bool ps = Kind == InputKind.PlayStation;
        switch (act)
        {
            case Act.Attack: return ps ? "R1" : "RB";
            case Act.HeavyAttack: return ps ? "R2" : "RT";
            case Act.Block: return ps ? "L1" : "LB";
            case Act.Kick: return ps ? "L2" : "LT";
            case Act.Dodge: case Act.Cancel: return ps ? "Circle" : "B";
            case Act.Jump: case Act.Submit: return ps ? "Cross" : "A";
            case Act.Sprint: return "L3";
            case Act.Interact: return ps ? "Square" : "X";
            case Act.UseItem: case Act.Special: return ps ? "Triangle" : "Y";
            case Act.Equip: return "D-pad Up";
            case Act.LockOn: case Act.Recenter: return "R3";
            case Act.QuickPrev: return "D-pad Left";
            case Act.QuickNext: return "D-pad Right";
            case Act.Pause: return ps ? "Options" : "Menu";
            case Act.Inventory: return ps ? "Touchpad" : "View";
            case Act.Journal: return "D-pad Down";
            case Act.Up: case Act.Down: return "D-pad";
            case Act.Left: case Act.Right: return "D-pad";
            case Act.TabPrev: return ps ? "L1" : "LB";
            case Act.TabNext: return ps ? "R1" : "RB";
            case Act.ZoomIn: return ps ? "R2" : "RT";
            case Act.ZoomOut: return ps ? "L2" : "LT";
        }
        return "";
    }

    public static string Sprite(string name) { return "<sprite name=\"" + name + "\">"; }

    /// Icon name in Resources/Input/InputIcons for an action on the current pad.
    public static string IconFor(Act act)
    {
        bool ps = Kind == InputKind.PlayStation;
        switch (act)
        {
            case Act.Attack: case Act.TabNext: return ps ? "ps_r1" : "xb_rb";
            case Act.HeavyAttack: case Act.ZoomIn: return ps ? "ps_r2" : "xb_rt";
            case Act.Block: case Act.TabPrev: return ps ? "ps_l1" : "xb_lb";
            case Act.Kick: case Act.ZoomOut: return ps ? "ps_l2" : "xb_lt";
            case Act.Dodge: case Act.Cancel: return ps ? "ps_circle" : "xb_b";
            case Act.Jump: case Act.Submit: return ps ? "ps_cross" : "xb_a";
            case Act.Sprint: return "l3";
            case Act.Interact: return ps ? "ps_square" : "xb_x";
            case Act.UseItem: case Act.Special: return ps ? "ps_triangle" : "xb_y";
            case Act.Equip: return "dpad_up";
            case Act.LockOn: case Act.Recenter: return "r3";
            case Act.QuickPrev: return "dpad_left";
            case Act.QuickNext: return "dpad_right";
            case Act.Pause: return ps ? "ps_options" : "xb_menu";
            case Act.Inventory: return ps ? "ps_touchpad" : "xb_view";
            case Act.Journal: return "dpad_down";
            case Act.Up: case Act.Down: return "dpad_ud";
            case Act.Left: case Act.Right: return "dpad_lr";
        }
        return null;
    }

    private static System.Collections.Generic.Dictionary<string, UnityEngine.Sprite> icons;

    /// The icon as a Sprite (for screens drawn with OnGUI, like the interaction prompt).
    public static UnityEngine.Sprite IconSprite(string name)
    {
        if (icons == null)
        {
            icons = new System.Collections.Generic.Dictionary<string, UnityEngine.Sprite>();
            foreach (UnityEngine.Sprite s in Resources.LoadAll<UnityEngine.Sprite>("Input/InputIcons")) icons[s.name] = s;
        }
        UnityEngine.Sprite sp;
        return icons.TryGetValue(name, out sp) ? sp : null;
    }

    // face buttons in their usual colours
    private static string Tint(Act act, string name)
    {
        if (!UsingPad) return "<color=#8A8174>" + name + "</color>";
        string c = null;
        switch (name)
        {
            case "A": c = "#7DBE5A"; break;
            case "B": c = "#D8604F"; break;
            case "X": c = "#5A8FD8"; break;
            case "Y": c = "#E0BE48"; break;
            case "Cross": c = "#8AA6E0"; break;
            case "Circle": c = "#E07070"; break;
            case "Square": c = "#D88AC0"; break;
            case "Triangle": c = "#5FC2A6"; break;
        }
        return "<color=" + (c ?? "#D1C7B5") + ">" + name + "</color>";
    }

    public static string DefaultKeyLabel(Act act)
    {
        switch (act)
        {
            case Act.Attack: return "LMB";
            case Act.HeavyAttack: return "Hold LMB";
            case Act.Block: return "RMB";
            case Act.Kick: return "Ctrl";
            case Act.Dodge: return "Alt";
            case Act.Jump: return "Space";
            case Act.Sprint: return "Shift";
            case Act.Interact: return "E";
            case Act.UseItem: return "Q";
            case Act.Equip: return "R";
            case Act.LockOn: return "Tab";
            case Act.Pause: case Act.Cancel: return "Esc";
            case Act.Inventory: return "I";
            case Act.Journal: return "J";
            case Act.Submit: return "Enter";
            case Act.TabPrev: return "Q";
            case Act.TabNext: return "E";
            case Act.Special: return "F";
            case Act.Recenter: return "C";
        }
        return "";
    }

    /// Two-way hints: "[ ↑ ↓ ]" on keyboard, "[ D-pad ]" on a controller.
    public static string NavKey(string keyboard)
    {
        return Key(Act.Up, keyboard);
    }

    /// Menu hint keys written for the keyboard ("↑ ↓", "Enter", "Esc", "Q / E" ...)
    /// shown as the matching controller button when a pad is in use.
    public static string Hint(string keyboard)
    {
        if (!UsingPad) return Key(Act.None, keyboard);
        bool ps = Kind == InputKind.PlayStation;
        switch (keyboard)
        {
            case "↑ ↓": case "W / S": case "↑↓": return Key(Act.Up, keyboard);
            case "↑↓←→": return Sprite("dpad");
            case "W A S D": return Sprite("stick_l");
            case "Scroll": case "+ / -": return Key(Act.ZoomOut, keyboard) + " " + Key(Act.ZoomIn, keyboard);
            case "Click": return Key(Act.Submit, keyboard);
            case "← →": return Key(Act.Left, keyboard);
            case "Q / E": return Key(Act.TabPrev, keyboard) + " " + Key(Act.TabNext, keyboard);
            case "Enter": return Key(Act.Submit, keyboard);
            case "Esc": return Key(Act.Cancel, keyboard);
            case "F": return Key(Act.Special, keyboard);
            case "J": return Key(Act.Journal, keyboard);
            case "I": return Key(Act.Inventory, keyboard);
            case "C": return Key(Act.Recenter, keyboard);
            case "E": return Key(Act.Interact, keyboard);
            case "Q": return Key(Act.UseItem, keyboard);
            case "Tab": return Key(Act.LockOn, keyboard);
        }
        return Key(Act.None, keyboard);
    }

    /// For "Press E to ..." prompts: which action a keyboard key stands for.
    public static Act ActForKey(string key)
    {
        switch (key.ToUpperInvariant())
        {
            case "E": case "G": case "R": case "F": return Act.Interact;
            case "Q": return Act.UseItem;
            case "TAB": return Act.LockOn;
            case "I": return Act.Inventory;
            case "J": return Act.Journal;
            case "ESC": case "ESCAPE": return Act.Pause;
            case "SPACE": return Act.Jump;
            case "ENTER": case "RETURN": return Act.Submit;
            case "C": return Act.Recenter;
        }
        return Act.None;
    }
}
