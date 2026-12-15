using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>All sound effects are synthesised at start-up, so the project needs no audio files.</summary>
public static class Sfx
{
    public static bool Muted;
    static AudioSource src, eng;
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

    public static void Init(GameObject host)
    {
        src = host.AddComponent<AudioSource>();
        src.spatialBlend = 0;
        eng = host.AddComponent<AudioSource>();
        eng.spatialBlend = 0;
        eng.loop = true;
        eng.volume = .1f;

        clips["gun"] = Make("gun", .06f, Sweep(900, 300, "sq", .35f));
        clips["bomb"] = Make("bomb", .55f, Sweep(520, 90, "sine", .6f));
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
        if (clips.TryGetValue(n, out c)) src.PlayOneShot(c, vol);
    }

    public static void StartEngine() { if (!Muted && eng != null && !eng.isPlaying) eng.Play(); }
    public static void StopEngine() { if (eng != null) eng.Stop(); }
    public static void EnginePitch(float p) { if (eng != null) eng.pitch = p; }
}
