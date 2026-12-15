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
        float s = .62f;
        root.transform.localScale = Vector3.one * s;
        if (enemy) root.transform.localRotation = Quaternion.Euler(0, 180, 0);
        var t = root.transform;
        Color dark = new Color(.1f, .1f, .12f);
        Prim(PrimitiveType.Cylinder, t, Vector3.zero, new Vector3(.38f, .75f, .38f), body, new Vector3(90, 0, 0), false);       // fuselage
        Prim(PrimitiveType.Sphere, t, new Vector3(0, 0, .72f), new Vector3(.42f, .42f, .42f), accent, default(Vector3), false);   // engine cowl
        Prim(PrimitiveType.Cube, t, new Vector3(0, .42f, .05f), new Vector3(2.7f, .07f, .6f), wing, default(Vector3), false);    // upper wing
        Prim(PrimitiveType.Cube, t, new Vector3(0, -.12f, .05f), new Vector3(2.5f, .07f, .55f), wing, default(Vector3), false);  // lower wing
        for (int i = -1; i <= 1; i += 2)
        {
            Prim(PrimitiveType.Cube, t, new Vector3(i * .85f, .15f, .05f), new Vector3(.04f, .55f, .05f), dark, default(Vector3), false); // struts
            Prim(PrimitiveType.Cylinder, t, new Vector3(i * .32f, -.38f, .25f), new Vector3(.22f, .03f, .22f), dark, new Vector3(0, 0, 90), false); // wheels
        }
        Prim(PrimitiveType.Cube, t, new Vector3(0, .02f, -.78f), new Vector3(1.0f, .05f, .32f), wing, default(Vector3), false);   // tail plane
        Prim(PrimitiveType.Cube, t, new Vector3(0, .22f, -.78f), new Vector3(.05f, .4f, .34f), accent, default(Vector3), false);  // fin
        Prim(PrimitiveType.Cube, t, new Vector3(0, .22f, .12f), new Vector3(.22f, .12f, .3f), dark, default(Vector3), false);     // cockpit
        var prop = Prim(PrimitiveType.Cube, t, new Vector3(0, 0, .98f), new Vector3(.07f, .95f, .06f), dark, default(Vector3), false);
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
        Prim(PrimitiveType.Cube, g.transform, new Vector3(0, .02f, 0), new Vector3(.3f * s, .02f, 1.9f * s), c, default(Vector3), false);
        Prim(PrimitiveType.Cube, g.transform, new Vector3(0, .02f, .05f * s), new Vector3(2.7f * s, .02f, .6f * s), c, default(Vector3), false);
        Prim(PrimitiveType.Cube, g.transform, new Vector3(0, .02f, -.78f * s), new Vector3(1.0f * s, .02f, .3f * s), c, default(Vector3), false);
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
