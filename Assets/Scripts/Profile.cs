using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>Everything one difficulty mode changes. Index 0 = easy, 1 = normal, 2 = hard.</summary>
public struct ModeCfg
{
    public string name;
    public float spawn;     // enemy plane spawn interval (bigger = fewer planes)
    public float speed;     // enemy plane speed
    public float efire;     // enemy plane fire interval (bigger = slower fire)
    public float aa;        // anti-aircraft fire interval
    public float dmg;       // damage you take
    public float fuel;      // fuel burn
    public float score;     // score multiplier
    public int lives;       // planes at the start
    public Color col;
}

/// <summary>Career numbers of one pilot (also used for the mission being flown, then added to the career).</summary>
[Serializable]
public class PilotStats
{
    public string name = "";
    public int games, wins, planes, ground, shots, hits, bombs, landings, crashes;
    public float seconds;
    public int[] best = new int[3];          // best score per mode

    public void Clear()
    {
        games = wins = planes = ground = shots = hits = bombs = landings = crashes = 0;
        seconds = 0;
        for (int i = 0; i < best.Length; i++) best[i] = 0;
    }

    public void Add(PilotStats o)
    {
        games += o.games; wins += o.wins; planes += o.planes; ground += o.ground; shots += o.shots; hits += o.hits;
        bombs += o.bombs; landings += o.landings; crashes += o.crashes; seconds += o.seconds;
        for (int i = 0; i < best.Length && i < o.best.Length; i++) best[i] = Mathf.Max(best[i], o.best[i]);
    }

    public int Accuracy { get { return shots > 0 ? Mathf.RoundToInt(hits * 100f / shots) : 0; } }

    public static string Time(float s)
    {
        int t = Mathf.Max(0, (int)s), h = t / 3600, m = t / 60 % 60, sec = t % 60;
        return h > 0 ? h + ":" + m.ToString("00") + ":" + sec.ToString("00") : m + ":" + sec.ToString("00");
    }
}

/// <summary>
/// Local pilot profiles ("sign in"). There is no server: pilots and their stats are kept in this PC's
/// PlayerPrefs, so anyone sharing the computer can have their own name, best scores and career stats.
/// </summary>
public static class Pilots
{
    public const int MaxPilots = 12, MaxName = 10;
    public static readonly ModeCfg[] Modes =
    {
        new ModeCfg { name = "EASY",   spawn = 1.5f, speed = .85f, efire = 1.6f,  aa = 1.5f,  dmg = .6f,  fuel = .7f,  score = .5f, lives = 5, col = new Color32(0x9A, 0xD2, 0x84, 255) },
        new ModeCfg { name = "NORMAL", spawn = 1f,   speed = 1f,   efire = 1f,    aa = 1f,    dmg = 1f,   fuel = 1f,   score = 1f,  lives = 3, col = new Color32(0xB8, 0xC7, 0x6F, 255) },
        new ModeCfg { name = "HARD",   spawn = .7f,  speed = 1.15f, efire = .75f, aa = .75f,  dmg = 1.5f, fuel = 1.2f, score = 2f,  lives = 2, col = new Color32(0xC8, 0x50, 0x40, 255) },
    };

    const string ListKey = "BlueAcePilots", CurKey = "BlueAcePilotCur", StatsKey = "BlueAcePilot.";

    public static readonly List<string> Names = new List<string>();
    public static PilotStats Cur;           // null = nobody signed in (guest)

    public static void Load()
    {
        Names.Clear();
        foreach (var n in PlayerPrefs.GetString(ListKey, "").Split('|'))
            if (n.Length > 0 && !Names.Contains(n)) Names.Add(n);
        string cur = PlayerPrefs.GetString(CurKey, "");
        Cur = cur.Length > 0 && Names.Contains(cur) ? Read(cur) : null;
    }

    static PilotStats Read(string name)
    {
        PilotStats s = null;
        try { s = JsonUtility.FromJson<PilotStats>(PlayerPrefs.GetString(StatsKey + name, "")); } catch (Exception) { }
        if (s == null) s = new PilotStats();
        if (s.best == null || s.best.Length != 3) s.best = new int[3];
        s.name = name;
        return s;
    }

    public static void Save(PilotStats s)
    {
        if (s == null) return;
        PlayerPrefs.SetString(StatsKey + s.name, JsonUtility.ToJson(s));
        PlayerPrefs.Save();
    }

    static void SaveList()
    {
        PlayerPrefs.SetString(ListKey, string.Join("|", Names.ToArray()));
        PlayerPrefs.SetString(CurKey, Cur != null ? Cur.name : "");
        PlayerPrefs.Save();
    }

    /// <summary>Upper-case letters, digits, space, - and _ only; trimmed and at most MaxName long.</summary>
    public static string Clean(string raw)
    {
        var sb = new StringBuilder();
        foreach (char ch in (raw ?? "").ToUpperInvariant())
            if ((ch >= 'A' && ch <= 'Z') || (ch >= '0' && ch <= '9') || ch == ' ' || ch == '-' || ch == '_') sb.Append(ch);
        string s = sb.ToString().Trim();
        return s.Length > MaxName ? s.Substring(0, MaxName).TrimEnd() : s;
    }

    public static PilotStats Peek(string name) { return Read(name); }

    /// <summary>Signs in as this pilot, creating the profile if it is new. Returns false if the name is empty or the list is full.</summary>
    public static bool SignIn(string rawName)
    {
        string n = Clean(rawName);
        if (n.Length == 0) return false;
        if (!Names.Contains(n))
        {
            if (Names.Count >= MaxPilots) return false;
            Names.Add(n);
            Cur = new PilotStats { name = n };
            Save(Cur);
        }
        else Cur = Read(n);
        SaveList();
        return true;
    }

    public static void SignOut() { Cur = null; SaveList(); }

    public static void Delete(string name)
    {
        Names.Remove(name);
        PlayerPrefs.DeleteKey(StatsKey + name);
        if (Cur != null && Cur.name == name) Cur = null;
        SaveList();
    }
}
