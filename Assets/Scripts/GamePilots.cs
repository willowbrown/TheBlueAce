using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Pilot name sign-in, difficulty modes, mission stats and the pause window (part of Game).
/// Every player gives a name before flying; their stats are saved under that name on this PC.
/// </summary>
public partial class Game
{
    // ---- difficulty and stats ---------------------------------------------------------------
    int mode = 1;                                         // 0 easy, 1 normal, 2 hard
    ModeCfg M { get { return Pilots.Modes[mode]; } }
    readonly PilotStats mission = new PilotStats();       // the mission being flown
    readonly PilotStats nobody = new PilotStats();        // stand-in while nobody is signed in (never saved)
    bool missionLive;
    PilotStats Career { get { return Pilots.Cur ?? nobody; } }

    void RefreshHi() { hi = Career.best[mode]; }

    void ChangeMode(int dir)
    {
        int m = Mathf.Clamp(mode + dir, 0, 2);
        if (m == mode) return;
        mode = m;
        PlayerPrefs.SetInt("BlueAceMode", mode); PlayerPrefs.Save();
        RefreshHi();
        Sfx.Play("small", .5f);
    }

    /// <summary>Adds the finished mission to the pilot's career and saves it.</summary>
    void EndMission(bool win)
    {
        if (!missionLive) return;
        missionLive = false;
        if (win) mission.wins = 1;
        if (Pilots.Cur != null)
        {
            Pilots.Cur.Add(mission);
            if (shotsDir == null && uiShotsDir == null) Pilots.Save(Pilots.Cur);
        }
        mission.Clear();
    }

    void OnApplicationQuit() { if (state == St.Play) EndMission(false); }

    // ---- sign-in screen ----------------------------------------------------------------------
    int pSel, pTop;
    bool nameEntry;
    readonly List<char> nameBuf = new List<char>();
    int nameCur;
    float delT, pMsgT;
    int delIdx = -1;
    string pMsg = "";
    List<PilotStats> pCache = new List<PilotStats>();
    const string Letters = " ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789-";
    const int PilotRows = 6;
    const string TouchKeys = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789-";

    void RebuildPilotCache()
    {
        pCache = new List<PilotStats>();
        foreach (var n in Pilots.Names) pCache.Add(Pilots.Peek(n));
    }

    void OpenPilots()
    {
        state = St.Pilots;
        nameEntry = false; delIdx = -1; pMsg = ""; pMsgT = 0;
        RebuildPilotCache();
        pSel = Pilots.Cur != null ? Mathf.Max(0, Pilots.Names.IndexOf(Pilots.Cur.name)) : Pilots.Names.Count;   // last row = new pilot
        pTop = 0; ScrollToSel();
        if (Pilots.Names.Count == 0) BeginName();
    }

    void BeginName() { nameEntry = true; nameBuf.Clear(); nameCur = 0; pMsg = ""; pMsgT = 0; }

    void ScrollToSel()
    {
        if (pSel < pTop) pTop = pSel;
        if (pSel >= pTop + PilotRows) pTop = pSel - PilotRows + 1;
        pTop = Mathf.Max(0, pTop);
    }

    void SignedIn()
    {
        RefreshHi();
        state = St.Title;
    }

    void TickPilots(float dt)
    {
        if (pMsgT > 0) pMsgT -= dt;
        if (delT > 0) { delT -= dt; if (delT <= 0) delIdx = -1; }

        if (nameEntry)
        {
            if (TouchUi.Enabled)                          // on-screen keyboard
            {
                foreach (char kc in TouchKeys)
                    if (TouchUi.Tapped("k" + kc) && nameBuf.Count < Pilots.MaxName) { nameBuf.Add(kc); nameCur = nameBuf.Count - 1; }
                if (TouchUi.Tapped("kspace") && nameBuf.Count < Pilots.MaxName) { nameBuf.Add(' '); nameCur = nameBuf.Count - 1; }
            }
            foreach (char ch in Controls.Typed)
            {
                char u = char.ToUpperInvariant(ch);
                bool ok = (u >= 'A' && u <= 'Z') || (u >= '0' && u <= '9') || u == ' ' || u == '-' || u == '_';
                if (ok && nameBuf.Count < Pilots.MaxName) { nameBuf.Add(u); nameCur = nameBuf.Count - 1; }
            }
            if (Controls.NavY != 0)                       // arcade style: up / down change the letter under the cursor
            {
                if (nameBuf.Count == 0) { nameBuf.Add('A'); nameCur = 0; }
                else
                {
                    int i = Mathf.Max(0, Letters.IndexOf(nameBuf[nameCur]));
                    i = ((i - Controls.NavY) % Letters.Length + Letters.Length) % Letters.Length;
                    nameBuf[nameCur] = Letters[i];
                }
            }
            if (Controls.NavX < 0) nameCur = Mathf.Max(0, nameCur - 1);
            else if (Controls.NavX > 0)
            {
                if (nameBuf.Count == 0) { nameBuf.Add('A'); nameCur = 0; }
                else if (nameCur < nameBuf.Count - 1) nameCur++;
                else if (nameBuf.Count < Pilots.MaxName) { nameBuf.Add('A'); nameCur++; }
            }
            if (Controls.Clear && nameBuf.Count > 0)
            {
                nameBuf.RemoveAt(Mathf.Min(nameCur, nameBuf.Count - 1));
                nameCur = Mathf.Clamp(nameCur, 0, Mathf.Max(0, nameBuf.Count - 1));
            }
            if (Controls.Cancel)
            {
                if (Pilots.Names.Count == 0) state = St.Title; else nameEntry = false;
            }
            else if (Controls.AcceptPressed)
            {
                string n = new string(nameBuf.ToArray()).Trim();
                if (n.Length == 0) { pMsg = "TYPE A NAME FIRST"; pMsgT = 2f; }
                else if (Pilots.SignIn(n)) { SignedIn(); }
                else { pMsg = "TOO MANY PILOTS - DELETE ONE FIRST"; pMsgT = 3f; }
            }
            return;
        }

        int rows = Pilots.Names.Count + 1;
        bool rowTap = false;
        for (int r = pTop; r < Mathf.Min(rows, pTop + PilotRows); r++)
            if (TouchUi.Tapped("row" + r)) { pSel = r; delIdx = -1; rowTap = true; }
        if (Controls.NavY != 0) { pSel = Mathf.Clamp(pSel + Controls.NavY, 0, rows - 1); delIdx = -1; ScrollToSel(); }
        if (Controls.Cancel) { state = St.Title; return; }
        if (Controls.Confirm || rowTap)
        {
            if (pSel < Pilots.Names.Count) { Pilots.SignIn(Pilots.Names[pSel]); SignedIn(); }
            else BeginName();
        }
        else if (Controls.Clear && pSel < Pilots.Names.Count)
        {
            if (delIdx == pSel && delT > 0)
            {
                Pilots.Delete(Pilots.Names[pSel]);
                RebuildPilotCache(); RefreshHi();
                delIdx = -1; pSel = Mathf.Clamp(pSel, 0, Pilots.Names.Count); ScrollToSel();
                pMsg = "PILOT DELETED"; pMsgT = 2f;
                if (Pilots.Names.Count == 0) BeginName();
            }
            else { delIdx = pSel; delT = 3f; pMsg = (TouchUi.Enabled ? "TAP DELETE AGAIN TO REMOVE " : "PRESS DELETE / X AGAIN TO REMOVE ") + Pilots.Names[pSel]; pMsgT = 3f; }
        }
    }

    void DrawPilots(float hy)
    {
        float W = Ui.W;
        Ui.Box(new Rect(0, 24, W, hy - 40), new Color(.21f, .16f, .47f, .85f));
        Ui.TextC("PILOT SIGN-IN", 36, 54, Ui.White);
        Ui.Box(new Rect(W * .5f - 300, 106, 600, 3), Ui.LBlue);

        if (nameEntry)
        {
            Ui.TextC("WHAT SHOULD WE CALL YOU, PILOT?", 134, 24, Ui.Cyan);
            var box = new Rect(W * .5f - 250, 184, 500, 84);
            Ui.Box(box, new Color(0, 0, 0, .55f)); Ui.Frame(box, Ui.LBlue, 3);
            bool blink = ((int)(T * 3)) % 2 == 0;
            // draw the name letter by letter so the cursor can sit under any of them
            float cw = 40f, x0 = W * .5f - nameBuf.Count * cw * .5f;
            for (int i = 0; i < nameBuf.Count; i++)
                Ui.Text(nameBuf[i].ToString(), new Rect(x0 + i * cw, 196, cw, 60), 54, Ui.Yellow, TextAnchor.UpperCenter);
            int ci = Mathf.Clamp(nameCur, 0, Mathf.Max(0, nameBuf.Count - 1));
            float cx = nameBuf.Count == 0 ? W * .5f - cw * .5f : x0 + ci * cw;
            if (blink || nameBuf.Count == 0) Ui.Box(new Rect(cx + 2, 252, cw - 4, 5), Ui.White);
            Ui.TextC(nameBuf.Count + " / " + Pilots.MaxName, 276, 16, Ui.Cyan);
            if (TouchUi.Enabled)
            {
                const float pitch = 58f, kw = 54f, kh = 44f;
                float kx0 = W * .5f - 13 * pitch * .5f + 2;
                for (int i = 0; i < TouchKeys.Length; i++)
                {
                    int row = i / 13, col = i % 13;
                    TouchUi.Button("k" + TouchKeys[i], new Rect(kx0 + col * pitch, 296 + row * 50, kw, kh), TouchKeys[i].ToString(), Ui.LBlue, 24);
                }
                TouchUi.Button("kspace", new Rect(kx0 + 11 * pitch, 396, kw * 2 + 4, kh), "SPACE", Ui.LBlue, 16);
                TouchUi.Button("del", new Rect(kx0, 450, 170, 50), "DELETE", Ui.Red, 20);
                TouchUi.Button("back", new Rect(kx0 + 190, 450, 170, 50), "BACK", Ui.Cyan, 20);
                TouchUi.Button("ok", new Rect(kx0 + 400, 450, 354, 50), "OK", Ui.LGreen, 24);
            }
            else
            {
            Ui.TextC("KEYBOARD:  TYPE YOUR NAME      ENTER  OK      BACKSPACE  DELETE", 330, 17, Ui.White);
            Ui.TextC("CONTROLLER:  UP / DOWN  CHANGE LETTER      RIGHT  NEXT LETTER", 360, 17, Ui.LGreen);
            Ui.TextC("X  DELETE LETTER      A  OK", 388, 17, Ui.LGreen);
            Ui.TextC(Pilots.Names.Count == 0 ? "ESC / B : BACK TO TITLE" : "ESC / B : BACK TO THE PILOT LIST", 430, 17, Ui.Cyan);
            }
        }
        else
        {
            Ui.TextC("WHO IS FLYING?", 124, 26, Ui.Cyan);
            int rows = Pilots.Names.Count + 1;
            for (int r = pTop; r < Mathf.Min(rows, pTop + PilotRows); r++)
            {
                float y = 168 + (r - pTop) * 46;
                bool sel = r == pSel;
                TouchUi.Reg("row" + r, new Rect(W * .5f - 330, y - 4, 660, 42));
                if (sel) { Ui.Box(new Rect(W * .5f - 330, y - 4, 660, 42), new Color(.42f, .37f, .71f, .6f)); Ui.Frame(new Rect(W * .5f - 330, y - 4, 660, 42), Ui.White, 2); }
                if (r < Pilots.Names.Count)
                {
                    var ps = r < pCache.Count ? pCache[r] : null;
                    bool cur = Pilots.Cur != null && Pilots.Cur.name == Pilots.Names[r];
                    Ui.Text((sel ? "> " : "  ") + Pilots.Names[r], new Rect(W * .5f - 316, y, 330, 34), 28, cur ? Ui.Yellow : Ui.White);
                    if (ps != null)
                        Ui.Text("BEST " + ps.best[mode].ToString("000000") + "   GAMES " + ps.games, new Rect(W * .5f + 20, y + 6, 300, 30), 18, Ui.LGreen, TextAnchor.UpperRight);
                }
                else Ui.Text((sel ? "> " : "  ") + "+ NEW PILOT", new Rect(W * .5f - 316, y, 500, 34), 28, Ui.Cyan);
            }
            if (rows > PilotRows) Ui.TextC((pTop > 0 ? "^  " : "   ") + (pTop + PilotRows < rows ? "v" : " "), 168 + PilotRows * 46 - 4, 16, Ui.Grey);
            if (TouchUi.Enabled)
            {
                TouchUi.Button("back", new Rect(W * .5f - 330, 470, 200, 56), "BACK", Ui.Cyan, 22);
                if (Pilots.Names.Count > 0 && pSel < Pilots.Names.Count) TouchUi.Button("del", new Rect(W * .5f + 130, 470, 200, 56), "DELETE", Ui.Red, 22);
                Ui.TextC("TAP A PILOT TO FLY", 436, 20, Ui.White);
            }
            else
            {
            Ui.TextC("UP / DOWN  CHOOSE      ENTER / A  SELECT", 460, 17, Ui.White);
            Ui.TextC("DELETE / X  REMOVE A PILOT      ESC / B  BACK", 486, 17, Ui.LGreen);
            Ui.TextC("BEST SCORES SHOWN FOR " + M.name + " MODE", 508, 15, M.col);
            }
        }
        if (pMsgT > 0 && pMsg.Length > 0) Ui.TextC(pMsg, 96 - 0, 18, Ui.Yellow);
    }

    // ---- pause window with the pilot's stats ----------------------------------------------------
    void DrawPause(float hy)
    {
        float W = Ui.W;
        Ui.Box(new Rect(0, 0, W, hy), new Color(0, 0, 0, .74f));
        Ui.TextC("PAUSED", 14, 56, Ui.White);
        string who = Pilots.Cur != null ? Pilots.Cur.name : "---";
        Ui.TextC("PILOT  " + who + "      MODE  " + M.name, 84, 24, M.col);

        PilotStats c = Career, m = mission;
        int planes = c.planes + m.planes, ground = c.ground + m.ground, shots = c.shots + m.shots, hits = c.hits + m.hits;
        float pw = 392, py = 128, ph = 296, lx = W * .5f - pw - 10, rx = W * .5f + 10;
        DrawPanel(lx, py, pw, ph, "THIS MISSION", new[]
        {
            "SCORE", score.ToString("000000"),
            "ENEMY PLANES", m.planes.ToString(),
            "GROUND TARGETS", m.ground.ToString(),
            "SHOTS FIRED", m.shots.ToString(),
            "ACCURACY", (m.shots > 0 ? Mathf.RoundToInt(m.hits * 100f / m.shots) : 0) + "%",
            "BOMBS DROPPED", m.bombs.ToString(),
            "LANDINGS", m.landings.ToString(),
            "FLIGHT TIME", PilotStats.Time(m.seconds),
            "PLANES LEFT", Mathf.Max(0, lives).ToString(),
        });
        DrawPanel(rx, py, pw, ph, "CAREER  " + who, new[]
        {
            "MISSIONS FLOWN", (c.games + m.games).ToString(),
            "MISSIONS WON", (c.wins).ToString(),
            "BEST SCORE (" + M.name + ")", Mathf.Max(c.best[mode], score).ToString("000000"),
            "ENEMY PLANES", planes.ToString(),
            "GROUND TARGETS", ground.ToString(),
            "ACCURACY", (shots > 0 ? Mathf.RoundToInt(hits * 100f / shots) : 0) + "%",
            "BOMBS DROPPED", (c.bombs + m.bombs).ToString(),
            "LANDINGS / CRASHES", (c.landings + m.landings) + " / " + (c.crashes + m.crashes),
            "FLIGHT TIME", PilotStats.Time(c.seconds + m.seconds),
        });
        if (((int)(T * 2)) % 2 == 0) Ui.TextC(TouchUi.Enabled ? "TAP TO RESUME" : "PRESS START / P TO RESUME", 440, 22, Ui.Yellow);
        if (!TouchUi.Enabled) Ui.TextC("Y / C : CONTROLLER SETUP", 474, 18, Ui.Cyan);
    }

    void DrawPanel(float x, float y, float w, float h, string title, string[] kv)
    {
        Ui.Box(new Rect(x, y, w, h), new Color(.21f, .16f, .47f, .8f));
        Ui.Frame(new Rect(x, y, w, h), Ui.LBlue, 2);
        Ui.Text(title, new Rect(x + 16, y + 8, w - 32, 28), 20, Ui.Yellow);
        Ui.Box(new Rect(x + 16, y + 38, w - 32, 2), Ui.LBlue);
        for (int i = 0; i * 2 + 1 < kv.Length; i++)
        {
            float ry = y + 48 + i * 27;
            Ui.Text(kv[i * 2], new Rect(x + 16, ry, w * .62f, 24), 17, Ui.White);
            Ui.Text(kv[i * 2 + 1], new Rect(x + w * .5f, ry, w * .5f - 16, 24), 17, Ui.LGreen, TextAnchor.UpperRight);
        }
    }

    // ---- screenshot helper for the menus: TheBlueAce.exe -blueUi <folder> (shows made-up stats, saves nothing) ---------
    string uiShotsDir;
    float uiT;
    int uiStep;

    void UiShots(float dt)
    {
        uiT += dt;
        if (uiStep == 0 && uiT > 1.2f)
        {
            uiStep = 1;
            Pilots.Names.Clear(); foreach (var n in new[] { "WIL", "ACE", "RED BARON", "SNOOPY" }) Pilots.Names.Add(n);
            Pilots.Cur = new PilotStats { name = "WIL", games = 12, wins = 2, planes = 148, ground = 392, shots = 9000, hits = 3100, bombs = 640, landings = 44, crashes = 19, seconds = 5400, best = new[] { 12000, 34500, 61000 } };
            RefreshHi();
            UiSnap("ui_title");
        }
        else if (uiStep == 1 && uiT > 2.6f)
        {
            uiStep = 2; OpenPilots();
            pCache = new List<PilotStats>();
            int k = 0; foreach (var n in Pilots.Names) { pCache.Add(new PilotStats { name = n, games = 12 - 3 * k, best = new[] { 9000 + k * 800, 34500 - k * 4000, 61000 - k * 9000 } }); k++; }
            pSel = 1;
        }
        else if (uiStep == 2 && uiT > 3.6f) { uiStep = 3; UiSnap("ui_pilots"); }
        else if (uiStep == 3 && uiT > 4.4f)
        {
            uiStep = 4; BeginName(); foreach (char ch in "BARON") nameBuf.Add(ch); nameCur = nameBuf.Count - 1;
        }
        else if (uiStep == 4 && uiT > 5.4f) { uiStep = 5; UiSnap("ui_name"); }
        else if (uiStep == 5 && uiT > 6.2f)
        {
            uiStep = 6; nameEntry = false; state = St.Title; StartGame();
            mission.games = 1; mission.shots = 420; mission.hits = 131; mission.planes = 6; mission.ground = 14; mission.bombs = 22; mission.landings = 1; mission.seconds = 95;
            score = 4300; mode = 2; RefreshHi(); paused = true;
        }
        else if (uiStep == 6 && uiT > 7.6f) { uiStep = 7; UiSnap("ui_pause"); }
        else if (uiStep == 7 && uiT > 9f) Application.Quit();
    }

    void UiSnap(string name)
    {
        System.IO.Directory.CreateDirectory(uiShotsDir);
        ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(uiShotsDir, name + ".png"));
    }
}

#if ENABLE_INPUT_SYSTEM
/// <summary>
/// Test mode: TheBlueAce.exe -blueFlow1 &lt;folder&gt; then -blueFlow2 &lt;folder&gt;. Feeds key and text events into the game's own input
/// system (nothing outside the game is touched) to sign in as a new pilot, fly, pause and quit; the second run checks the
/// saved stats and then removes the test pilot again.
/// </summary>
public partial class Game
{
    string flowDir; int flowRun, flowStep; float flowT, flowRel; UnityEngine.InputSystem.Key flowKey;

    void FlowInit(string dir, int run)
    {
        flowDir = dir; flowRun = run; Application.runInBackground = true;
        UnityEngine.InputSystem.InputSystem.settings.backgroundBehavior = UnityEngine.InputSystem.InputSettings.BackgroundBehavior.IgnoreFocus;
    }

    void Tap(UnityEngine.InputSystem.Key k)
    {
        var kb = UnityEngine.InputSystem.Keyboard.current;
        UnityEngine.InputSystem.InputSystem.QueueStateEvent(kb, new UnityEngine.InputSystem.LowLevel.KeyboardState(k));
        flowKey = k; flowRel = .12f;
    }

    void Typed(string s)
    {
        var kb = UnityEngine.InputSystem.Keyboard.current;
        foreach (char ch in s) UnityEngine.InputSystem.InputSystem.QueueTextEvent(kb, ch);
    }

    void FlowSnap(string n)
    {
        System.IO.Directory.CreateDirectory(flowDir);
        ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(flowDir, n + ".png"));
    }

    void FlowTick(float dt)
    {
        flowT += dt;
        if (flowRel > 0)
        {
            flowRel -= dt;
            if (flowRel <= 0) UnityEngine.InputSystem.InputSystem.QueueStateEvent(UnityEngine.InputSystem.Keyboard.current, new UnityEngine.InputSystem.LowLevel.KeyboardState());
        }
        
        if (flowRun == 1)
        {
            if (flowStep == 0 && flowT > 1.5f) { flowStep = 1; FlowSnap("f1_title_nobody"); }
            else if (flowStep == 1 && flowT > 2.2f) { flowStep = 2; Tap(UnityEngine.InputSystem.Key.Space); }
            else if (flowStep == 2 && flowT > 3.4f) { flowStep = 3; Debug.Log("FLOW state after Space with no pilot: " + state); Typed("tester"); }
            else if (flowStep == 3 && flowT > 4.6f) { flowStep = 4; FlowSnap("f2_name_typed"); Tap(UnityEngine.InputSystem.Key.Enter); }
            else if (flowStep == 4 && flowT > 6f) { flowStep = 5; Debug.Log("FLOW state after Enter: " + state + " pilot=" + (Pilots.Cur != null ? Pilots.Cur.name : "none")); FlowSnap("f3_title_signed_in"); Tap(UnityEngine.InputSystem.Key.RightArrow); }
            else if (flowStep == 5 && flowT > 7.2f) { flowStep = 6; Debug.Log("FLOW mode after Right: " + M.name); Tap(UnityEngine.InputSystem.Key.Space); }
            else if (flowStep == 6 && flowT > 10f) { flowStep = 7; Debug.Log("FLOW state after Space: " + state + " lives=" + lives); Tap(UnityEngine.InputSystem.Key.P); }
            else if (flowStep == 7 && flowT > 11.5f) { flowStep = 8; Debug.Log("FLOW paused=" + paused + " mission.seconds=" + mission.seconds.ToString("0.0")); FlowSnap("f4_pause"); }
            else if (flowStep == 8 && flowT > 12.5f) { flowStep = 9; Application.Quit(); }
        }
        else if (flowRun == 3) FlowFull();
        else if (flowRun == 4) FlowTouchTick();
        else if (flowRun == 2)
        {
            if (flowStep == 0 && flowT > 1.5f) { flowStep = 1; Debug.Log("FLOW2 pilot=" + (Pilots.Cur != null ? Pilots.Cur.name : "none") + " games=" + (Pilots.Cur != null ? Pilots.Cur.games : -1) + " mode=" + M.name); FlowSnap("f5_title_after_restart"); Tap(UnityEngine.InputSystem.Key.Space); }
            else if (flowStep == 1 && flowT > 5f) { flowStep = 2; Tap(UnityEngine.InputSystem.Key.P); }
            else if (flowStep == 2 && flowT > 6.5f) { flowStep = 3; Debug.Log("FLOW2 state=" + state + " paused=" + paused); FlowSnap("f6_pause_career"); }
            else if (flowStep == 3 && flowT > 7.5f)
            {
                flowStep = 4;
                if (Pilots.Cur != null) Pilots.Delete(Pilots.Cur.name);      // remove the test pilot again
                PlayerPrefs.DeleteKey("BlueAceMode"); PlayerPrefs.Save();
                Debug.Log("FLOW2 cleaned up, pilots left: " + Pilots.Names.Count);
                Application.Quit();
            }
        }
    }
}
#endif

/// <summary>Full screen: F11 or Alt+Enter toggles; the choice is remembered.</summary>
public partial class Game
{
    int winW = 1280, winH = 800;

    void ApplyFullScreenAtStart()
    {
        foreach (var a in System.Environment.GetCommandLineArgs()) if (a == "-screen-fullscreen" || a == "-screen-width") return;   // test runs choose their own size
        if (PlayerPrefs.GetInt("BlueAceFull", 0) == 1) SetFull(true, false);
    }

    void SetFull(bool on, bool save)
    {
        if (on)
        {
            if (!Screen.fullScreen) { winW = Screen.width; winH = Screen.height; }
            var r = Screen.currentResolution;
            Screen.SetResolution(r.width, r.height, FullScreenMode.FullScreenWindow);
        }
        else Screen.SetResolution(winW, winH, FullScreenMode.Windowed);
        if (save) { PlayerPrefs.SetInt("BlueAceFull", on ? 1 : 0); PlayerPrefs.Save(); }
    }

    void FullScreenKeys()
    {
        bool hit = false;
#if ENABLE_INPUT_SYSTEM
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb != null) hit = kb.f11Key.wasPressedThisFrame || (kb.enterKey.wasPressedThisFrame && kb.altKey.isPressed);
#else
        hit = Input.GetKeyDown(KeyCode.F11) || (Input.GetKeyDown(KeyCode.Return) && Input.GetKey(KeyCode.LeftAlt));
#endif
        if (hit) SetFull(!Screen.fullScreen, true);
    }
}

#if ENABLE_INPUT_SYSTEM
public partial class Game
{
    void FlowFull()
    {
        if (flowStep == 0 && flowT > 2f) { flowStep = 1; Debug.Log("FLOW3 start fullScreen=" + Screen.fullScreen + " " + Screen.width + "x" + Screen.height); Tap(UnityEngine.InputSystem.Key.F11); }
        else if (flowStep == 1 && flowT > 4f) { flowStep = 2; Debug.Log("FLOW3 after F11 fullScreen=" + Screen.fullScreen + " " + Screen.width + "x" + Screen.height); FlowSnap("g1_full"); Tap(UnityEngine.InputSystem.Key.F11); }
        else if (flowStep == 2 && flowT > 6f) { flowStep = 3; Debug.Log("FLOW3 after 2nd F11 fullScreen=" + Screen.fullScreen + " " + Screen.width + "x" + Screen.height); PlayerPrefs.DeleteKey("BlueAceFull"); Application.Quit(); }
    }
}
#endif

#if ENABLE_INPUT_SYSTEM
/// <summary>Test mode -blueFlow4: a simulated touch screen is added to the game's own input system and tapped through the menus.</summary>
public partial class Game
{
    UnityEngine.InputSystem.Touchscreen fakeTs; int fakeId = 100;
    readonly List<KeyValuePair<float, System.Action>> script = new List<KeyValuePair<float, System.Action>>();
    int scriptI;

    Vector2 Px(float ux, float uy) { float s = Screen.height / Ui.H; return new Vector2(ux * s, Screen.height - uy * s); }

    void TsEvent(int id, Vector2 uiPos, UnityEngine.InputSystem.TouchPhase ph)
    {
        var st = new UnityEngine.InputSystem.LowLevel.TouchState
        {
            touchId = id, phase = ph, position = Px(uiPos.x, uiPos.y),
            pressure = ph == UnityEngine.InputSystem.TouchPhase.Ended ? 0f : 1f
        };
        UnityEngine.InputSystem.InputSystem.QueueStateEvent(fakeTs, st);
    }
    void Finger(int id, float x, float y, UnityEngine.InputSystem.TouchPhase ph) { TsEvent(id, new Vector2(x, y), ph); }
    void TapAt(float x, float y)
    {
        int id = fakeId++;
        Finger(id, x, y, UnityEngine.InputSystem.TouchPhase.Began);
        pendingUp.Add(new KeyValuePair<float, System.Action>(flowT + .15f, () => Finger(id, x, y, UnityEngine.InputSystem.TouchPhase.Ended)));
    }
    readonly List<KeyValuePair<float, System.Action>> pendingUp = new List<KeyValuePair<float, System.Action>>();

    Vector2 KeyCenter(char c)
    {
        int i = TouchKeys.IndexOf(c); float kx0 = Ui.W * .5f - 13 * 58f * .5f + 2;
        return new Vector2(kx0 + (i % 13) * 58f + 27, 296 + (i / 13) * 50 + 22);
    }

    void FlowTouchInit()
    {
        TouchUi.Force = true; TouchUi.Enabled = true;
        fakeTs = UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Touchscreen>();
        float t = 1.5f; var s = script;
        void At(float dt, System.Action a) { t += dt; s.Add(new KeyValuePair<float, System.Action>(t, a)); }
        float W() { return Ui.W; }
        At(0, () => FlowSnap("t1_title_touch"));
        At(.8f, () => TapAt(W() * .5f, 480));                                         // tap anywhere: enter your name
        At(1.2f, () => { Debug.Log("FLOW4 state=" + state + " nameEntry=" + nameEntry); FlowSnap("t2_keyboard"); });
        foreach (char c in "ACE") { char cc = c; At(.4f, () => { var p = KeyCenter(cc); TapAt(p.x, p.y); }); }
        At(.6f, () => { Debug.Log("FLOW4 name so far=" + new string(nameBuf.ToArray())); FlowSnap("t3_typed"); });
        At(.2f, () => TapAt(W() * .5f - 13 * 58f * .5f + 2 + 400 + 170, 475));         // OK
        At(.8f, () => { Debug.Log("FLOW4 after OK state=" + state + " pilot=" + (Pilots.Cur != null ? Pilots.Cur.name : "none")); });
        At(.2f, () => TapAt(W() * .5f + 200, 435));                                    // mode right
        At(.6f, () => { Debug.Log("FLOW4 mode=" + M.name); FlowSnap("t4_title_signed_in"); });
        At(.2f, () => TapAt(W() * .5f, 482));                                          // play
        At(2.5f, () => Debug.Log("FLOW4 state=" + state));
        At(0, () => Finger(900, 180, 330, UnityEngine.InputSystem.TouchPhase.Began));  // stick down
        At(.2f, () => Finger(900, 180, 280, UnityEngine.InputSystem.TouchPhase.Moved));
        At(0, () => Finger(901, W() - 80, 480, UnityEngine.InputSystem.TouchPhase.Began));   // fire (near x of the fire button)
        At(.5f, () => { Debug.Log("FLOW4 Move=" + Controls.Move + " Fire=" + Controls.Fire + " ammo=" + Mathf.FloorToInt(ammo)); FlowSnap("t5_flying"); });
        At(.1f, () => { Finger(900, 180, 280, UnityEngine.InputSystem.TouchPhase.Ended); Finger(901, W() - 80, 480, UnityEngine.InputSystem.TouchPhase.Ended); });
        At(.4f, () => TapAt(W() - 45, 33));                                            // pause button
        At(.6f, () => { Debug.Log("FLOW4 paused=" + paused); FlowSnap("t6_pause"); });
        At(.2f, () => TapAt(W() * .5f, 300));                                          // tap resumes
        At(.6f, () => Debug.Log("FLOW4 paused after tap=" + paused));
        At(.2f, () => { if (Pilots.Cur != null) Pilots.Delete(Pilots.Cur.name); PlayerPrefs.DeleteKey("BlueAceMode"); PlayerPrefs.Save(); Debug.Log("FLOW4 cleaned, pilots=" + Pilots.Names.Count); Application.Quit(); });
    }

    void FlowTouchTick()
    {
        for (int i = pendingUp.Count - 1; i >= 0; i--) if (flowT >= pendingUp[i].Key) { pendingUp[i].Value(); pendingUp.RemoveAt(i); }
        while (scriptI < script.Count && flowT >= script[scriptI].Key) { script[scriptI].Value(); scriptI++; }
    }
}
#endif
