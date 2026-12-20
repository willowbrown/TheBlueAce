using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Touch screen support for phones and tablets: a floating steering stick on the left half of the screen, big buttons on the
/// right, and tap targets in the menus. Buttons are registered by the drawing code (in virtual UI units, see Ui) and tested
/// against the fingers in Poll(), so what you see is what you can press.
/// </summary>
public static class TouchUi
{
    public enum Scene { Menu, Play, Paused }

    public static bool Enabled;               // show touch controls: a phone or tablet, or the first time a finger touches the screen
    public static Scene Mode;                 // set by the game each frame
    public static Vector2 Move;               // steering stick, x right, y up (-1..1)
    public static bool Fire, Bomb, Climb, Dive;
    public static bool AnyTap;                // a finger went down outside every button while not flying
    public static bool Force;                 // test switch: draw touch controls on a PC

    struct Btn { public string id; public Rect r; }
    static List<Btn> cur = new List<Btn>(), live = new List<Btn>();
    static readonly HashSet<string> down = new HashSet<string>(), tapped = new HashSet<string>();

    const int Slots = 10;
    static readonly int[] slotId = new int[Slots];
    static readonly string[] slotBtn = new string[Slots];
    static readonly bool[] slotStick = new bool[Slots], slotUsed = new bool[Slots];
    static Vector2 anchor, knob;
    static bool stickOn;

    public static bool Down(string id) { return down.Contains(id); }
    public static bool Tapped(string id) { return tapped.Contains(id); }

    /// <summary>Called by the draw code every OnGUI repaint: a rectangle (virtual UI units) that reacts to touch.</summary>
    public static void Reg(string id, Rect r)
    {
        if (Event.current != null && Event.current.type == EventType.Repaint) cur.Add(new Btn { id = id, r = r });
    }

    /// <summary>First thing in OnGUI: the buttons drawn last repaint become the live ones.</summary>
    public static void BeginFrame()
    {
        if (Event.current == null || Event.current.type != EventType.Repaint) return;
        var t = live; live = cur; cur = t; cur.Clear();
    }

    static Vector2 ToUi(Vector2 px) { float s = Screen.height / Ui.H; return new Vector2(px.x / s, (Screen.height - px.y) / s); }

    public static void Poll()
    {
        Move = Vector2.zero; Fire = Bomb = Climb = Dive = false; AnyTap = false;
        down.Clear(); tapped.Clear();
        if (Application.isMobilePlatform || Force) Enabled = true;
#if ENABLE_INPUT_SYSTEM
        var ts = Touchscreen.current;
        if (ts == null) { stickOn = false; return; }
        for (int i = 0; i < Slots; i++) slotUsed[i] = false;
        float W = Screen.width / (Screen.height / Ui.H), hy = Ui.H * .88f;
        foreach (var t in ts.touches)
        {
            if (!t.press.isPressed)
            {
                if (t.press.wasPressedThisFrame)                         // a very quick tap: down and up inside one frame
                {
                    Enabled = true;
                    Vector2 qu = ToUi(t.position.ReadValue());
                    string qh = Hit(qu);
                    if (qh != null) tapped.Add(qh); else if (Mode != Scene.Play) AnyTap = true;
                }
                continue;
            }
            Enabled = true;
            int id = t.touchId.ReadValue();
            Vector2 u = ToUi(t.position.ReadValue());
            int s = -1;
            for (int i = 0; i < Slots; i++) if (slotId[i] == id && slotBtn[i] != null && slotBtn[i] != "free") { s = i; break; }
            if (s < 0)                                                   // a new finger
            {
                for (int i = 0; i < Slots; i++) if (slotBtn[i] == null || slotBtn[i] == "free") { s = i; break; }
                if (s < 0) continue;
                slotId[s] = id; slotBtn[s] = ""; slotStick[s] = false;
                string hit = Hit(u);
                if (hit != null) { slotBtn[s] = hit; tapped.Add(hit); }
                else if (Mode == Scene.Play) { if (u.x < W * .55f && u.y < hy) { slotStick[s] = true; anchor = u; knob = u; stickOn = true; } }
                else AnyTap = true;
            }
            slotUsed[s] = true;
            if (slotBtn[s].Length > 0) down.Add(slotBtn[s]);
            if (slotStick[s])
            {
                knob = u;
                Vector2 d = (u - anchor) / 70f;
                if (d.magnitude > 1f) { anchor = u - d.normalized * 70f; d = d.normalized; }   // the stick follows the finger
                Move = new Vector2(Mathf.Abs(d.x) < .1f ? 0 : d.x, Mathf.Abs(d.y) < .1f ? 0 : -d.y);
            }
        }
        bool anyStick = false;
        for (int i = 0; i < Slots; i++)
        {
            if (!slotUsed[i]) { slotBtn[i] = "free"; slotStick[i] = false; slotId[i] = -1; }
            else if (slotStick[i]) anyStick = true;
        }
        stickOn = anyStick;
        Fire = Down("fire"); Bomb = Down("bomb"); Climb = Down("climb"); Dive = Down("dive");
#endif
    }

    static string Hit(Vector2 u)
    {
        string best = null; float bd = float.MaxValue;
        foreach (var b in live)
        {
            if (!b.r.Contains(u)) continue;
            float d = (u - b.r.center).sqrMagnitude;
            if (d < bd) { bd = d; best = b.id; }
        }
        return best;
    }

    // ---- drawing ------------------------------------------------------------------------------------------------------
    public static void Button(string id, Rect r, string label, Color c, int size = 22)
    {
        Reg(id, r);
        bool on = Down(id);
        Ui.Box(r, new Color(c.r, c.g, c.b, on ? .75f : .28f));
        Ui.Frame(r, on ? Color.white : c, 3);
        Ui.Text(label, new Rect(r.x, r.y + r.height * .5f - size * .7f, r.width, r.height), size, Color.white, TextAnchor.UpperCenter);
    }

    /// <summary>Buttons and stick while flying.</summary>
    public static void DrawPlay(float W, float hy)
    {
        Button("pause", new Rect(W - 80, 8, 70, 50), "II", Ui.Cyan, 26);
        Button("climb", new Rect(W - 130, hy - 340, 110, 90), "CLIMB", Ui.Cyan, 20);
        Button("dive", new Rect(W - 130, hy - 240, 110, 90), "DIVE", Ui.Cyan, 20);
        Button("fire", new Rect(W - 150, hy - 120, 130, 105), "FIRE", Ui.Red, 26);
        Button("bomb", new Rect(W - 290, hy - 105, 125, 90), "BOMB", Ui.Yellow, 22);
        if (stickOn)
        {
            Ui.Frame(new Rect(anchor.x - 70, anchor.y - 70, 140, 140), new Color(1, 1, 1, .45f), 3);
            Ui.Box(new Rect(knob.x - 28, knob.y - 28, 56, 56), new Color(1, 1, 1, .45f));
        }
        else Ui.Text("DRAG HERE TO STEER", new Rect(14, hy - 60, 400, 30), 18, new Color(1, 1, 1, .5f));
    }
}
