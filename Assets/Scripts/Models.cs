using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Builds every model out of Unity primitives at runtime - no art assets needed.</summary>
public static class Models
{
    static Material baseMat;
    static readonly Dictionary<int, Material> cache = new Dictionary<int, Material>();
    static Mesh quad;

    public static void Init()
    {
        // Borrow the default material of a primitive so we automatically get the right shader
        // for whichever render pipeline the project uses (Built-in, URP, HDRP).
        var p = GameObject.CreatePrimitive(PrimitiveType.Cube);
        baseMat = p.GetComponent<Renderer>().sharedMaterial;
        Object.Destroy(p);
    }

    public static Color Hex(string h)
    {
        Color c;
        ColorUtility.TryParseHtmlString(h, out c);
        return c;
    }

    public static Material Mat(Color c, Texture tex = null)
    {
        if (tex == null)
        {
            Color32 k = c;
            int key = k.r | (k.g << 8) | (k.b << 16) | (k.a << 24);
            Material hit;
            if (cache.TryGetValue(key, out hit)) return hit;
            hit = NewMat(c, null);
            cache[key] = hit;
            return hit;
        }
        return NewMat(c, tex);
    }

    static Material NewMat(Color c, Texture tex)
    {
        var m = new Material(baseMat);
        m.color = c;
        if (tex != null) m.mainTexture = tex;
        if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0f);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0f);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
        return m;
    }

    /// <summary>A fresh, matte material that can glow (emission) - used by explosion particles.</summary>
    public static Material Glow(Color c, bool emissive)
    {
        if (emissive) { var us = Shader.Find("Unlit/Color"); if (us != null) return new Material(us) { color = c }; }
        var m = NewMat(c, null);
        if (m.HasProperty("_EmissionColor"))
        {
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            m.SetColor("_EmissionColor", emissive ? c : Color.black);
        }
        return m;
    }

    static Texture2D puffTex;
    /// <summary>Soft, noisy round blob used for fire and smoke sprites (generated, no asset needed).</summary>
    public static Texture2D PuffTex()
    {
        if (puffTex != null) return puffTex;
        const int N = 64;
        var px = new Color32[N * N];
        var rnd = new System.Random(7);
        var g = new float[14, 14];
        for (int j = 0; j < 14; j++) for (int i = 0; i < 14; i++) g[i, j] = (float)rnd.NextDouble();
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float dx = (x + .5f) / N * 2f - 1f, dy = (y + .5f) / N * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float nz = 0, amp = .5f;
                for (int o = 0; o < 3; o++)
                {
                    float fx = (x + .5f) / N * (3 << o), fy = (y + .5f) / N * (3 << o);
                    int ix = (int)fx, iy = (int)fy; float tx = fx - ix, ty = fy - iy;
                    float a = Mathf.Lerp(g[ix, iy], g[ix + 1, iy], tx), b = Mathf.Lerp(g[ix, iy + 1], g[ix + 1, iy + 1], tx);
                    nz += Mathf.Lerp(a, b, ty) * amp; amp *= .5f;
                }
                float edge = Mathf.Clamp01(1f - r);
                float v = Mathf.Clamp01(edge * (.55f + nz * 1.1f)) ;
                v = v * v * (3f - 2f * v);
                byte c = (byte)(v * 255f);
                px[y * N + x] = new Color32(c, c, c, c);
            }
        puffTex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        puffTex.SetPixels32(px); puffTex.Apply(false, true);
        return puffTex;
    }

    /// <summary>Material for a camera-facing fire (additive) or smoke (alpha-blended) sprite.</summary>
    public static Material Puff(bool additive)
    {
        var sh = Shader.Find(additive ? "Legacy Shaders/Particles/Additive" : "Legacy Shaders/Particles/Alpha Blended");
        if (sh == null) return Glow(Color.white, additive);
        var m = new Material(sh);
        m.mainTexture = PuffTex();
        return m;
    }

    public static GameObject Prim(PrimitiveType t, Transform parent, Vector3 pos, Vector3 scale, Color c,
                                  Vector3 euler = default(Vector3), bool shadow = true)
    {
        var g = GameObject.CreatePrimitive(t);
        var col = g.GetComponent<Collider>();
        if (col != null) Object.DestroyImmediate(col);
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos;
        g.transform.localScale = scale;
        g.transform.localRotation = Quaternion.Euler(euler);
        var r = g.GetComponent<Renderer>();
        r.sharedMaterial = Mat(c);
        if (!shadow) { r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; }
        return g;
    }

    static GameObject Empty(string n, Transform parent = null)
    {
        var g = new GameObject(n);
        if (parent) g.transform.SetParent(parent, false);
        return g;
    }

    // ---- ground ------------------------------------------------------------
    public static Mesh Quad()
    {
        if (quad != null) return quad;
        quad = new Mesh { name = "TerrainQuad" };
        quad.vertices = new[] { new Vector3(0, 0, 0), new Vector3(0, 0, 32), new Vector3(32, 0, 0), new Vector3(32, 0, 32) };
        quad.uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 0), new Vector2(1, 1) };
        quad.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
        // both windings so it is visible whichever way the winding order is interpreted
        quad.triangles = new[] { 0, 1, 2, 2, 1, 3, 0, 2, 1, 2, 3, 1 };
        quad.RecalculateBounds();
        return quad;
    }

    // ---- aircraft ----------------------------------------------------------
    public class PlaneModel
    {
        public GameObject root, shadow;
        public Transform prop;
    }

    public static PlaneModel Plane(Color body, Color wing, Color accent, bool enemy)
    {
        var m = new PlaneModel();
        var holder = Empty(enemy ? "EnemyPlane" : "Plane");
        var root = Empty("Model", holder.transform);
        float s = .6f;
        root.transform.localScale = Vector3.one * s;
        if (enemy) root.transform.localRotation = Quaternion.Euler(0, 180, 0);
        var t = root.transform;
        var V = new Vector3(0, 0, 0);
        Color dark = new Color(.08f, .08f, .1f);
        Color white = new Color(.96f, .96f, .94f);
        Color red = new Color(.82f, .12f, .1f);
        Color skin = new Color(.9f, .7f, .55f);
        Color glass = new Color(.6f, .8f, .95f);
        Color metal = new Color(.55f, .56f, .6f);
        // fuselage: thick front, tapering to the tail
        Prim(PrimitiveType.Cylinder, t, new Vector3(0, 0, .15f), new Vector3(.5f, .5f, .5f), body, new Vector3(90, 0, 0), false);
        Prim(PrimitiveType.Cylinder, t, new Vector3(0, .02f, -.55f), new Vector3(.34f, .38f, .34f), body, new Vector3(90, 0, 0), false);
        Prim(PrimitiveType.Sphere, t, new Vector3(0, .02f, -.92f), new Vector3(.2f, .2f, .3f), body, V, false);
        Prim(PrimitiveType.Cylinder, t, new Vector3(0, 0, .15f), new Vector3(.53f, .08f, .53f), white, new Vector3(90, 0, 0), false);   // white band
        Prim(PrimitiveType.Cylinder, t, new Vector3(0, 0, -.38f), new Vector3(.4f, .05f, .4f), white, new Vector3(90, 0, 0), false);
        // engine cowl, spinner and exhaust
        Prim(PrimitiveType.Cylinder, t, new Vector3(0, 0, .68f), new Vector3(.56f, .11f, .56f), accent, new Vector3(90, 0, 0), false);
        Prim(PrimitiveType.Sphere, t, new Vector3(0, 0, .86f), new Vector3(.2f, .2f, .26f), metal, V, false);
        for (int i = -1; i <= 1; i += 2)
            Prim(PrimitiveType.Cylinder, t, new Vector3(i * .26f, -.02f, .5f), new Vector3(.07f, .14f, .07f), metal, new Vector3(90, 0, 0), false);
        // wings (upper is wider and sits on struts) with white leading edges and roundels
        Prim(PrimitiveType.Cube, t, new Vector3(0, .62f, .12f), new Vector3(3.5f, .08f, .78f), wing, V, false);
        Prim(PrimitiveType.Cube, t, new Vector3(0, .62f, .5f), new Vector3(3.5f, .09f, .06f), white, V, false);
        Prim(PrimitiveType.Cube, t, new Vector3(0, -.2f, .1f), new Vector3(3.1f, .08f, .7f), wing, V, false);
        Prim(PrimitiveType.Cube, t, new Vector3(0, -.2f, .43f), new Vector3(3.1f, .09f, .06f), white, V, false);
        for (int i = -1; i <= 1; i += 2)
        {
            Prim(PrimitiveType.Cylinder, t, new Vector3(i * 1.0f, .675f, .12f), new Vector3(.52f, .01f, .52f), white, V, false);
            Prim(PrimitiveType.Cylinder, t, new Vector3(i * 1.0f, .685f, .12f), new Vector3(.3f, .01f, .3f), red, V, false);
            Prim(PrimitiveType.Cube, t, new Vector3(i * 1.78f, .62f, .12f), new Vector3(.05f, .1f, .8f), red, V, false);               // wing tips
            Prim(PrimitiveType.Cube, t, new Vector3(i * 1.58f, -.2f, .1f), new Vector3(.05f, .1f, .72f), red, V, false);
            // interplane struts, with cross wires
            foreach (float sx in new[] { .72f, 1.4f })
            {
                Prim(PrimitiveType.Cube, t, new Vector3(i * sx, .21f, .3f), new Vector3(.05f, .86f, .05f), dark, V, false);
                Prim(PrimitiveType.Cube, t, new Vector3(i * sx, .21f, -.05f), new Vector3(.05f, .86f, .05f), dark, V, false);
            }
            Prim(PrimitiveType.Cube, t, new Vector3(i * 1.06f, .21f, .3f), new Vector3(.02f, 1.0f, .02f), dark, new Vector3(0, 0, i * 35), false);
            // cabane struts to fuselage
            Prim(PrimitiveType.Cube, t, new Vector3(i * .2f, .36f, .3f), new Vector3(.04f, .55f, .04f), dark, new Vector3(0, 0, i * -18), false);
            // landing gear
            Prim(PrimitiveType.Cube, t, new Vector3(i * .34f, -.34f, .38f), new Vector3(.05f, .5f, .05f), dark, new Vector3(0, 0, i * 12), false);
            Prim(PrimitiveType.Cylinder, t, new Vector3(i * .4f, -.62f, .4f), new Vector3(.38f, .05f, .38f), dark, new Vector3(0, 0, 90), false);
            Prim(PrimitiveType.Cylinder, t, new Vector3(i * .4f, -.62f, .4f), new Vector3(.16f, .06f, .16f), metal, new Vector3(0, 0, 90), false);
        }
        Prim(PrimitiveType.Cube, t, new Vector3(0, -.62f, .4f), new Vector3(.8f, .03f, .03f), dark, V, false);   // axle
        // tail: tailplane, elevators, fin and rudder, skid
        Prim(PrimitiveType.Cube, t, new Vector3(0, .04f, -.92f), new Vector3(1.4f, .05f, .5f), wing, V, false);
        Prim(PrimitiveType.Cube, t, new Vector3(0, .04f, -1.18f), new Vector3(1.4f, .05f, .08f), white, V, false);
        Prim(PrimitiveType.Cube, t, new Vector3(0, .36f, -.96f), new Vector3(.06f, .6f, .5f), accent, V, false);
        Prim(PrimitiveType.Cube, t, new Vector3(0, .36f, -1.2f), new Vector3(.07f, .6f, .08f), white, V, false);
        Prim(PrimitiveType.Cube, t, new Vector3(0, -.1f, -1.05f), new Vector3(.04f, .2f, .04f), dark, new Vector3(25, 0, 0), false);
        // cockpit: dark rim, pilot with helmet and goggles, windscreen
        Prim(PrimitiveType.Cube, t, new Vector3(0, .3f, .02f), new Vector3(.34f, .1f, .5f), dark, V, false);
        Prim(PrimitiveType.Sphere, t, new Vector3(0, .42f, 0), new Vector3(.24f, .26f, .24f), skin, V, false);
        Prim(PrimitiveType.Sphere, t, new Vector3(0, .47f, -.02f), new Vector3(.27f, .2f, .27f), new Color(.35f, .22f, .12f), V, false);
        Prim(PrimitiveType.Cube, t, new Vector3(0, .43f, .11f), new Vector3(.24f, .06f, .05f), dark, V, false);
        Prim(PrimitiveType.Cube, t, new Vector3(0, .36f, .3f), new Vector3(.3f, .12f, .03f), glass, new Vector3(-30, 0, 0), false);
        var prop = Prim(PrimitiveType.Cube, t, new Vector3(0, 0, 1.0f), new Vector3(.09f, 1.5f, .05f), dark, V, false);
        m.prop = prop.transform;
        m.root = holder;
        m.shadow = Shadow(s);
        return m;
    }

    /// <summary>Flat, dark plane-shaped silhouette that is placed on the ground under a flyer.</summary>
    public static GameObject Shadow(float s)
    {
        var g = Empty("Shadow");
        var c = new Color(.05f, .1f, .05f);
        Prim(PrimitiveType.Cube, g.transform, new Vector3(0, .02f, 0), new Vector3(.34f * s, .02f, 2.5f * s), c, default(Vector3), false);
        Prim(PrimitiveType.Cube, g.transform, new Vector3(0, .02f, .05f * s), new Vector3(3.3f * s, .02f, .7f * s), c, default(Vector3), false);
        Prim(PrimitiveType.Cube, g.transform, new Vector3(0, .02f, -.95f * s), new Vector3(1.4f * s, .02f, .4f * s), c, default(Vector3), false);
        return g;
    }

    public static GameObject Disc(float r)
    {
        return Prim(PrimitiveType.Cylinder, null, new Vector3(0, .02f, 0), new Vector3(r, .01f, r), new Color(.05f, .1f, .05f), default(Vector3), false);
    }

    // ---- ground objects ----------------------------------------------------
    public static GameObject Make(ObjType type, float phase)
    {
        var g = Empty(type.ToString());
        var t = g.transform;
        switch (type)
        {
            case ObjType.Tree:
                Prim(PrimitiveType.Cylinder, t, new Vector3(0, .18f, 0), new Vector3(.14f, .18f, .14f), Hex("#433900"));
                Prim(PrimitiveType.Sphere, t, new Vector3(0, .72f, 0), new Vector3(.8f, .8f, .8f), Hex("#2E5A2B"));
                Prim(PrimitiveType.Sphere, t, new Vector3(.12f, .98f, .05f), new Vector3(.5f, .5f, .5f), Hex("#3F7A38"));
                break;
            case ObjType.House:
                Prim(PrimitiveType.Cube, t, new Vector3(0, .35f, 0), new Vector3(.9f, .7f, .9f), Hex("#B8B8B8"));
                Prim(PrimitiveType.Cube, t, new Vector3(0, .75f, 0), new Vector3(.66f, .66f, .98f), Hex("#9A3B2B"), new Vector3(0, 0, 45));
                break;
            case ObjType.Hangar:
                Prim(PrimitiveType.Cube, t, new Vector3(0, .35f, 0), new Vector3(.95f, .7f, .95f), Hex("#6C6C6C"));
                Prim(PrimitiveType.Cylinder, t, new Vector3(0, .7f, 0), new Vector3(.95f, .475f, .95f), Hex("#959595"), new Vector3(90, 0, 0));
                break;
            case ObjType.Fuel:
                Prim(PrimitiveType.Cylinder, t, new Vector3(0, .38f, 0), new Vector3(.8f, .38f, .8f), Hex("#9A4B3B"));
                Prim(PrimitiveType.Cylinder, t, new Vector3(0, .5f, 0), new Vector3(.82f, .06f, .82f), Hex("#FFFFFF"));
                Prim(PrimitiveType.Cylinder, t, new Vector3(0, .76f, 0), new Vector3(.5f, .02f, .5f), Hex("#444444"));
                break;
            case ObjType.Tank:
                g.transform.rotation = Quaternion.Euler(0, phase * 57f, 0);
                Prim(PrimitiveType.Cube, t, new Vector3(0, .17f, 0), new Vector3(.62f, .2f, .85f), Hex("#444444"));
                Prim(PrimitiveType.Cube, t, new Vector3(.36f, .13f, 0), new Vector3(.12f, .22f, .92f), Hex("#111111"));
                Prim(PrimitiveType.Cube, t, new Vector3(-.36f, .13f, 0), new Vector3(.12f, .22f, .92f), Hex("#111111"));
                Prim(PrimitiveType.Cube, t, new Vector3(0, .35f, -.05f), new Vector3(.4f, .17f, .42f), Hex("#6C6C6C"));
                Prim(PrimitiveType.Cylinder, t, new Vector3(0, .36f, .42f), new Vector3(.08f, .25f, .08f), Hex("#111111"), new Vector3(90, 0, 0));
                break;
            case ObjType.AA:
                Prim(PrimitiveType.Cylinder, t, new Vector3(0, .07f, 0), new Vector3(.8f, .07f, .8f), Hex("#6F4F25"));
                var turret = Empty("Turret", t);
                turret.transform.localPosition = new Vector3(0, .2f, 0);
                Prim(PrimitiveType.Cube, turret.transform, new Vector3(0, .1f, 0), new Vector3(.3f, .28f, .3f), Hex("#444444"));
                Prim(PrimitiveType.Cylinder, turret.transform, new Vector3(0, .3f, .28f), new Vector3(.07f, .36f, .07f), Hex("#111111"), new Vector3(60, 0, 0));
                break;
            case ObjType.Ship:
                Prim(PrimitiveType.Cube, t, new Vector3(0, .12f, 0), new Vector3(.72f, .28f, 2.6f), Hex("#444444"));
                Prim(PrimitiveType.Cube, t, new Vector3(0, .1f, 1.35f), new Vector3(.45f, .24f, .3f), Hex("#444444"), new Vector3(0, 45, 0));
                Prim(PrimitiveType.Cube, t, new Vector3(0, .42f, .1f), new Vector3(.45f, .3f, .7f), Hex("#EEEEEE"));
                Prim(PrimitiveType.Cylinder, t, new Vector3(0, .68f, .1f), new Vector3(.16f, .12f, .16f), Hex("#9A3B2B"));
                break;
        }
        return g;
    }

    public static GameObject Ruin()
    {
        var g = Empty("Ruin");
        Prim(PrimitiveType.Cube, g.transform, new Vector3(0, .06f, 0), new Vector3(.8f, .12f, .8f), Hex("#222222"));
        Prim(PrimitiveType.Cube, g.transform, new Vector3(.1f, .14f, -.1f), new Vector3(.3f, .12f, .3f), Hex("#444444"), new Vector3(0, 30, 0));
        return g;
    }
}
