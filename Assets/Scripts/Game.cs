using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// THE BLUE ACE - the whole game. Created automatically by Bootstrap when you press Play.
///
/// Coordinates: ground position is (l, f) = (x, z) in tile units, altitude is world Y.
/// A true 3D perspective chase camera follows the plane. The stick moves the plane left/right and
/// forward/back along the scrolling world; climb and dive change altitude.
/// </summary>
public partial class Game : MonoBehaviour
{
    enum St { Title, Play, Over, Pilots }


    // ---- entity types ----------------------------------------------------------
    class Enemy { public float l, f, alt, vf, cd; public bool dead; public GameObject go, sh; }
    class Bul { public float l, f, alt, df, life; public GameObject go; }
    class EBul { public float l, f, alt, dl, df, dz, life; public bool flak; public GameObject go; }
    class BombE { public float l, f, alt, vz, df; public bool dead; public GameObject go, sh; }
    class Expl { public float l, f, alt, t, d, r, life; public GameObject go; public Light light; public List<Part> parts = new List<Part>(); }
    class Pop { public float l, f, alt, t; public string s; }
    class Obj { public ObjDef d; public GameObject go; public bool alive = true; public float cd; public Transform turret; }
    class TChunk { public GameObject go; public Texture2D tex; public Material mat; }

    St state = St.Title;
    bool paused;
    float T, overT;
    float cf = World.F0;
    Camera cam;
    Light sun;
    Blimp blimp;
    readonly ControllerSetup setup = new ControllerSetup();

    // player
    Models.PlaneModel plane;
    GameObject pShadow;
    float pd = 6, alt, pl, pf, camX, camAlt, bankS, pitchS, yawS;
    bool alive = true, landed = true;
    float inv, deadT, cdG, cdB;
    int lives = 3, score, hi, nextLife = 5000;
    const int MaxAmmo = 3000, MaxBombs = 200;
    float fuel = 100, hp = 100, ammo = MaxAmmo, bombsLeft = MaxBombs;
    bool ready, ammoWarned, bombsWarned, won, townWarned;
    float diff = 1, sc = 2.8f;
    int stage = 1, lastStage = 1;
    float spawnT = 5, msgT;
    string msgS = "";
    bool lowFuelWarned;

    readonly List<Enemy> enemies = new List<Enemy>();
    readonly List<Bul> bullets = new List<Bul>();
    readonly List<EBul> ebul = new List<EBul>();
    readonly List<BombE> bombs = new List<BombE>();
    readonly List<Expl> expls = new List<Expl>();
    readonly List<Pop> pops = new List<Pop>();
    readonly List<Obj> ao = new List<Obj>();
    readonly Dictionary<int, List<Obj>> objChunks = new Dictionary<int, List<Obj>>();
    readonly Dictionary<long, TChunk> terrain = new Dictionary<long, TChunk>();

    static readonly Color Sky = new Color(.52f, .74f, .95f);

    // ------------------------------------------------------------------------------------
    void Awake()
    {
        Application.targetFrameRate = 60;
        QualitySettings.vSyncCount = 1;
        QualitySettings.shadowDistance = 80;
        Models.Init();
        Sfx.Init(gameObject);
        Controls.Load();
        Pilots.Load(); ApplyFullScreenAtStart();
        mode = Mathf.Clamp(PlayerPrefs.GetInt("BlueAceMode", 1), 0, 2);
        nobody.best[1] = PlayerPrefs.GetInt("BlueAceHi", 0);   // high score from older versions
        RefreshHi();

        foreach (var c in Camera.allCameras) c.enabled = false;
        foreach (var l in Resources.FindObjectsOfTypeAll<Light>())
            if (l.gameObject.scene.IsValid()) l.enabled = false;   // scene lights only, not assets

        var cg = new GameObject("Camera");
        cam = cg.AddComponent<Camera>();
        cg.AddComponent<AudioListener>();
        cg.tag = "MainCamera";
        cam.orthographic = false;                     // true 3D perspective chase camera
        cam.fieldOfView = 62f;
        cam.nearClipPlane = .2f;
        cam.farClipPlane = 220f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Sky;
        cam.rect = new Rect(0, .12f, 1, .88f);        // bottom 12% is the HUD
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = Sky;
        RenderSettings.fogStartDistance = 38f;
        RenderSettings.fogEndDistance = 82f;

        var lg = new GameObject("Sun");
        sun = lg.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.color = new Color(1f, .96f, .88f);
        sun.intensity = 1.15f;
        sun.shadows = LightShadows.Hard;
        lg.transform.rotation = Quaternion.Euler(52, -20, 0);
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(.55f, .58f, .66f);

        plane = Models.Plane(Models.Hex("#2A56C6"), Models.Hex("#3A78F0"), Models.Hex("#E8C23A"), false);
        pShadow = plane.shadow;
        blimp = new Blimp();
        ResetGame();
        state = St.Title;

        var args = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-blueShots") { shotsDir = args[i + 1]; Application.runInBackground = true; }
        foreach (var a in args) if (a == "-blueTown") townMode = true;
        for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-blueUi") { uiShotsDir = args[i + 1]; Application.runInBackground = true; }
#if ENABLE_INPUT_SYSTEM
        for (int i = 0; i < args.Length - 1; i++) { if (args[i] == "-blueFlow1") FlowInit(args[i + 1], 1); if (args[i] == "-blueFlow2") FlowInit(args[i + 1], 2); if (args[i] == "-blueFlow3") FlowInit(args[i + 1], 3); if (args[i] == "-blueFlow4") { FlowInit(args[i + 1], 4); FlowTouchInit(); } }
#endif
    }

    // ---- optional screenshot mode: TheBlueAce.exe -blueShots <folder> ---------------------------------
    // An autopilot flies the plane and saves PNGs of the title, gameplay and controller setup page, then quits.
    // It is only active when that command-line flag is given.
    string shotsDir;
    int shotPhase;
    float shotT;

    void Snap(string name)
    {
        System.IO.Directory.CreateDirectory(shotsDir);
        ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(shotsDir, name + ".png"));
    }

    void AutoShots(float dt)
    {
        shotT += dt;
        if (shotPhase == 0)
        {
            if (shotT > 2.5f) { Snap("title"); shotPhase = 1; shotT = 0; }
            return;
        }
        if (shotPhase == 1)
        {
            if (shotT > .5f) { StartGame(); shotPhase = 2; shotT = 0; }
            return;
        }
        if (townMode && shotPhase == 2)
        {
            // screenshot helper: approach the final runway, then land on it
            if (!townInit) { townInit = true; cf = World.EndSt - 75; pl = World.RwOf(World.EndSector).c; pd = 6; alt = 3.2f; landed = false; inv = 99; lives = 3; }
            fuel = 100; hp = 100;
            float c = World.RwOf(World.EndSector).c;
            Controls.Move = new Vector2(Mathf.Clamp((c - pl) * .5f, -1f, 1f), 0);
            bool final = pf > World.EndSt + 2;
            Controls.Alt = final ? -1f : (alt < 3.2f ? 1f : 0f);
            if (shotT > 5f && shotIdx == 0) { Snap("town1"); shotIdx++; }
            if (state == St.Over && won && shotIdx == 1) { shotIdx++; shotT = 0; shotPhase = 3; townSnapT = 1f; }
            if (shotT > 40f) Application.Quit();
            return;
        }
        if (townMode && shotPhase == 3)
        {
            if (shotT > townSnapT && shotIdx == 2) { Snap("town2"); shotIdx++; }
            if (shotT > 3f) Application.Quit();
            return;
        }
        if (shotPhase == 2)
        {
            // autopilot: take off, hold a low altitude, weave about, strafe and bomb
            lives = 3; hp = 100; fuel = 100;
            Enemy tgt = null;
            foreach (var e in enemies) if (!e.dead && e.f > pf + 1 && (tgt == null || e.f < tgt.f)) tgt = e;
            float wantAlt = tgt != null ? tgt.alt : 2.7f;
            Controls.Alt = shotT < 1.8f ? 1f : (alt < wantAlt - .15f ? 1f : (alt > wantAlt + .15f ? -1f : 0f));
            if (shotT >= 1.8f)
            {
                float mx = tgt != null ? Mathf.Clamp((tgt.l - pl) * .6f, -1f, 1f) : Mathf.Sin(shotT * .5f) * .4f;
                Controls.Move = new Vector2(mx, Mathf.Cos(shotT * .4f) * .2f);
                Controls.Fire = true;
                Controls.Bomb = ((int)(shotT * 1.3f)) % 2 == 0;
            }
            if (shotT > 9f && shotIdx == 0) { Snap("play1"); shotIdx++; }
            if (shotT > 17f && shotIdx == 1) { Snap("play2"); shotIdx++; }
            if (shotT > 27f && shotIdx == 2) { Snap("play3"); shotIdx++; }
            if (shotT > 36f && shotIdx == 3) { Snap("play4"); shotIdx++; AddExpl(pl + 1.5f, pf + 11f, 1.6f, 2.2f, .9f); boomT = shotT; Sfx.Play("boom"); }
            if (boomT > 0 && shotT > boomT + .3f && shotIdx == 4) { Snap("boom1"); shotIdx++; }
            if (boomT > 0 && shotT > boomT + .75f && shotIdx == 5) { Snap("boom2"); shotIdx++; }
            if (shotT > 39f) { setup.Show(); shotPhase = 3; shotT = 0; }
            return;
        }
        if (shotPhase == 3 && shotT > 1.5f) { Snap("setup"); shotPhase = 4; shotT = 0; return; }
        if (shotPhase == 4 && shotT > 2f) Application.Quit();
    }
    int shotIdx; float boomT, townSnapT; bool townMode, townInit;

    void OnApplicationFocus(bool f) { if (!f && state == St.Play && shotsDir == null) paused = true; }
    void OnDisable() { Controls.StopRumble(); Sfx.StopEngine(); }

    // ------------------------------------------------------------------------------------
    void ClearEntities()
    {
        foreach (var e in enemies) { Destroy(e.go); Destroy(e.sh); }
        foreach (var b in bullets) Destroy(b.go);
        foreach (var b in ebul) Destroy(b.go);
        foreach (var b in bombs) { Destroy(b.go); Destroy(b.sh); }
        foreach (var e in expls) KillExpl(e);
        enemies.Clear(); bullets.Clear(); ebul.Clear(); bombs.Clear(); expls.Clear(); pops.Clear();
    }

    void ResetGame()
    {
        ClearEntities();
        foreach (var kv in objChunks) foreach (var o in kv.Value) Destroy(o.go);
        objChunks.Clear();
        cf = World.F0;
        score = 0; lives = M.lives; mission.Clear(); fuel = 100; hp = 100; ammo = MaxAmmo; bombsLeft = MaxBombs; ready = true; won = false; townWarned = false; nextLife = 5000;
        spawnT = 5; lastStage = 1; stage = 1; diff = 1; sc = 2.8f;
        pl = 10; pd = 0; pf = cf;             // centre of the start runway
        alt = 0; landed = true; alive = true; inv = 0; deadT = 0; paused = false;
        camX = pl; camAlt = alt; bankS = pitchS = yawS = 0;
    }

    void StartGame()
    {
        ResetGame();
        mission.games = 1; missionLive = true;
        state = St.Play;
        Sfx.StartEngine();
        Say(TouchUi.Enabled ? "TAKE OFF!  STICK UP FOR SPEED, THEN CLIMB" : "TAKE OFF!  CLIMB WITH A OR RB", 4f);
    }

    void Say(string s, float t = 2.2f) { msgS = s; msgT = t; }

    // ------------------------------------------------------------------------------------
    void Update()
    {
        float dt = Mathf.Min(Time.unscaledDeltaTime, .05f);
        Controls.Poll(dt);
        if (shotsDir != null) AutoShots(dt);
        if (uiShotsDir != null) UiShots(dt);
#if ENABLE_INPUT_SYSTEM
        if (flowDir != null) FlowTick(dt);
#endif
        T += dt;
        FullScreenKeys();

        if (Controls.MutePressed)
        {
            Sfx.Muted = !Sfx.Muted;
            if (Sfx.Muted) Sfx.StopEngine(); else if (state == St.Play && alive) Sfx.StartEngine();
        }

        if (setup.Open)
        {
            setup.Tick(dt);
        }
        else
        {
            switch (state)
            {
                case St.Title:
                    cf += 2.4f * dt;
                    if (Controls.NavX != 0) ChangeMode(Controls.NavX);         // left / right: easy, normal, hard
                    if (TouchUi.Tapped("modeL")) ChangeMode(-1);
                    if (TouchUi.Tapped("modeR")) ChangeMode(1);
                    if (Controls.PilotPressed) OpenPilots();
                    else if (Controls.SetupPressed) setup.Show();
                    else if (Controls.StartPressed || Controls.PausePressed)
                    {
                        if (Pilots.Cur == null) OpenPilots();                   // everyone gives a name before flying
                        else StartGame();
                    }
                    break;
                case St.Pilots:
                    cf += 2.4f * dt;
                    TickPilots(dt);
                    break;
                case St.Over:
                    overT += dt;
                    if (!won) cf += 2.4f * dt;
                    if (overT > 1.5f && (Controls.StartPressed || Controls.PausePressed)) { state = St.Title; if (won) ResetGame(); }
                    break;
                case St.Play:
                    if (Controls.PausePressed) paused = !paused;
                    else if (paused && Controls.StartPressed) paused = false;
                    if (paused) { if (Controls.SetupPressed) setup.Show(); }
                    else Step(dt);
                    break;
            }
        }

        TouchUi.Mode = state == St.Play ? (paused ? TouchUi.Scene.Paused : TouchUi.Scene.Play) : TouchUi.Scene.Menu;
        EnsureWorld();
        UpdateAO();
        UpdateExplosions(dt);
        Sync();
    }

    // ------------------------------------------------------------------------------------
    //  game step (ported 1:1 from the original web version)
    // ------------------------------------------------------------------------------------
    void Step(float dt)
    {
        mission.seconds += dt;
        diff = Mathf.Min(1 + (cf - World.F0) / 900f, 4.5f);
        stage = (int)diff;
        sc = 2.8f + (diff - 1) * .3f;
        if (stage > lastStage) { lastStage = stage; Say("STAGE " + stage, 2.5f); }
        cf = Mathf.Min(cf + sc * dt * Mathf.Clamp((World.EndCf - cf) / 60f, .25f, 1f), World.EndCf);
        if (!townWarned && cf > World.EndSt - 90) { townWarned = true; Say("THE TOWN AHEAD - LAND ON THE RUNWAY!", 4f); }
        if (msgT > 0) msgT -= dt;
        UpdateAO();

        if (alive) UpdatePlayer(dt);
        else
        {
            deadT -= dt;
            if (deadT <= 0)
            {
                if (lives > 0) Respawn();
                else { state = St.Over; overT = 0; Sfx.StopEngine(); EndMission(false); }
            }
        }

        // player bullets
        for (int i = bullets.Count - 1; i >= 0; i--)
        {
            var b = bullets[i];
            b.f += b.df * dt; b.life -= dt;
            foreach (var e in enemies)
            {
                if (!e.dead && Mathf.Abs(b.l - e.l) < 1f && Mathf.Abs(b.f - e.f) < 1.5f && Mathf.Abs(b.alt - e.alt) < 1.0f)
                {
                    e.dead = true; b.life = 0; mission.hits++; mission.planes++;
                    AddExpl(e.l, e.f, e.alt, 1.5f, .7f); Sfx.Play("boom"); AddScore(200, e.l, e.f, e.alt);
                    break;
                }
            }
            if (b.life > 0)
            {
                foreach (var o in ao)
                {
                    if (!o.alive) continue;
                    float h = World.Height(o.d.t);
                    if (World.Points(o.d.t) > 0 && b.alt < h + .5f && Mathf.Abs(b.l - o.d.l) < .8f && Mathf.Abs(b.f - o.d.f) < .9f)
                    { b.life = 0; mission.hits++; KillObj(o); break; }
                }
            }
            if (b.life <= 0) { Destroy(b.go); bullets.RemoveAt(i); }
        }
        ReapEnemies();

        // bombs
        for (int i = bombs.Count - 1; i >= 0; i--)
        {
            var b = bombs[i];
            b.vz += 8.75f * dt; b.alt -= b.vz * dt; b.f += b.df * dt;
            if (b.alt <= 0)
            {
                bool water = World.TileAt(Mathf.RoundToInt(b.l), Mathf.RoundToInt(b.f)) == Tile.Water;
                AddExpl(b.l, b.f, 0, water ? .8f : 1.2f, .5f);
                Sfx.Play("small");
                foreach (var o in ao)
                    if (o.alive && World.Points(o.d.t) > 0 && Mathf.Sqrt((o.d.l - b.l) * (o.d.l - b.l) + (o.d.f - b.f) * (o.d.f - b.f)) < 1.7f) KillObj(o);
                Destroy(b.go); Destroy(b.sh); bombs.RemoveAt(i);
            }
        }

        // enemy planes
        spawnT -= dt;
        if (cf > World.EndSt - 20 && spawnT <= 0) spawnT = 5f;   // the sky is clear around the town
        if (spawnT <= 0)
        {
            spawnT = Mathf.Max(1.8f, 5.5f - diff * .9f) * (.7f + Random.value * .6f) * M.spawn;
            int n = diff > 2.2f && Random.value < .4f ? 2 : 1;
            for (int i = 0; i < n; i++)
            {
                float ealt = 1f + Random.value * 4.2f;
                float l = Mathf.Clamp(pl + (Random.value - .5f) * 30f, -22f, 22f) + i * 3.5f;
                float f = pf + 46f + i * 3f;
                var m = Models.Plane(Models.Hex("#9A6759"), Models.Hex("#68372B"), Models.Hex("#B8C76F"), true);
                enemies.Add(new Enemy { l = l, f = f, alt = ealt, vf = -(5 + diff * .4f) * M.speed, cd = 1 + Random.value * 1.5f, go = m.root, sh = m.shadow });
            }
        }
        foreach (var e in enemies)
        {
            e.f += e.vf * dt;
            float home = diff > 1.5f ? .55f : .25f;
            if (e.f > pf + 3) e.l += Mathf.Clamp((pl - e.l) * home, -1.6f, 1.6f) * dt;
            if (diff > 2) e.alt += Mathf.Clamp(alt - e.alt, -1f, 1f) * dt;
            e.cd -= dt;
            if (alive && e.cd <= 0 && e.f > pf + 2 && e.f - pf < 14 && Mathf.Abs(e.l - pl) < 2.8f)
            {
                e.cd = (1.2f + Random.value * 1.4f - diff * .1f) * M.efire;
                float t = (e.f - pf) / (11 + sc);
                ebul.Add(new EBul { l = e.l, f = e.f - .8f, alt = e.alt, dl = (pl - e.l) / t, df = -11, dz = (alt - e.alt) / t, life = t + .8f, go = Bullet(Models.Hex("#FF8888"), .17f) });
                Sfx.Play("gun", .85f);
            }
            if (alive && Mathf.Abs(e.l - pl) < 1.1f && Mathf.Abs(e.f - pf) < 1.3f && Mathf.Abs(e.alt - alt) < .9f)
            {
                e.dead = true; AddExpl(e.l, e.f, e.alt, 1.5f, .7f); Sfx.Play("boom"); Hurt(55);
            }
            if (e.f < pf - 14) e.dead = true;
        }
        ReapEnemies();

        // anti-aircraft guns
        if (alive)
        {
            foreach (var o in ao)
            {
                if (o.d.t != ObjType.AA || !o.alive) continue;
                float dx = o.d.f - pf;
                if (dx < -4 || dx > 30) continue;
                o.cd -= dt;
                float D = Mathf.Sqrt((pl - o.d.l) * (pl - o.d.l) + (pf - o.d.f) * (pf - o.d.f));
                if (o.cd <= 0 && D > 3 && D < 28)
                {
                    o.cd = (Mathf.Max(.9f, 2.4f - diff * .3f) + Random.value * 1.2f) * M.aa;
                    float sp = 8.5f, t = D / sp, tf = pf + sc * t;
                    ebul.Add(new EBul { l = o.d.l, f = o.d.f, alt = .6f, dl = (pl - o.d.l) / t, df = (tf - o.d.f) / t, dz = (alt - .6f) / t, life = t + .5f, flak = true, go = Bullet(Color.white, .3f) });
                    Sfx.Play("flak", .7f);
                }
            }
        }

        // enemy bullets
        for (int i = ebul.Count - 1; i >= 0; i--)
        {
            var b = ebul[i];
            b.l += b.dl * dt; b.f += b.df * dt; b.alt += b.dz * dt; b.life -= dt;
            if (alive && Mathf.Abs(b.l - pl) < .8f && Mathf.Abs(b.f - pf) < .9f && Mathf.Abs(b.alt - alt) < .75f) { b.life = 0; Hurt(b.flak ? 22 : 14); }
            if (b.life <= 0) { Destroy(b.go); ebul.RemoveAt(i); }
        }

        for (int i = pops.Count - 1; i >= 0; i--) { pops[i].t += dt; pops[i].alt += 1.7f * dt; if (pops[i].t > 1.1f) pops.RemoveAt(i); }
        Sfx.EnginePitch(.95f + alt * .04f + (landed ? 0 : .1f));
    }

    void UpdatePlayer(float dt)
    {
        inv = Mathf.Max(0, inv - dt); cdG -= dt; cdB -= dt;
        pl = Mathf.Clamp(pl + Controls.Move.x * 9f * dt, -24f, 24f);          // left / right
        pd = Mathf.Clamp(pd + Controls.Move.y * 6f * dt, 0f, 12f);            // speed up / fall back along the world
        if (fuel <= 0 && !landed) alt -= 2.5f * dt;
        else alt += Controls.Alt * 4.5f * dt;
        alt = Mathf.Min(alt, 5.8f);
        pf = cf + pd;
        bool rw = World.InRunway(Mathf.RoundToInt(pl), Mathf.RoundToInt(pf));

        if (alt <= 0)
        {
            alt = 0;
            if (rw) { if (!landed) { landed = true; Say("LANDED - REFUEL, REARM, REPAIR", 2.5f); ready = false; mission.landings++; Sfx.Play("land"); } }
            else Crash();
        }
        else landed = false;
        if (alive && landed && !rw) Crash();
        if (alive && landed && !won && World.InEndRunway(Mathf.RoundToInt(pl), Mathf.RoundToInt(pf))) { Win(); return; }
        if (!alive) return;

        if (landed)
        {
            fuel = Mathf.Min(100, fuel + 22 * dt);
            hp = Mathf.Min(100, hp + 30 * dt);                                  // repairs
            ammo = Mathf.Min(MaxAmmo, ammo + 1000 * dt);                          // rearm
            bombsLeft = Mathf.Min(MaxBombs, bombsLeft + 70 * dt);
            ammoWarned = bombsWarned = false;
            if (!ready && fuel >= 100 && hp >= 100 && ammo >= MaxAmmo && bombsLeft >= MaxBombs) { ready = true; Say("READY - TAKE OFF", 2f); }
            lowFuelWarned = false;
        }
        else
        {
            fuel = Mathf.Max(0, fuel - .95f * M.fuel * dt);
            if (fuel <= 0 && msgS != "OUT OF FUEL!") Say("OUT OF FUEL!", 3f);
            else if (fuel < 25 && !lowFuelWarned) { lowFuelWarned = true; Say("FUEL LOW", 2f); }
            if (fuel > 40) lowFuelWarned = false;

            if (Controls.Fire && cdG <= 0 && ammo < 1f && !ammoWarned) { ammoWarned = true; Say("OUT OF AMMO - LAND TO REARM", 2.5f); }
            if (Controls.Fire && cdG <= 0 && ammo >= 1f)
            {
                cdG = .11f; ammo -= 1f; mission.shots++;
                bullets.Add(new Bul { l = pl, f = pf + .6f, alt = alt + .12f, df = 24, life = .85f, go = Bullet(Models.Hex("#FFFF99"), .16f) });
                Sfx.Play("gun", 1f);
            }
            if (Controls.Bomb && cdB <= 0 && bombsLeft < 1f && !bombsWarned) { bombsWarned = true; Say("OUT OF BOMBS - LAND TO REARM", 2.5f); }
            if (Controls.Bomb && cdB <= 0 && bombsLeft >= 1f)
            {
                cdB = .45f; bombsLeft -= 1f; mission.bombs++;
                var go = Models.Prim(PrimitiveType.Sphere, null, Vector3.zero, new Vector3(.22f, .22f, .38f), new Color(.08f, .08f, .08f), default(Vector3), false);
                bombs.Add(new BombE { l = pl, f = pf + .3f, alt = alt, vz = 0, df = sc + 1.2f, go = go, sh = Models.Disc(.3f) });
                Sfx.BombWhistle(Mathf.Sqrt(2f * Mathf.Max(alt, .2f) / 8.75f));
            }
        }

        foreach (var o in ao)
        {
            if (!o.alive) continue;
            float h = World.Height(o.d.t);
            if (h > 0 && alt < h && Mathf.Abs(pl - o.d.l) < .55f && Mathf.Abs(pf - o.d.f) < .55f) { Crash(); break; }
        }
    }

    void Win()
    {
        won = true;
        AddScore(5000 + Mathf.Max(0, lives) * 1000, pl, pf, alt);   // mission bonus
        state = St.Over; overT = 0;
        EndMission(true);
        Sfx.StopEngine(); Sfx.Play("life");
        Controls.Rumble(.3f, .6f, .4f);
    }

    void Respawn()
    {
        pl = Mathf.Clamp(pl, -12f, 12f); pd = 5f; pf = cf + pd; alt = 3.7f; landed = false; alive = true; inv = 3; hp = 100;
        fuel = Mathf.Max(fuel, 60); ammo = Mathf.Max(ammo, MaxAmmo / 2); bombsLeft = Mathf.Max(bombsLeft, MaxBombs / 2);
        foreach (var b in ebul) Destroy(b.go);
        ebul.Clear();
        foreach (var e in enemies)
            if (Mathf.Abs(e.l - pl) < 16f && e.f > pf - 8f && e.f < pf + 26f) e.dead = true;
        ReapEnemies();
        Sfx.StartEngine();
    }

    void Crash()
    {
        if (!alive) return;
        alive = false; deadT = 2.4f; lives--; mission.crashes++;
        AddExpl(pl, pf, alt, 2.2f, .9f);
        Sfx.Play("boom"); Sfx.StopEngine();
        Controls.Rumble(1f, 1f, .7f);
    }

    void Hurt(float d)
    {
        if (inv > 0 || !alive) return;
        hp -= d * M.dmg; inv = .6f;
        Sfx.Play("hit");
        Controls.Rumble(.4f, .9f, .25f);
        if (hp <= 0) { hp = 0; Crash(); }
    }

    void AddScore(int n, float l, float f, float a)
    {
        n = Mathf.RoundToInt(n * M.score);                    // easy pays half, hard pays double
        score += n;
        pops.Add(new Pop { l = l, f = f, alt = a, s = n.ToString() });
        if (score > hi) { hi = score; Career.best[mode] = score; }
        if (score >= nextLife) { nextLife += 5000; lives++; Say("EXTRA PLANE!", 2f); Sfx.Play("life"); }
    }

    void KillObj(Obj o)
    {
        if (!o.alive) return;
        o.alive = false;
        int pts = World.Points(o.d.t);
        float h = World.Height(o.d.t);
        if (pts > 0) { AddScore(pts, o.d.l, o.d.f, h); mission.ground++; }
        bool fuelT = o.d.t == ObjType.Fuel;
        AddExpl(o.d.l, o.d.f, h * .5f, fuelT ? 1.8f : o.d.t == ObjType.Ship ? 1.5f : 1f, fuelT ? .8f : .55f);
        Sfx.Play(fuelT ? "boom" : "small");
        Controls.Rumble(.2f, .45f, .12f);
        var pos = o.go.transform.position;
        Destroy(o.go);
        o.go = Models.Ruin();
        o.go.transform.position = pos;
        if (fuelT)
            foreach (var q in ao)
                if (q.alive && q != o && q.d.t != ObjType.Tree && Mathf.Sqrt((q.d.l - o.d.l) * (q.d.l - o.d.l) + (q.d.f - o.d.f) * (q.d.f - o.d.f)) < 2.6f) KillObj(q);
    }

    void ReapEnemies()
    {
        for (int i = enemies.Count - 1; i >= 0; i--)
            if (enemies[i].dead) { Destroy(enemies[i].go); Destroy(enemies[i].sh); enemies.RemoveAt(i); }
    }

    GameObject Bullet(Color c, float r)
    {
        return Models.Prim(PrimitiveType.Sphere, null, Vector3.zero, Vector3.one * r, c, default(Vector3), false);
    }

    // ---- explosions -----------------------------------------------------------------------
    // Each explosion is a burst of particles: a white flash and shockwave, rolling fireballs that
    // rise and cool from yellow to red, billowing dark smoke, and sparks that fall back to the ground.
    class Part
    {
        public int kind;                  // 0 flash, 1 fire, 2 smoke, 3 spark, 4 ring
        public Transform tr; public Material mat;
        public Vector3 pos, vel; public float born, life, size; public bool hot; public float roll, spin;
    }

    void AddExpl(float l, float f, float a, float r, float d)
    {
        var e = new Expl { l = l, f = f, alt = a, r = r, d = d, go = new GameObject("Explosion") };
        e.go.transform.position = new Vector3(l, a, f);
        Vector3 origin = Vector3.zero;
        float fireLife = Mathf.Max(.5f, d * 1.5f);

        e.parts.Add(MakePart(0, PrimitiveType.Sphere, e.go.transform, origin, Vector3.zero, 0f, .22f + .1f * r, r * 2.8f, Color.white));
        int nf = 6 + Mathf.RoundToInt(r * 4f);
        for (int i = 0; i < nf; i++)
        {
            var dir = Random.onUnitSphere; dir.y = Mathf.Abs(dir.y) * .8f + .15f;
            e.parts.Add(MakePart(1, PrimitiveType.Sphere, e.go.transform, dir * r * .25f, dir * r * Random.Range(.9f, 2.6f), Random.value * .12f,
                fireLife * Random.Range(.7f, 1.1f), r * Random.Range(.8f, 1.5f), new Color(1f, .9f, .5f)));
            var puff = e.parts[e.parts.Count - 1];
            var core = MakePart(1, PrimitiveType.Sphere, e.go.transform, puff.pos, puff.vel * .9f, puff.born, puff.life * .62f, puff.size * .55f, new Color(1f, .95f, .7f));
            core.hot = true; e.parts.Add(core);
        }
        int ns = 5 + Mathf.RoundToInt(r * 3f);
        for (int i = 0; i < ns; i++)
        {
            var dir = Random.onUnitSphere; dir.y = Mathf.Abs(dir.y) * .6f + .35f;
            e.parts.Add(MakePart(2, PrimitiveType.Sphere, e.go.transform, dir * r * .3f, dir * r * Random.Range(.4f, 1.1f) + Vector3.up * Random.Range(.5f, 1.3f),
                .12f + Random.value * .25f, d * Random.Range(2f, 3f), r * Random.Range(.9f, 1.6f), new Color(.14f, .13f, .13f)));
        }
        int nk = 8 + Mathf.RoundToInt(r * 6f);
        for (int i = 0; i < nk; i++)
        {
            var dir = Random.onUnitSphere; dir.y = Mathf.Abs(dir.y) * .9f + .4f;
            e.parts.Add(MakePart(3, PrimitiveType.Cube, e.go.transform, origin, dir * Random.Range(3f, 7f) * (.6f + r * .3f), 0f,
                Random.Range(.5f, 1.1f), Random.Range(.07f, .14f), new Color(1f, .8f, .3f)));
        }
        e.life = d * 3f + .3f;
        if (expls.Count < 5)
        {
            var lg = new GameObject("Flash"); lg.transform.SetParent(e.go.transform, false);
            lg.transform.localPosition = new Vector3(0, .6f, 0);
            e.light = lg.AddComponent<Light>();
            e.light.type = LightType.Point; e.light.color = new Color(1f, .6f, .25f);
            e.light.range = 7f + r * 5f; e.light.shadows = LightShadows.None;
        }
        expls.Add(e);
    }

    Part MakePart(int kind, PrimitiveType prim, Transform parent, Vector3 pos, Vector3 vel, float born, float life, float size, Color c)
    {
        bool sprite = kind == 0 || kind == 1 || kind == 2;      // flash, fire and smoke are soft camera-facing sprites
        var g = GameObject.CreatePrimitive(sprite ? PrimitiveType.Quad : prim);
        Destroy(g.GetComponent<Collider>());
        g.transform.SetParent(parent, false);
        var rend = g.GetComponent<Renderer>();
        rend.shadowCastingMode = ShadowCastingMode.Off; rend.receiveShadows = false;
        var m = sprite ? Models.Puff(kind != 2) : Models.Glow(c, true);
        rend.sharedMaterial = m;
        g.transform.localScale = Vector3.zero;
        return new Part { kind = kind, tr = g.transform, mat = m, pos = pos, vel = vel, born = born, life = life, size = size, roll = Random.value * 360f, spin = (Random.value - .5f) * 80f };
    }

    static float Fade(float p, float from) { return p < from ? 1f : Mathf.Clamp01(1f - (p - from) / (1f - from)); }

    void UpdateExplosions(float dt)
    {
        for (int i = expls.Count - 1; i >= 0; i--)
        {
            var e = expls[i];
            e.t += dt;
            if (e.t >= e.life) { KillExpl(e); expls.RemoveAt(i); continue; }
            e.go.transform.position = new Vector3(e.l, e.alt, e.f);
            if (e.light) { float q = Mathf.Clamp01(1f - e.t / (e.d * 1.1f)); e.light.intensity = 6f * q * q; }
            foreach (var p in e.parts)
            {
                float age = e.t - p.born;
                if (age < 0 || age > p.life) { p.tr.localScale = Vector3.zero; continue; }
                float u = age / p.life;
                Color c; float s, a = 1f; Vector3 pos;
                switch (p.kind)
                {
                    case 0:  // flash
                        s = p.size * 1.8f * Mathf.Sqrt(u);
                        c = Color.Lerp(new Color(1f, 1f, .9f), new Color(1f, .7f, .25f), u); a = (1f - u) * (1f - u);
                        pos = p.pos;
                        break;
                    case 4:  // shockwave ring on the ground
                        s = p.size * (.4f + u * 3.2f);
                        c = Color.Lerp(new Color(1f, .9f, .6f), new Color(.5f, .35f, .2f), u) * Fade(u, .3f);
                        p.tr.localScale = new Vector3(s, .03f, s);
                        p.tr.localPosition = p.pos;
                        SetGlow(p.mat, c, true);
                        continue;
                    case 1:  // fire: additive sprites, white-hot -> yellow -> orange -> deep red
                        s = p.size * 1.9f * Mathf.Lerp(.5f, 1.2f, Mathf.Sqrt(u));
                        if (p.hot) c = Color.Lerp(new Color(1f, 1f, .85f), new Color(1f, .55f, .12f), u);
                        else c = u < .3f ? Color.Lerp(new Color(1f, .9f, .5f), new Color(1f, .5f, .1f), u / .3f)
                                         : Color.Lerp(new Color(1f, .5f, .1f), new Color(.45f, .08f, .02f), (u - .3f) / .7f);
                        a = (p.hot ? 1f : .8f) * Fade(u, .35f) * (.85f + Random.value * .3f);
                        pos = p.pos + p.vel * (age * (1f - u * .5f)) + Vector3.up * (age * .6f);
                        break;
                    case 2:  // smoke: grows, drifts up, fades
                        s = p.size * 1.9f * Mathf.Lerp(.5f, 1.5f, Mathf.Sqrt(u));
                        c = Color.Lerp(new Color(.08f, .07f, .07f), new Color(.3f, .29f, .28f), u);
                        a = .75f * Mathf.Clamp01(u * 6f) * Fade(u, .45f);
                        pos = p.pos + p.vel * (age * (1f - u * .6f)) + Vector3.up * (age * .5f);
                        break;
                    default: // spark: ballistic, drops to the ground
                        s = p.size * (1f - u * .6f);
                        c = Color.Lerp(new Color(1f, .9f, .4f), new Color(1f, .35f, .05f), u);
                        pos = p.pos + p.vel * age + Vector3.down * (.5f * 14f * age * age);
                        float ground = -e.alt + .03f;
                        if (pos.y < ground) pos.y = ground;
                        break;
                }
                p.tr.localScale = Vector3.one * Mathf.Max(0f, s);
                p.tr.position = e.go.transform.position + pos;
                if (p.kind <= 2)
                {
                    p.tr.rotation = cam.transform.rotation * Quaternion.Euler(0, 0, p.roll + p.spin * age);   // face the camera
                    if (p.mat.HasProperty("_TintColor")) p.mat.SetColor("_TintColor", new Color(c.r * .5f, c.g * .5f, c.b * .5f, a * .5f));
                    else p.mat.color = c * a;
                }
                else SetGlow(p.mat, c, true);
            }
        }
    }

    static void SetGlow(Material m, Color c, bool emissive)
    {
        m.color = c;
        if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", emissive ? c * 1.4f : Color.black);
    }

    void KillExpl(Expl e)
    {
        foreach (var p in e.parts) if (p.mat) Destroy(p.mat);
        Destroy(e.go);
    }

    // ------------------------------------------------------------------------------------
    //  world streaming
    // ------------------------------------------------------------------------------------
    void EnsureWorld()
    {
        // terrain: 32x32-tile textured quads
        int z0 = Mathf.FloorToInt((cf - 24) / 32f), z1 = Mathf.FloorToInt((cf + 100) / 32f);
        for (int cz = z0; cz <= z1; cz++)
            for (int cx = -3; cx <= 2; cx++)
            {
                long key = ((long)cx << 32) ^ (uint)cz;
                if (!terrain.ContainsKey(key)) terrain[key] = MakeTerrain(cx, cz);
            }
        var drop = new List<long>();
        foreach (var kv in terrain)
        {
            int cz = (int)(kv.Key & 0xFFFFFFFF);
            if (cz < z0 - 1) drop.Add(kv.Key);
        }
        foreach (var k in drop)
        {
            var c = terrain[k];
            Destroy(c.go); Destroy(c.tex); Destroy(c.mat);
            terrain.Remove(k);
        }

        // objects: chunks of 16 tiles
        int k0 = Mathf.FloorToInt((cf - 30) / 16f), k1 = Mathf.FloorToInt((cf + 88) / 16f);
        for (int k = k0; k <= k1; k++)
            if (!objChunks.ContainsKey(k))
            {
                var list = new List<Obj>();
                foreach (var d in World.GenObjects(k))
                {
                    var o = new Obj { d = d, cd = d.cd };
                    o.go = Models.Make(d.t, d.ph);
                    o.go.transform.position = new Vector3(d.l, 0, d.f);
                    if (d.t == ObjType.AA) o.turret = o.go.transform.Find("Turret");
                    list.Add(o);
                }
                objChunks[k] = list;
            }
        var old = new List<int>();
        foreach (var kv in objChunks) if (kv.Key < k0 - 2) old.Add(kv.Key);
        foreach (var k in old) { foreach (var o in objChunks[k]) Destroy(o.go); objChunks.Remove(k); }
    }

    TChunk MakeTerrain(int cx, int cz)
    {
        const int N = 32, T8 = World.TexPerTile, S = N * T8;
        var px = new Color32[S * S];
        for (int j = 0; j < N; j++)
            for (int i = 0; i < N; i++)
            {
                Tile t = World.TileAt(cx * N + i, cz * N + j);
                for (int y = 0; y < T8; y++)
                    for (int x = 0; x < T8; x++)
                        px[(j * T8 + y) * S + i * T8 + x] = World.Pix(t, x, y);
            }
        var tex = new Texture2D(S, S, TextureFormat.RGBA32, true) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 };
        tex.SetPixels32(px);
        tex.Apply(true, true);
        var go = new GameObject("Terrain " + cx + "," + cz);
        go.AddComponent<MeshFilter>().sharedMesh = Models.Quad();
        var mr = go.AddComponent<MeshRenderer>();
        var mat = Models.Mat(Color.white, tex);
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        go.transform.position = new Vector3(cx * N - .5f, 0, cz * N - .5f);
        return new TChunk { go = go, tex = tex, mat = mat };
    }

    void UpdateAO()
    {
        ao.Clear();
        int k0 = Mathf.FloorToInt((cf - 26) / 16f), k1 = Mathf.FloorToInt((cf + 26) / 16f);
        for (int k = k0; k <= k1; k++)
        {
            List<Obj> list;
            if (objChunks.TryGetValue(k, out list)) ao.AddRange(list);
        }
    }

    // ------------------------------------------------------------------------------------
    //  visuals
    // ------------------------------------------------------------------------------------
    void Sync()
    {
        float sdt = Mathf.Min(Time.unscaledDeltaTime, .05f);
        bool show = state == St.Play ? alive : (state == St.Title || (state == St.Over && won));
        if (state == St.Title) { pl = 6f + Mathf.Sin(T * .5f) * 5f; pd = 6f; alt = 3.2f + Mathf.Sin(T * 2f) * .25f; }
        pf = cf + pd;

        // chase camera: behind and above the plane, looking down the field
        float k = 1f - Mathf.Exp(-4f * sdt);
        camX = Mathf.Lerp(camX, pl * .9f, k);
        camAlt = Mathf.Lerp(camAlt, alt, k);
        var cpos = new Vector3(camX, 2.3f + camAlt * .65f, pf - 6.5f);
        var look = new Vector3(Mathf.Lerp(camX, pl, .5f), camAlt * .35f, pf + 9f);
        cam.transform.position = cpos;
        cam.transform.rotation = Quaternion.LookRotation(look - cpos, Vector3.up);

        blimp.Update(camX, pf, T, sdt);
        bool vis = show && (inv <= 0 || ((int)(T * 14)) % 2 == 0);
        plane.root.SetActive(vis);
        pShadow.SetActive(show);
        if (show)
        {
            bool play = state == St.Play;
            float tb = play ? -Controls.Move.x * 32f : -Mathf.Cos(T * .5f) * 12f;
            float tp = play && !landed ? -Controls.Alt * 14f : 0f;
            float ty = play ? Controls.Move.x * 10f : Mathf.Cos(T * .5f) * 8f;
            float ks = 1f - Mathf.Exp(-7f * sdt);
            bankS = Mathf.Lerp(bankS, tb, ks); pitchS = Mathf.Lerp(pitchS, tp, ks); yawS = Mathf.Lerp(yawS, ty, ks);
            plane.root.transform.position = new Vector3(pl, alt + .3f, pf);
            plane.root.transform.rotation = Quaternion.Euler(pitchS, yawS, bankS);
            pShadow.transform.position = new Vector3(pl, 0, pf);
            plane.prop.localRotation = Quaternion.Euler(0, 0, T * 1500f);
        }

        foreach (var e in enemies)
        {
            e.go.transform.position = new Vector3(e.l, e.alt + .3f, e.f);
            e.sh.transform.position = new Vector3(e.l, 0, e.f);
            e.sh.transform.rotation = Quaternion.Euler(0, 180, 0);
        }
        foreach (var b in bullets) b.go.transform.position = new Vector3(b.l, b.alt + .3f, b.f);
        foreach (var b in ebul) b.go.transform.position = new Vector3(b.l, b.alt + .3f, b.f);
        foreach (var b in bombs)
        {
            b.go.transform.position = new Vector3(b.l, b.alt + .3f, b.f);
            b.sh.transform.position = new Vector3(b.l, 0, b.f);
        }

        // gun turrets track the player; muzzle flashes are implied by the flak shell
        foreach (var o in ao)
        {
            if (o.d.t != ObjType.AA || !o.alive || o.turret == null) continue;
            var dir = new Vector3(pl - o.d.l, 0, pf - o.d.f);
            if (dir.sqrMagnitude > .01f) o.turret.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
        }
    }

    // ------------------------------------------------------------------------------------
    //  HUD / menus (IMGUI)
    // ------------------------------------------------------------------------------------
    void OnGUI()
    {
        Ui.Begin();
        TouchUi.BeginFrame();
        float W = Ui.W;

        // HUD strip (bottom 12% of the screen; the 3D camera does not draw there)
        float hy = Ui.H * .88f;
        Ui.Box(new Rect(0, hy, W, Ui.H - hy), Color.black);
        Ui.Box(new Rect(0, hy, W, 2), Ui.LBlue);
        float kx = Mathf.Min(1f, W / 960f);
        bool blink = ((int)(T * 4)) % 2 == 0;
        Ui.Text("SCORE " + score.ToString("000000"), 14 * kx, hy + 8, 20, Ui.White);
        Ui.Text("HI " + hi.ToString("000000"), 205 * kx, hy + 8, 20, Ui.Yellow);
        Ui.Text("STAGE " + Mathf.Max(1, state == St.Title ? 1 : stage), 345 * kx, hy + 8, 20, Ui.Cyan);
        Ui.Text("PLANES x" + Mathf.Max(0, lives), 475 * kx, hy + 8, 20, Ui.White);
        int am = Mathf.FloorToInt(ammo), bm = Mathf.FloorToInt(bombsLeft);
        Ui.Text("AMMO " + am, 610 * kx, hy + 8, 20, am < 200 && blink ? Ui.Red : Ui.LGreen);
        Ui.Text("BOMBS " + bm, 770 * kx, hy + 8, 20, bm < 20 && blink ? Ui.Red : Ui.LGreen);
        if (Controls.PadConnected) Ui.Text("PAD", W - 70, hy + 42, 20, Ui.LGreen);
        if (Sfx.Muted) Ui.Text("MUTE", W - 140, hy + 42, 20, Ui.Red);
        Bar(14, hy + 42, 52, "FUEL", fuel / 100f, fuel < 25 && ((int)(T * 4)) % 2 == 0 ? Ui.Red : Ui.Yellow);
        Bar(280, hy + 42, 96, "DAMAGE", (100 - hp) / 100f, hp < 30 && ((int)(T * 4)) % 2 == 0 ? Ui.White : Ui.Red);
        Bar(560, hy + 42, 40, "ALT", alt / 5.8f, Ui.Cyan);

        if (state == St.Play)
        {
            if (!paused && msgT > 0 && msgS.Length > 0 && (msgT > .5f || ((int)(T * 12)) % 2 == 0)) Ui.TextC(msgS, 90, 34, Ui.White);
            if (!landed && alive)
                for (int s = 0; s < 6; s++)
                {
                    var r = World.RwOf(s);
                    if (r.st + 14 > cf && r.st - cf < 40 && r.st - cf > -14)
                    {
                        if (((int)(T * 3)) % 2 == 0) Ui.TextC("AIRFIELD AHEAD", 40, 22, Ui.Yellow);
                        break;
                    }
                }
            foreach (var p in pops)
            {
                Vector3 sp = cam.WorldToScreenPoint(new Vector3(p.l, p.alt + .6f + p.t * 1.5f, p.f));
                Ui.Text(p.s, new Rect(sp.x / Ui.Scale - 40, (Screen.height - sp.y) / Ui.Scale - 10, 80, 24), 18, Ui.White, TextAnchor.UpperCenter);
            }
            if (!paused && TouchUi.Enabled) TouchUi.DrawPlay(W, hy);
            if (paused && !setup.Open) DrawPause(hy);
        }
        else if (state == St.Title && !setup.Open) DrawTitle(hy);
        else if (state == St.Pilots && !setup.Open) DrawPilots(hy);
        else if (state == St.Over && !setup.Open)
        {
            Ui.Box(new Rect(0, 130, W, 260), new Color(0, 0, 0, .55f));
            if (won) { Ui.TextC("MISSION COMPLETE", 138, 70, Ui.Yellow); Ui.TextC("YOU REACHED THE TOWN", 212, 30, Ui.LGreen); }
            else Ui.TextC("GAME OVER", 150, 90, Ui.Red);
            Ui.TextC((Pilots.Cur != null ? Pilots.Cur.name : "PILOT") + "  -  " + M.name + " MODE", won ? 252 : 244, 18, M.col);
            Ui.TextC("SCORE " + score.ToString("000000"), won ? 290 : 270, 40, Ui.White);
            if (score >= hi && score > 0) Ui.TextC("NEW HIGH SCORE!", won ? 345 : 320, 24, Ui.Yellow);
            if (overT > 1.5f && ((int)(T * 2)) % 2 == 0) Ui.TextC(TouchUi.Enabled ? "TAP TO CONTINUE" : "PRESS START", won ? 385 : 350, 22, Ui.Cyan);
        }

        if (setup.Open) setup.Draw();
    }

    void Bar(float x, float y, float labelW, string label, float v, Color c)
    {
        Ui.Text(label, x, y - 4, 18, Ui.White);
        float bx = x + labelW + 18, bw = 150;
        Ui.Box(new Rect(bx - 2, y - 2, bw + 4, 22), Ui.DGrey);
        Ui.Box(new Rect(bx, y, bw, 18), Color.black);
        Ui.Box(new Rect(bx, y, bw * Mathf.Clamp01(v), 18), c);
    }

    void DrawTitle(float hy)
    {
        // the sky stays clear so the blimp can drift across it; the title block sits below
        Ui.Box(new Rect(0, 176, Ui.W, hy - 186), new Color(.21f, .16f, .47f, .72f));
        Ui.TextC("THE BLUE ACE", 182, 76, Ui.White);
        Ui.Box(new Rect(Ui.W * .5f - 360, 262, 720, 3), Ui.LBlue);
        Ui.TextC("A 3D SKY-HIGH HOMAGE TO THE C64 CLASSIC", 270, 19, Ui.Cyan);
        string[] kb = { "KEYBOARD", "ARROWS  STEER / SPEED", "A / Z  CLIMB / DIVE", "SPACE  GUN", "B OR X  BOMBS", "P PAUSE   M MUTE" };
        string[] pad = { "CONTROLLER", "LEFT STICK  STEER / SPEED", "RB / LB  CLIMB / DIVE", "A  GUN", "X  BOMBS", "START  PAUSE" };
        bool tch = TouchUi.Enabled;
        if (tch)
        {
            kb = new[] { "TOUCH CONTROLS", "DRAG LEFT SIDE  STEER / SPEED", "CLIMB / DIVE  RIGHT BUTTONS", "FIRE  GUN", "BOMB  BOMBS", "II  PAUSE" };
            pad = new[] { "TIPS", "LAND ON AIRFIELDS TO", "REFUEL, REARM, REPAIR", "LAND IN THE TOWN", "AT THE END TO WIN", "BOMB GROUND TARGETS" };
        }
        for (int i = 0; i < kb.Length; i++)
        {
            Ui.Text(kb[i], Ui.W * .5f - 340, 292 + i * 22, i == 0 ? 19 : 17, i == 0 ? Ui.Yellow : Ui.White);
            Ui.Text(pad[i], Ui.W * .5f + 40, 292 + i * 22, i == 0 ? 19 : 17, i == 0 ? Ui.Yellow : Ui.LGreen);
        }
        // who is flying and how hard it is (L / B changes the pilot, left / right changes the mode)
        string who = Pilots.Cur != null ? Pilots.Cur.name : "---";
        Ui.Text("PILOT  " + who, Ui.W * .5f - 340, 426, 19, Ui.Yellow);
        Ui.Text("MODE  " + (mode > 0 ? "< " : "  ") + M.name + (mode < 2 ? " >" : "  "), Ui.W * .5f + 40, 426, 19, M.col);
        if (tch)
        {
            var pr = new Rect(Ui.W * .5f - 350, 424, 320, 36); var ml = new Rect(Ui.W * .5f + 30, 424, 115, 36); var mr = new Rect(Ui.W * .5f + 145, 424, 125, 36);
            TouchUi.Reg("pilot", pr); TouchUi.Reg("modeL", ml); TouchUi.Reg("modeR", mr);
            Ui.Frame(pr, Ui.LBlue, 2); Ui.Frame(ml, Ui.LBlue, 2); Ui.Frame(mr, Ui.LBlue, 2);
        }
        Ui.TextC("3000 ROUNDS   200 BOMBS   LAND ON AIRFIELDS TO REFUEL, REARM AND REPAIR", 454, 16, Ui.LGreen);
        if (((int)(T * 2)) % 2 == 0) Ui.TextC(tch ? (Pilots.Cur == null ? "TAP HERE TO ENTER YOUR NAME" : "TAP HERE TO PLAY") : Pilots.Cur == null ? "PRESS SPACE OR START TO ENTER YOUR NAME" : "PRESS SPACE OR START TO PLAY", 476, 24, Ui.Yellow);
        if (!tch) Ui.TextC(Controls.InputSystemActive ? "C / Y : CONTROLLER SETUP      L / B : CHANGE PILOT      F11 : FULL SCREEN" : "C : CONTROLS  (ENABLE INPUT SYSTEM FOR CONTROLLER)", 506, 17, Ui.Cyan);
    }
}
