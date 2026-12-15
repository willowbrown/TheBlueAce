using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>All sound effects are synthesised at start-up, so the project needs no audio files.</summary>
public static class Sfx
{
    public static bool Muted;
    static AudioSource src, eng, gunSrc;
    static GameObject host;
    static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
    static System.Random rng = new System.Random(1);

    static float Noise() { return (float)(rng.NextDouble() * 2 - 1); }

    static AudioClip Make(string name, float dur, Func<float, float, float> fn)
    {
        const int sr = 44100;
        int len = (int)(dur * sr);
        var d = new float[len];
        for (int i = 0; i < len; i++) { float t = i / (float)sr; d[i] = fn(t, t / dur); }
        var c = AudioClip.Create(name, len, 1, sr, false);
        c.SetData(d, 0);
        return c;
    }

    static Func<float, float, float> Sweep(float f0, float f1, string wave, float vol)
    {
        float phase = 0;
        return (t, p) =>
        {
            float f = f0 + (f1 - f0) * p;
            phase += f / 44100f;
            float ph = phase - Mathf.Floor(phase);
            float v;
            switch (wave)
            {
                case "sine": v = Mathf.Sin(ph * Mathf.PI * 2); break;
                case "tri": v = Mathf.Abs(ph * 4 - 2) - 1; break;
                default: v = ph < .5f ? 1 : -1; break;
            }
            return v * vol * (1 - p) * (1 - p);
        };
    }

    // A machine-gun round: a sharp high-passed noise crack, a low thump and a tiny muzzle tail.
    static Func<float, float, float> Gun(float thumpHz, float crackDecay, float vol)
    {
        float prev = 0, tail = 0, ph = 0;
        return (t, p) =>
        {
            float n = Noise();
            float crack = (n - prev) * .5f * Mathf.Exp(-t * crackDecay);                 // high-passed noise
            prev = n;
            ph += (thumpHz * (1f - p * .5f)) / 44100f;
            float thump = Mathf.Sin(ph * Mathf.PI * 2f) * Mathf.Exp(-t * 60f);
            tail += (n - tail) * .08f;                                                    // soft low-passed rumble
            float rumble = tail * Mathf.Exp(-t * 28f) * .8f;
            float click = t < .0015f ? 1f - t / .0015f : 0f;
            float v = crack * 1.5f + thump * .8f + rumble + click * .6f;
            float x = v * vol * 2.2f;                                       // drive it hard, then soft-clip for a loud, punchy crack
            return x / (1f + Mathf.Abs(x));
        };
    }

    // A falling bomb: a thin whistle whose pitch drops and loudness grows as it comes down.
    static Func<float, float, float> Whistle()
    {
        float ph = 0, prev = 0;
        return (t, p) =>
        {
            float f = (2300f - 1350f * Mathf.Pow(p, .8f)) * (1f + .02f * Mathf.Sin(t * 38f));
            ph += f / 44100f;
            float tone = Mathf.Sin(ph * Mathf.PI * 2f) + .22f * Mathf.Sin(ph * Mathf.PI * 4f);
            float n = Noise(); float hiss = (n - prev) * .5f; prev = n;
            float env = Mathf.Clamp01(t / .03f) * (.2f + .8f * p) * (p > .96f ? (1f - p) / .04f : 1f);
            return (tone * .35f + hiss * .12f) * env;
        };
    }

    static Func<float, float, float> Boom(float vol, float c0, float c1)
    {
        float lp = 0;
        return (t, p) =>
        {
            float k = Mathf.Lerp(c0, c1, p);
            lp += (Noise() - lp) * k;
            return lp * vol * (1 - p) * (1 - p);
        };
    }

    public static void Init(GameObject hostObj)
    {
        host = hostObj;
        src = host.AddComponent<AudioSource>();
        src.spatialBlend = 0;
        gunSrc = host.AddComponent<AudioSource>();   // separate so per-round pitch changes do not bend other sounds
        gunSrc.spatialBlend = 0; gunSrc.volume = 1f;
        eng = host.AddComponent<AudioSource>();
        eng.spatialBlend = 0;
        eng.loop = true;
        eng.volume = .1f;

        clips["gun0"] = Make("gun0", .1f, Gun(170, 70f, .8f));
        clips["gun1"] = Make("gun1", .1f, Gun(210, 85f, .75f));
        clips["gun2"] = Make("gun2", .1f, Gun(140, 60f, .85f));
        clips["whistle"] = Make("whistle", 1.2f, Whistle());
        clips["boom"] = Make("boom", .8f, Boom(2.4f, .22f, .01f));
        clips["small"] = Make("small", .4f, Boom(2.0f, .3f, .02f));
        clips["hit"] = Make("hit", .25f, Boom(1.8f, .4f, .05f));
        clips["land"] = Make("land", .15f, Sweep(300, 500, "tri", .6f));
        clips["life"] = Make("life", .3f, Sweep(500, 1000, "sq", .35f));
        clips["flak"] = Make("flak", .18f, Sweep(160, 90, "sq", .3f));
        clips["pick"] = Make("pick", .12f, Sweep(600, 1200, "sq", .3f));
        eng.clip = Make("engine", 1f, (t, p) => (2 * ((62f * t) % 1f) - 1) * .5f);
    }

    public static void Play(string n, float vol = 1f)
    {
        if (Muted || src == null) return;
        AudioClip c;
        if (n == "gun")
        {
            gunSrc.pitch = .94f + (float)rng.NextDouble() * .12f;                                    // vary each round
            if (clips.TryGetValue("gun" + rng.Next(3), out c)) gunSrc.PlayOneShot(c, vol);
            return;
        }
        if (clips.TryGetValue(n, out c)) src.PlayOneShot(c, vol);
    }

    /// <summary>Falling-bomb whistle, stretched so it lasts about as long as the fall (seconds).</summary>
    public static void BombWhistle(float fall)
    {
        AudioClip c;
        if (Muted || host == null || !clips.TryGetValue("whistle", out c)) return;
        fall = Mathf.Clamp(fall, .25f, 2.5f);
        var g = new GameObject("Whistle");
        g.transform.SetParent(host.transform, false);
        var a = g.AddComponent<AudioSource>();
        a.spatialBlend = 0; a.clip = c; a.volume = .5f; a.pitch = c.length / fall;
        a.Play();
        UnityEngine.Object.Destroy(g, fall + .2f);
    }

    public static void StartEngine() { if (!Muted && eng != null && !eng.isPlaying) eng.Play(); }
    public static void StopEngine() { if (eng != null) eng.Stop(); }
    public static void EnginePitch(float p) { if (eng != null) eng.pitch = p; }
}
