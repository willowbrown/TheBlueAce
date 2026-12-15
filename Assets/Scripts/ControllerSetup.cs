using UnityEngine;

/// <summary>
/// The controller setup page: rebind buttons, pick the movement stick, tune the dead zone,
/// toggle rumble, and watch a live test panel. Works with mouse, keyboard or the controller itself.
/// </summary>
public class ControllerSetup
{
    public bool Open;

    const int BindRows = 6;
    // rows 0-5 = action bindings, then options
    const int RMoveStick = 6, RDead = 7, RAltStick = 8, RInvert = 9, RRumble = 10, RTest = 11, RReset = 12, RBack = 13, Rows = 14;
    static readonly string[] ActNames = { "MACHINE GUN", "DROP BOMB", "CLIMB", "DIVE", "PAUSE", "MUTE SOUND" };

    int row, col;
    bool rebinding;
    int rbPhase;           // 0 = wait until all buttons are released, 1 = wait for a press
    float rbTime;
    string note = "";
    float noteT;

    public void Show()
    {
        Open = true;
        row = 0; col = 0; rebinding = false;
    }

    void Close()
    {
        Open = false;
        rebinding = false;
        Controls.Save();
        Controls.StopRumble();
    }

    void Note(string s) { note = s; noteT = 3f; }

    void StartRebind(int r, int c)
    {
        row = r; col = c;
        if (!Controls.PadConnected) { Note("NO CONTROLLER FOUND - CONNECT ONE AND PRESS A BUTTON"); return; }
        rebinding = true; rbPhase = 0; rbTime = 0;
    }

    void Activate(int r)
    {
        var s = Controls.S;
        switch (r)
        {
            case RMoveStick: s.moveStick = 1 - s.moveStick; break;
            case RAltStick: s.altOnOtherStick = !s.altOnOtherStick; break;
            case RInvert: s.invertAlt = !s.invertAlt; break;
            case RRumble: s.rumble = !s.rumble; if (s.rumble) Controls.Rumble(.6f, .6f, .3f); break;
            case RTest: Controls.Rumble(.8f, .8f, .5f); if (!Controls.PadConnected) Note("NO CONTROLLER FOUND"); break;
            case RReset: s.Reset(); Note("DEFAULTS RESTORED"); break;
            case RBack: Close(); break;
        }
        Controls.Save();
    }

    void Adjust(int r, int dir)
    {
        var s = Controls.S;
        if (r == RDead) s.deadzone = Mathf.Clamp(Mathf.Round((s.deadzone + dir * .02f) * 100f) / 100f, 0f, .6f);
        else if (r == RMoveStick) s.moveStick = dir < 0 ? 0 : 1;
        else if (r == RAltStick || r == RInvert || r == RRumble) Activate(r);
        Controls.Save();
    }

    /// <summary>Called every frame (after Controls.Poll) while the page is open.</summary>
    public void Tick(float dt)
    {
        if (noteT > 0) noteT -= dt;
        if (rebinding)
        {
            rbTime += dt;
            if (Controls.EscPressed || rbTime > 8f) { rebinding = false; Note("CANCELLED"); return; }
            if (rbPhase == 0) { if (Controls.PadCapture() == PadButton.None) rbPhase = 1; return; }
            var b = Controls.PadCapture();
            if (b != PadButton.None)
            {
                Controls.S.Set((Act)row, col, b);
                Controls.Save();
                rebinding = false;
                Note(ActNames[row] + " = " + Controls.Name((int)b));
            }
            return;
        }
        if (Controls.Cancel) { Close(); return; }
        if (Controls.NavY != 0) row = (row + Controls.NavY + Rows) % Rows;
        if (row >= BindRows) col = 0;
        if (Controls.NavX != 0)
        {
            if (row < BindRows) col = Mathf.Clamp(col + Controls.NavX, 0, PadSettings.Slots - 1);
            else Adjust(row, Controls.NavX);
        }
        if (Controls.Confirm)
        {
            if (row < BindRows) StartRebind(row, col);
            else Activate(row);
        }
        if (Controls.Clear && row < BindRows)
        {
            Controls.S.Set((Act)row, col, PadButton.None);
            Controls.Save();
            Note(ActNames[row] + " SLOT CLEARED");
        }
    }

    // ---- drawing ------------------------------------------------------------
    Rect Slot(int r, int c) { return new Rect(300 + c * 150, 108 + r * 30, 140, 26); }
    Rect OptRect(int r) { return new Rect(300, 302 + (r - RMoveStick) * 26, 290, 24); }

    public void Draw()
    {
        float W = Ui.W;
        Ui.Box(new Rect(0, 0, W, Ui.H), new Color(.12f, .09f, .35f, .97f));
        Ui.Frame(new Rect(16, 16, W - 32, Ui.H - 32), Ui.LBlue, 4);
        Ui.TextC("CONTROLLER SETUP", 24, 34, Ui.White);

        // connection status
        string status;
        Color sc;
        if (!Controls.InputSystemActive) { status = "INPUT SYSTEM NOT ACTIVE - SEE README (KEYBOARD ONLY)"; sc = Ui.Red; }
        else if (Controls.PadConnected) { status = "CONTROLLER: " + Controls.PadName.ToUpper(); sc = Ui.LGreen; }
        else { status = "NO CONTROLLER - CONNECT A GAMEPAD AND PRESS ANY BUTTON"; sc = ((int)(Time.unscaledTime * 2) % 2 == 0) ? Ui.Red : Ui.Yellow; }
        Ui.TextC(status, 62, 16, sc);

        var s = Controls.S;
        Ui.Text("ACTION", 40, 90, 15, Ui.Cyan);
        Ui.Text("PRIMARY", 300, 90, 15, Ui.Cyan);
        Ui.Text("SECONDARY", 450, 90, 15, Ui.Cyan);

        for (int r = 0; r < BindRows; r++)
        {
            bool sel = r == row;
            Ui.Text(ActNames[r], 40, 109 + r * 30, 19, sel ? Ui.Yellow : Ui.White);
            for (int c = 0; c < PadSettings.Slots; c++)
            {
                Rect rc = Slot(r, c);
                bool cur = sel && col == c;
                bool hov = Ui.Hover(rc);
                Ui.Box(rc, cur ? Ui.LBlue : hov ? new Color(.3f, .25f, .6f) : new Color(.2f, .16f, .5f));
                if (cur) Ui.Frame(rc, Ui.Yellow, 2);
                string t = Controls.Name(s.Get((Act)r, c));
                Color tc = Ui.White;
                if (rebinding && cur) { t = rbPhase == 0 ? "RELEASE..." : "PRESS BUTTON"; tc = ((int)(Time.unscaledTime * 4) % 2 == 0) ? Ui.Yellow : Ui.White; }
                Ui.Text(t, rc, 17, tc, TextAnchor.MiddleCenter);
                if (Ui.Click(rc)) { StartRebind(r, c); }
            }
        }

        // options
        DrawOpt(RMoveStick, "MOVE PLANE WITH", s.moveStick == 0 ? "LEFT STICK" : "RIGHT STICK");
        DrawOpt(RDead, "STICK DEAD ZONE", ((int)(s.deadzone * 100)) + "%");
        DrawOpt(RAltStick, "OTHER STICK = ALTITUDE", s.altOnOtherStick ? "ON" : "OFF");
        DrawOpt(RInvert, "INVERT ALTITUDE", s.invertAlt ? "ON" : "OFF");
        DrawOpt(RRumble, "VIBRATION", s.rumble ? "ON" : "OFF");
        DrawOpt(RTest, "TEST VIBRATION", "[ BUZZ ]");
        DrawOpt(RReset, "RESET TO DEFAULTS", "[ RESET ]");
        DrawOpt(RBack, "SAVE AND BACK", "[ BACK ]");
        // mouse: slider for the dead zone
        Rect dr = OptRect(RDead);
        Rect sl = new Rect(dr.x + 160, dr.y + 3, 120, 20);
        float v = GUI.HorizontalSlider(sl, s.deadzone, 0f, .6f);
        if (Mathf.Abs(v - s.deadzone) > .001f) { s.deadzone = Mathf.Round(v * 100f) / 100f; Controls.Save(); }

        DrawTestPanel();

        // footer
        if (noteT > 0) Ui.TextC(note, Ui.H - 78, 18, Ui.Yellow);
        Ui.TextC("UP/DOWN SELECT   LEFT/RIGHT CHANGE   A / ENTER REBIND   X / DEL CLEAR   B / ESC BACK", Ui.H - 54, 14, Ui.Cyan);
        Ui.TextC("WHEN REBINDING: PRESS THE NEW BUTTON ON YOUR CONTROLLER  (ESC CANCELS)", Ui.H - 36, 14, Ui.Grey);
    }

    void DrawOpt(int r, string label, string value)
    {
        Rect rc = OptRect(r);
        bool sel = row == r;
        Ui.Text(label, 40, rc.y + 1, 17, sel ? Ui.Yellow : Ui.White);
        if (r != RDead)
        {
            bool hov = Ui.Hover(rc);
            Ui.Box(rc, sel ? Ui.LBlue : hov ? new Color(.3f, .25f, .6f) : new Color(.2f, .16f, .5f));
            if (sel) Ui.Frame(rc, Ui.Yellow, 2);
            Ui.Text(value, rc, 16, Ui.White, TextAnchor.MiddleCenter);
            if (Ui.Click(rc)) { row = r; Activate(r); }
        }
        else
        {
            if (sel) Ui.Frame(new Rect(rc.x - 2, rc.y - 2, rc.width + 4, rc.height + 4), Ui.Yellow, 2);
            Ui.Text(value, new Rect(rc.x, rc.y, 70, rc.height), 17, Ui.White, TextAnchor.MiddleLeft);
        }
    }

    void DrawTestPanel()
    {
        float x0 = Ui.W - 330;
        Ui.Text("LIVE TEST", x0, 90, 15, Ui.Cyan);
        DrawStick(new Rect(x0, 112, 120, 120), Controls.StickL, "LEFT");
        DrawStick(new Rect(x0 + 160, 112, 120, 120), Controls.StickR, "RIGHT");
        // buttons
        PadButton[] list = { PadButton.A, PadButton.B, PadButton.X, PadButton.Y, PadButton.LB, PadButton.RB, PadButton.LT, PadButton.RT,
                             PadButton.Back, PadButton.Start, PadButton.L3, PadButton.R3, PadButton.DUp, PadButton.DDown, PadButton.DLeft, PadButton.DRight };
        for (int i = 0; i < list.Length; i++)
        {
            var rc = new Rect(x0 + (i % 4) * 76, 272 + (i / 4) * 34, 70, 28);
            bool on = Controls.PadHeld(list[i]);
            Ui.Box(rc, on ? Ui.Yellow : new Color(.2f, .16f, .5f));
            Ui.Text(Controls.Name((int)list[i]), rc, 14, on ? Ui.Black : Ui.White, TextAnchor.MiddleCenter, !on);
        }
        Ui.Text("PLANE MOVE", x0, 418, 15, Ui.Cyan);
        Ui.Text("X " + Controls.Move.x.ToString("0.00") + "  Y " + Controls.Move.y.ToString("0.00") + "  ALT " + Controls.Alt.ToString("0.00"), x0, 440, 16, Ui.White);
    }

    void DrawStick(Rect r, Vector2 v, string label)
    {
        Ui.Box(r, new Color(.2f, .16f, .5f));
        Ui.Frame(r, Ui.LBlue, 2);
        float dz = Controls.S.deadzone;
        float dzr = dz * r.width * .5f;
        var c = new Vector2(r.center.x, r.center.y);
        Ui.Frame(new Rect(c.x - dzr, c.y - dzr, dzr * 2, dzr * 2), Ui.Grey, 1);   // dead zone square (visual aid)
        Ui.Box(new Rect(c.x - 1, r.y + 4, 2, r.height - 8), new Color(1, 1, 1, .15f));
        Ui.Box(new Rect(r.x + 4, c.y - 1, r.width - 8, 2), new Color(1, 1, 1, .15f));
        var p = new Vector2(c.x + v.x * r.width * .5f * .9f, c.y - v.y * r.height * .5f * .9f);
        Ui.Box(new Rect(p.x - 6, p.y - 6, 12, 12), v.magnitude > dz ? Ui.Yellow : Ui.White);
        Ui.Text(label, new Rect(r.x, r.yMax + 2, r.width, 20), 14, Ui.Cyan, TextAnchor.UpperCenter);
    }
}
