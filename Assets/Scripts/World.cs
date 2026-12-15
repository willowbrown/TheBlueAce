using System.Collections.Generic;
using UnityEngine;

public enum Tile { G1, G2, G3, G4, Plow, Sand, Water, Road, Bridge, Run, RunDash, RunEdgeL, RunEdgeR }
public enum ObjType { Tree, House, Hangar, Fuel, Tank, AA, Ship }

public class ObjDef
{
    public ObjType t;
    public float l, f, ph, cd;
}

/// <summary>Small deterministic RNG (mulberry32) so every chunk generates the same way each time.</summary>
public class Rng
{
    uint a;
    public Rng(int seed) { a = (uint)seed; }
    public float Next()
    {
        unchecked
        {
            a += 0x6D2B79F5;
            uint t = a;
            t = (t ^ (t >> 15)) * (t | 1);
            t ^= t + (t ^ (t >> 7)) * (t | 61);
            double r = (t ^ (t >> 14)) / 4294967296.0;
            return (float)(r >= 1.0 ? 0.99999994 : r);
        }
    }
    public float Range(float lo, float hi) { return lo + Next() * (hi - lo); }
}

/// <summary>
/// Procedural world. Ground coordinates: x = lateral "l", z = forward "f" (1 unit = 1 tile).
/// The plane flies towards +z. Everything is a pure function of (l, f) so the world never ends.
/// </summary>
public static class World
{
    public const int F0 = 110;            // camera start position (start runway)
    public const int TexPerTile = 8;

    // ---- the end of the game: a town with an airfield ----------------------------------------
    public const int EndSector = 9;                                   // runway sector where the journey ends
    public static int EndSt { get { return RwOf(EndSector).st; } }    // start of the final runway
    public static int EndCf { get { return EndSt + 4; } }             // the world stops scrolling here
    public static int TownZ0 { get { return EndSt + 26; } }           // the town lies just beyond the runway
    public static int TownZ1 { get { return EndSt + 86; } }
    public static bool InTown(int l, int f) { return f >= TownZ0 && f < TownZ1 && l >= -22 && l <= 21; }
    public static bool InEndRunway(int l, int f) { return Sector(f) == EndSector && InRunway(l, f); }

    public struct Runway { public int st, c; }

    // C64 (Pepto) palette
    public static readonly Color32 K = new Color32(0, 0, 0, 255), W = new Color32(255, 255, 255, 255),
        Red = new Color32(0x68, 0x37, 0x2B, 255), Green = new Color32(0x58, 0x8D, 0x43, 255),
        Blue = new Color32(0x35, 0x28, 0x79, 255), Yellow = new Color32(0xB8, 0xC7, 0x6F, 255),
        Orange = new Color32(0x6F, 0x4F, 0x25, 255), Brown = new Color32(0x43, 0x39, 0x00, 255),
        DGrey = new Color32(0x44, 0x44, 0x44, 255), Grey = new Color32(0x6C, 0x6C, 0x6C, 255),
        LGreen = new Color32(0x9A, 0xD2, 0x84, 255), LBlue = new Color32(0x6C, 0x5E, 0xB5, 255),
        LGrey = new Color32(0x95, 0x95, 0x95, 255);

    public static float Hash2(int i, int j, int s = 0)
    {
        unchecked
        {
            int h = i * 374761393 + j * 668265263 + s * 1274126177;
            h = (h ^ (int)((uint)h >> 13)) * 1274126177;
            return (uint)(h ^ (int)((uint)h >> 16)) / 4294967296f;
        }
    }

    static float Sstep(float a, float b, float x)
    {
        x = Mathf.Clamp01((x - a) / (b - a));
        return x * x * (3 - 2 * x);
    }

    public static float RiverC(float f)
    {
        float raw = 4 + 4 * Mathf.Sin(f * .04f) + 1.8f * Mathf.Sin(f * .11f + 1.3f);
        float w = Sstep(200, 340, f);
        float early = -5 + 1.2f * Mathf.Sin(f * .08f);
        return early * (1 - w) + raw * w;
    }

    public static float RiverW(float f) { return 2.2f + .8f * Mathf.Sin(f * .07f + 2); }

    static readonly Dictionary<int, Runway> rwCache = new Dictionary<int, Runway>();
    public static Runway RwOf(int s)
    {
        Runway r;
        if (rwCache.TryGetValue(s, out r)) return r;
        int st = s * 240 + 100, c;
        if (s == 0) c = 10;
        else
        {
            float mn = 1e9f, mx = -1e9f;
            for (int f = st - 4; f <= st + 26; f += 2) { float v = RiverC(f); mn = Mathf.Min(mn, v); mx = Mathf.Max(mx, v); }
            if (mx + 3.4f < 8) c = 12;
            else if (mn - 3.4f > -1) c = -5;
            else c = Hash2(s, 1) < .5f ? 12 : -5;
        }
        r = new Runway { st = st, c = c };
        rwCache[s] = r;
        return r;
    }

    static int Sector(float f) { return Mathf.FloorToInt((f - 100) / 240f); }

    public static bool InRunway(int l, int f)
    {
        int s = Sector(f);
        if (s < 0) return false;
        Runway r = RwOf(s);
        return f >= r.st && f < r.st + 22 && l >= r.c - 2 && l <= r.c + 2;
    }

    public static bool NearRunway(float l, float f, float m)
    {
        int s = Sector(f);
        for (int q = s - 1; q <= s + 1; q++)
        {
            if (q < 0) continue;
            Runway r = RwOf(q);
            if (f >= r.st - m && f <= r.st + 22 + m && Mathf.Abs(l - r.c) <= 2 + m) return true;
        }
        return false;
    }

    public static Tile TileAt(int l, int f)
    {
        if (InRunway(l, f))
        {
            int c = RwOf(Sector(f)).c;
            if (l == c) return (f & 1) == 0 ? Tile.RunDash : Tile.Run;
            if (l == c - 2) return Tile.RunEdgeL;
            if (l == c + 2) return Tile.RunEdgeR;
            return Tile.Run;
        }
        float rc = RiverC(f), d = Mathf.Abs(l - rc), w = RiverW(f);
        bool roadF = (((f % 41) + 41) % 41) == 0;
        bool roadL = l == Mathf.RoundToInt(-12 + 3 * Mathf.Sin(f * .03f));
        bool road = roadF || roadL;
        if (InTown(l, f) && (((f - TownZ0) % 6) == 0 || (((l + 21) % 7 + 7) % 7) == 0)) road = true;   // town streets
        if (d < w) return road ? Tile.Bridge : Tile.Water;
        if (road) return Tile.Road;
        if (d < w + 1.3f) return Tile.Sand;
        float n = Hash2(Mathf.FloorToInt(l / 5f), Mathf.FloorToInt(f / 5f));
        if (Hash2(l, f, 5) < .07f) return Tile.G4;
        return n < .5f ? Tile.G1 : n < .78f ? Tile.G2 : n < .92f ? Tile.G3 : Tile.Plow;
    }

    /// <summary>Colour of one texel (8x8 per tile) - dithered like a C64 multicolour screen.</summary>
    public static Color32 Pix(Tile t, int x, int y)
    {
        switch (t)
        {
            case Tile.G1: return (x + 2 * y) % 5 == 0 ? LGreen : Green;
            case Tile.G2: return (x * 3 + y) % 9 == 0 ? LGreen : Green;
            case Tile.G3: return (x + y * 3) % 6 == 0 ? Green : LGreen;
            case Tile.G4: return (x * 5 + y * 3) % 17 == 0 ? Brown : ((x + 2 * y) % 5 == 0 ? LGreen : Green);
            case Tile.Plow: return ((x >> 1) & 1) == 1 ? Orange : Brown;
            case Tile.Sand: return (x * 5 + y * 7) % 13 == 0 ? Orange : Yellow;
            case Tile.Water: return ((x >> 1) + y * 3) % 7 == 0 ? LBlue : Blue;
            case Tile.Road: return (x * 3 + y * 5) % 7 == 0 ? Grey : DGrey;
            case Tile.Bridge: return (x + y) % 5 == 0 ? Brown : Orange;
            case Tile.RunDash: return (x == 3 || x == 4) ? W : ((x * 3 + y) % 11 == 0 ? LGrey : Grey);
            case Tile.RunEdgeL: return x == 0 ? W : ((x * 3 + y) % 11 == 0 ? LGrey : Grey);
            case Tile.RunEdgeR: return x == 7 ? W : ((x * 3 + y) % 11 == 0 ? LGrey : Grey);
            default: return (x * 3 + y) % 11 == 0 ? LGrey : Grey; // Run
        }
    }

    public static bool OkSpot(float l, float f, float m = 0)
    {
        Tile t = TileAt(Mathf.RoundToInt(l), Mathf.RoundToInt(f));
        bool land = t == Tile.G1 || t == Tile.G2 || t == Tile.G3 || t == Tile.G4 || t == Tile.Plow;
        return land && !NearRunway(l, f, 3 + m);
    }

    // ---- object data ---------------------------------------------------
    public static float Height(ObjType t)
    {
        switch (t)
        {
            case ObjType.House: return 1.0f;
            case ObjType.Hangar: return 1.25f;
            case ObjType.Fuel: return .75f;
            case ObjType.Tank: return .4f;
            case ObjType.AA: return .65f;
            case ObjType.Ship: return .4f;
            default: return 0;
        }
    }
    public static int Points(ObjType t)
    {
        switch (t)
        {
            case ObjType.House: return 50;
            case ObjType.Hangar: return 100;
            case ObjType.Fuel: return 200;
            case ObjType.Tank: return 100;
            case ObjType.AA: return 150;
            case ObjType.Ship: return 250;
            default: return 0;
        }
    }

    /// <summary>Everything standing on ground between f = 16k and 16k+16.</summary>
    public static List<ObjDef> GenObjects(int k)
    {
        var rnd = new Rng(k * 7919 + 13);
        float f0 = k * 16;
        float diff = Mathf.Min(1 + (f0 - F0) / 900f, 4.5f);
        var objs = new List<ObjDef>();
        System.Action<ObjType, float, float> add = (t, l, f) => objs.Add(new ObjDef { t = t, l = l, f = f, cd = 1 + rnd.Next() * 2, ph = rnd.Next() * 6 });
        System.Func<float, float, bool> free = (l, f) =>
        {
            foreach (var o in objs)
                if (o.t != ObjType.Tree && Mathf.Abs(o.l - l) < .9f && Mathf.Abs(o.f - f) < .9f) return false;
            return true;
        };

        int nt = 5 + (int)(rnd.Next() * 8);
        for (int i = 0; i < nt; i++)
        {
            float l = rnd.Range(-22, 22), f = f0 + rnd.Next() * 16;
            if (OkSpot(l, f)) add(ObjType.Tree, l, f);
        }
        if (rnd.Next() < .5f)
        {
            float cl = rnd.Range(-18, 18), cfv = f0 + rnd.Range(2, 14);
            int n = 3 + (int)(rnd.Next() * 4);
            for (int i = 0; i < n; i++)
            {
                int l = Mathf.RoundToInt(cl + rnd.Range(-3, 3)), f = Mathf.RoundToInt(cfv + rnd.Range(-3, 3));
                if (OkSpot(l, f) && free(l, f)) add(ObjType.House, l, f);
            }
        }
        bool nearEnd = f0 > EndSt - 40;
        if (f0 > F0 + 20 && !nearEnd)
        {
            int nTank = (rnd.Next() < .55f ? 1 : 0) + (diff > 2 && rnd.Next() < .4f ? 1 : 0);
            for (int i = 0; i < nTank; i++)
            {
                float l = rnd.Range(-20, 20), f = f0 + rnd.Range(1, 15);
                if (OkSpot(l, f)) add(ObjType.Tank, l, f);
            }
            if (f0 > F0 + 50)
            {
                int n = rnd.Next() < .45f + .12f * diff ? 1 + (rnd.Next() < diff / 6f ? 1 : 0) + (diff > 3 && rnd.Next() < .5f ? 1 : 0) : 0;
                for (int i = 0; i < n; i++)
                {
                    float l = rnd.Range(-20, 20), f = f0 + rnd.Range(1, 15);
                    if (OkSpot(l, f)) add(ObjType.AA, l, f);
                }
            }
            if (rnd.Next() < .28f)
            {
                int l = Mathf.RoundToInt(rnd.Range(-18, 18)), f = Mathf.RoundToInt(f0 + rnd.Range(2, 13));
                if (OkSpot(l, f) && free(l, f))
                {
                    add(ObjType.Fuel, l, f);
                    if (OkSpot(l, f + 1)) add(ObjType.Fuel, l, f + 1);
                }
            }
            if (rnd.Next() < .45f)
            {
                int f = Mathf.RoundToInt(f0 + rnd.Range(1, 15));
                int l = Mathf.RoundToInt(RiverC(f) + rnd.Range(-.7f, .7f));
                if (TileAt(l, f) == Tile.Water && !NearRunway(l, f, 4)) add(ObjType.Ship, l, f);
            }
        }
        for (int s = Mathf.Max(0, Sector(f0)); s <= Sector(f0 + 16); s++)
        {
            Runway r = RwOf(s);
            if (r.st >= f0 && r.st < f0 + 16 && s > 0)
            {
                foreach (int side in new[] { 4, -4 })
                {
                    int l = r.c + side;
                    Tile tt = TileAt(l, r.st + 5);
                    if (tt == Tile.G1 || tt == Tile.G2 || tt == Tile.G3 || tt == Tile.G4)
                    {
                        add(ObjType.Hangar, l, r.st + 4);
                        add(ObjType.Hangar, l, r.st + 5);
                        break;
                    }
                }
            }
        }
        // the town at the end of the game: blocks of houses along a street grid, beyond the final runway
        if (f0 + 16 > TownZ0 && f0 < TownZ1)
        {
            for (int f = Mathf.Max((int)f0, TownZ0); f < Mathf.Min((int)f0 + 16, TownZ1); f++)
            {
                int bf = (f - TownZ0) % 6;
                if (bf != 2 && bf != 4) continue;
                for (int l = -21; l <= 21; l++)
                {
                    int bl = ((l + 21) % 7 + 7) % 7;
                    if (bl != 2 && bl != 4 && bl != 6) continue;
                    if (Hash2(l, f, 31) > .85f) continue;
                    if (OkSpot(l, f) && free(l, f)) add(ObjType.House, l, f);
                }
            }
        }
        return objs;
    }
}
