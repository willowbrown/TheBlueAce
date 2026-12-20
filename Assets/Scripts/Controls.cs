using System;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
#endif

/// <summary>Game actions that can be bound to controller buttons on the setup page.</summary>
public enum Act { Fire, Bomb, Climb, Dive, Pause, Mute }

/// <summary>Controller buttons using Xbox names (on a PlayStation pad: A=Cross, B=Circle, X=Square, Y=Triangle).</summary>
public enum PadButton { None = -1, A, B, X, Y, LB, RB, LT, RT, Back, Start, L3, R3, DUp, DDown, DLeft, DRight }

/// <summary>Everything the controller setup page can change. Saved to PlayerPrefs as JSON.</summary>
[Serializable]
public class PadSettings
{
    public const int Slots = 2;
    public int[] bind = new int[6 * Slots];
    public int moveStick;              // 0 = left stick moves the plane, 1 = right stick
    public float deadzone = .2f;
    public bool altOnOtherStick = true; // the other stick's vertical axis climbs / dives
    public bool invertAlt;
    public bool rumble = true;

    public PadSettings() { Reset(); }

    public int Get(Act a, int slot) { return bind[(int)a * Slots + slot]; }
    public void Set(Act a, int slot, PadButton b) { bind[(int)a * Slots + slot] = (int)b; }

    public void Reset()
    {
        for (int i = 0; i < bind.Length; i++) bind[i] = -1;
        Set(Act.Fire, 0, PadButton.A);   Set(Act.Fire, 1, PadButton.RT);
        Set(Act.Bomb, 0, PadButton.X);   Set(Act.Bomb, 1, PadButton.B);
        Set(Act.Climb, 0, PadButton.RB);
        Set(Act.Dive, 0, PadButton.LB);
        Set(Act.Pause, 0, PadButton.Start);
        Set(Act.Mute, 0, PadButton.Back);
        moveStick = 0; deadzone = .2f; altOnOtherStick = true; invertAlt = false; rumble = true;
    }
}

enum Key2 { Left, Right, Up, Down, A, Z, W, S, Space, F, B, X, P, Esc, M, Enter, Tab, C, F2, Delete, Back, L }

/// <summary>
/// One place that reads keyboard and controller. Works with the new Input System (controller support)
/// and falls back to the legacy Input Manager (keyboard only) if the package is not active.
/// </summary>
public static class Controls
{
    public static PadSettings S = new PadSettings();

    // ---- results, refreshed by Poll() ---------------------------------------
    public static Vector2 Move;             // x right, y up, -1..1
    public static float Alt;                // +1 climb, -1 dive
    public static bool Fire, Bomb;
    public static bool PausePressed, MutePressed, StartPressed, SetupPressed, EscPressed;
    public static int NavX, NavY;           // menu navigation with auto-repeat (NavY +1 = down)
    public static bool Confirm, Cancel, Clear;
    public static bool AcceptPressed;       // Enter or pad A (not Space: used while typing a name)
    public static bool PilotPressed;        // L or pad B: change pilot (title screen)
    public static string Typed = "";        // characters typed on the keyboard this frame
    public static bool PadConnected;
    public static string PadName = "";
    public static Vector2 StickL, StickR;   // raw, for the test panel
    public static bool InputSystemActive
    {
        get
        {
#if ENABLE_INPUT_SYSTEM
            return true;
#else
            return false;
#endif
        }
    }

    const string Pref = "BlueAceControls";
    static readonly int KeyCount = Enum.GetValues(typeof(Key2)).Length;
    static readonly bool[] kHeld = new bool[32], kPrev = new bool[32];
    static readonly bool[] aHeld = new bool[6], aPrev = new bool[6];
    static bool padAPrev, padBPrev, padXPrev, padYPrev;
    static Vector2Int navPrev;
    static float navT, rumbleT;
    static string typedBuf = "";
    static void OnText(char ch) { if (typedBuf.Length < 16) typedBuf += ch; }
#if ENABLE_INPUT_SYSTEM
    static Keyboard textKb;
#endif

    public static void Load()
    {
        try
        {
            string j = PlayerPrefs.GetString(Pref, "");
            if (!string.IsNullOrEmpty(j))
            {
                var s = JsonUtility.FromJson<PadSettings>(j);
                if (s != null && s.bind != null && s.bind.Length == 6 * PadSettings.Slots) S = s;
            }
        }
        catch (Exception) { S = new PadSettings(); }
    }

    public static void Save()
    {
        PlayerPrefs.SetString(Pref, JsonUtility.ToJson(S));
        PlayerPrefs.Save();
    }

    // ---- keyboard --------------------------------------------------------------
    static bool Held(Key2 k)
    {
#if ENABLE_INPUT_SYSTEM
        var kb = Keyboard.current;
        if (kb == null) return false;
        switch (k)
        {
            case Key2.Left: return kb.leftArrowKey.isPressed;
            case Key2.Right: return kb.rightArrowKey.isPressed;
            case Key2.Up: return kb.upArrowKey.isPressed;
            case Key2.Down: return kb.downArrowKey.isPressed;
            case Key2.A: return kb.aKey.isPressed;
            case Key2.Z: return kb.zKey.isPressed;
            case Key2.W: return kb.wKey.isPressed;
            case Key2.S: return kb.sKey.isPressed;
            case Key2.Space: return kb.spaceKey.isPressed;
            case Key2.F: return kb.fKey.isPressed;
            case Key2.B: return kb.bKey.isPressed;
            case Key2.X: return kb.xKey.isPressed;
            case Key2.P: return kb.pKey.isPressed;
            case Key2.Esc: return kb.escapeKey.isPressed;
            case Key2.M: return kb.mKey.isPressed;
            case Key2.Enter: return kb.enterKey.isPressed;
            case Key2.Tab: return kb.tabKey.isPressed;
            case Key2.C: return kb.cKey.isPressed;
            case Key2.F2: return kb.f2Key.isPressed;
            case Key2.Delete: return kb.deleteKey.isPressed;
            case Key2.Back: return kb.backspaceKey.isPressed;
            case Key2.L: return kb.lKey.isPressed;
        }
        return false;
#else
        KeyCode c;
        switch (k)
        {
            case Key2.Left: c = KeyCode.LeftArrow; break;
            case Key2.Right: c = KeyCode.RightArrow; break;
            case Key2.Up: c = KeyCode.UpArrow; break;
            case Key2.Down: c = KeyCode.DownArrow; break;
            case Key2.A: c = KeyCode.A; break;
            case Key2.Z: c = KeyCode.Z; break;
            case Key2.W: c = KeyCode.W; break;
            case Key2.S: c = KeyCode.S; break;
            case Key2.Space: c = KeyCode.Space; break;
            case Key2.F: c = KeyCode.F; break;
            case Key2.B: c = KeyCode.B; break;
            case Key2.X: c = KeyCode.X; break;
            case Key2.P: c = KeyCode.P; break;
            case Key2.Esc: c = KeyCode.Escape; break;
            case Key2.M: c = KeyCode.M; break;
            case Key2.Enter: c = KeyCode.Return; break;
            case Key2.Tab: c = KeyCode.Tab; break;
            case Key2.C: c = KeyCode.C; break;
            case Key2.F2: c = KeyCode.F2; break;
            case Key2.Delete: c = KeyCode.Delete; break;
            case Key2.L: c = KeyCode.L; break;
            default: c = KeyCode.Backspace; break;
        }
        return Input.GetKey(c);
#endif
    }

    static bool K(Key2 k) { return kHeld[(int)k]; }
    static bool KEdge(Key2 k) { return kHeld[(int)k] && !kPrev[(int)k]; }

    // ---- controller ------------------------------------------------------------
#if ENABLE_INPUT_SYSTEM
    static ButtonControl Btn(Gamepad g, PadButton b)
    {
        switch (b)
        {
            case PadButton.A: return g.buttonSouth;
            case PadButton.B: return g.buttonEast;
            case PadButton.X: return g.buttonWest;
            case PadButton.Y: return g.buttonNorth;
            case PadButton.LB: return g.leftShoulder;
            case PadButton.RB: return g.rightShoulder;
            case PadButton.LT: return g.leftTrigger;
            case PadButton.RT: return g.rightTrigger;
            case PadButton.Back: return g.selectButton;
            case PadButton.Start: return g.startButton;
            case PadButton.L3: return g.leftStickButton;
            case PadButton.R3: return g.rightStickButton;
            case PadButton.DUp: return g.dpad.up;
            case PadButton.DDown: return g.dpad.down;
            case PadButton.DLeft: return g.dpad.left;
            case PadButton.DRight: return g.dpad.right;
        }
        return null;
    }
#endif

    public static bool PadHeld(PadButton b)
    {
#if ENABLE_INPUT_SYSTEM
        var g = Gamepad.current;
        if (g == null || b == PadButton.None) return false;
        var c = Btn(g, b);
        return c != null && c.isPressed;
#else
        return false;
#endif
    }

    static bool PadAct(Act a)
    {
        for (int s = 0; s < PadSettings.Slots; s++)
        {
            int b = S.Get(a, s);
            if (b >= 0 && PadHeld((PadButton)b)) return true;
        }
        return false;
    }

    /// <summary>First controller button currently held (used while rebinding), or None.</summary>
    public static PadButton PadCapture()
    {
        foreach (PadButton b in Enum.GetValues(typeof(PadButton)))
            if (b != PadButton.None && PadHeld(b)) return b;
        return PadButton.None;
    }

    public static string Name(int b)
    {
        switch ((PadButton)b)
        {
            case PadButton.Back: return "BACK";
            case PadButton.DUp: return "D-UP";
            case PadButton.DDown: return "D-DOWN";
            case PadButton.DLeft: return "D-LEFT";
            case PadButton.DRight: return "D-RIGHT";
            case PadButton.None: return "---";
        }
        return ((PadButton)b).ToString().ToUpper();
    }

    static Vector2 Dead(Vector2 v, float dz)
    {
        float m = v.magnitude;
        if (m < dz) return Vector2.zero;
        return v.normalized * Mathf.Min(1f, (m - dz) / (1f - dz));
    }

    public static void Rumble(float low, float high, float dur)
    {
#if ENABLE_INPUT_SYSTEM
        var g = Gamepad.current;
        if (g == null || !S.rumble) return;
        g.SetMotorSpeeds(low, high);
        rumbleT = dur;
#endif
    }

    public static void StopRumble()
    {
#if ENABLE_INPUT_SYSTEM
        var g = Gamepad.current;
        if (g != null) g.ResetHaptics();
#endif
        rumbleT = 0;
    }

    // ---- per-frame poll ----------------------------------------------------------
    public static void Poll(float dt)
    {
        for (int i = 0; i < KeyCount; i++) { kPrev[i] = kHeld[i]; kHeld[i] = Held((Key2)i); }
#if ENABLE_INPUT_SYSTEM
        var kbd = Keyboard.current;
        if (kbd != textKb) { if (textKb != null) textKb.onTextInput -= OnText; textKb = kbd; if (kbd != null) kbd.onTextInput += OnText; }
        Typed = typedBuf; typedBuf = "";
#else
        Typed = Input.inputString;
#endif

        Vector2 mv = Vector2.zero;
        float alt = 0;
        if (K(Key2.Left)) mv.x -= 1;
        if (K(Key2.Right)) mv.x += 1;
        if (K(Key2.Up)) mv.y += 1;
        if (K(Key2.Down)) mv.y -= 1;
        if (K(Key2.A) || K(Key2.W)) alt += 1;
        if (K(Key2.Z) || K(Key2.S)) alt -= 1;

        PadConnected = false;
        PadName = "";
        StickL = StickR = Vector2.zero;
        bool padA = false, padB = false, padX = false, padY = false;
        Vector2Int padNav = Vector2Int.zero;
#if ENABLE_INPUT_SYSTEM
        var g = Gamepad.current;
        if (g != null)
        {
            PadConnected = true;
            PadName = g.displayName;
            StickL = g.leftStick.ReadValue();
            StickR = g.rightStick.ReadValue();
            Vector2 mStick = S.moveStick == 0 ? StickL : StickR;
            Vector2 aStick = S.moveStick == 0 ? StickR : StickL;
            mv += Dead(mStick, S.deadzone);
            if (g.dpad.left.isPressed) mv.x -= 1;
            if (g.dpad.right.isPressed) mv.x += 1;
            if (g.dpad.up.isPressed) mv.y += 1;
            if (g.dpad.down.isPressed) mv.y -= 1;
            if (S.altOnOtherStick) alt += Dead(aStick, S.deadzone).y * (S.invertAlt ? -1f : 1f);
            if (PadAct(Act.Climb)) alt += 1;
            if (PadAct(Act.Dive)) alt -= 1;
            padA = g.buttonSouth.isPressed;
            padB = g.buttonEast.isPressed;
            padX = g.buttonWest.isPressed;
            padY = g.buttonNorth.isPressed;
            Vector2 nv = StickL;
            if (g.dpad.left.isPressed || nv.x < -.6f) padNav.x = -1;
            else if (g.dpad.right.isPressed || nv.x > .6f) padNav.x = 1;
            if (g.dpad.up.isPressed || nv.y > .6f) padNav.y = -1;
            else if (g.dpad.down.isPressed || nv.y < -.6f) padNav.y = 1;
        }
        if (rumbleT > 0)
        {
            rumbleT -= dt;
            if (rumbleT <= 0 && g != null) g.ResetHaptics();
        }
#endif
        TouchUi.Poll(); mv += TouchUi.Move; alt += (TouchUi.Climb ? 1 : 0) - (TouchUi.Dive ? 1 : 0);
        Move = Vector2.ClampMagnitude(mv, 1f);
        Alt = Mathf.Clamp(alt, -1f, 1f);

        for (int a = 0; a < 6; a++) { aPrev[a] = aHeld[a]; aHeld[a] = PadAct((Act)a); }
        Fire = K(Key2.Space) || K(Key2.F) || aHeld[(int)Act.Fire] || TouchUi.Fire;
        Bomb = K(Key2.B) || K(Key2.X) || aHeld[(int)Act.Bomb] || TouchUi.Bomb;
        PausePressed = KEdge(Key2.P) || KEdge(Key2.Esc) || (aHeld[(int)Act.Pause] && !aPrev[(int)Act.Pause]) || TouchUi.Tapped("pause");
        MutePressed = KEdge(Key2.M) || (aHeld[(int)Act.Mute] && !aPrev[(int)Act.Mute]);
        StartPressed = KEdge(Key2.Space) || KEdge(Key2.Enter) || (padA && !padAPrev) || TouchUi.AnyTap;
        SetupPressed = KEdge(Key2.C) || KEdge(Key2.F2) || KEdge(Key2.Tab) || (padY && !padYPrev);
        EscPressed = KEdge(Key2.Esc);
        AcceptPressed = KEdge(Key2.Enter) || (padA && !padAPrev) || TouchUi.Tapped("ok");
        PilotPressed = KEdge(Key2.L) || (padB && !padBPrev) || TouchUi.Tapped("pilot");
        Confirm = KEdge(Key2.Enter) || KEdge(Key2.Space) || (padA && !padAPrev);
        Cancel = KEdge(Key2.Esc) || (padB && !padBPrev) || TouchUi.Tapped("back");
        Clear = KEdge(Key2.Delete) || KEdge(Key2.Back) || (padX && !padXPrev) || TouchUi.Tapped("del");
        padAPrev = padA; padBPrev = padB; padXPrev = padX; padYPrev = padY;

        // menu navigation with auto-repeat
        var d = padNav;
        if (K(Key2.Left)) d.x = -1; else if (K(Key2.Right)) d.x = 1;
        if (K(Key2.Up)) d.y = -1; else if (K(Key2.Down)) d.y = 1;
        NavX = NavY = 0;
        if (d != Vector2Int.zero)
        {
            if (d != navPrev) { NavX = d.x; NavY = d.y; navT = .35f; }
            else { navT -= dt; if (navT <= 0) { NavX = d.x; NavY = d.y; navT = .09f; } }
        }
        navPrev = d;
    }
}
