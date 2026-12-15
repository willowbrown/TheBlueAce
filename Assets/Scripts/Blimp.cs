using UnityEngine;

/// <summary>
/// A blimp drifting across the sky in the background. A dot-matrix banner on its side scrolls
/// three lines of text in a loop. Built from primitives; the banner texture is generated from a tiny 5x7 font.
/// </summary>
public class Blimp
{
    public static readonly string[] Lines = { "Lancemaster", "Blackwell", "Long Live C64" };

    const float Len = 17f, Dia = 5.4f, Speed = 1.5f, Range = 78f, ScrollPx = 12f;   // ScrollPx: font pixels per second
    const int Window = 104;                                                      // banner width in font pixels

    readonly GameObject root;
    readonly Material banner;
    readonly int stripW;
    float x = -Range * .55f;

    public Blimp()
    {
        root = new GameObject("Blimp");
        var white = new Color(.86f, .87f, .92f);
        var dark = new Color(.12f, .12f, .16f);
        var red = new Color(.78f, .16f, .14f);
        var navy = new Color(.12f, .2f, .5f);
        Models.Prim(PrimitiveType.Sphere, root.transform, Vector3.zero, new Vector3(Len, Dia, Dia), white, default(Vector3), false);       // envelope
        Models.Prim(PrimitiveType.Cube, root.transform, new Vector3(1f, -Dia * .5f - .35f, 0), new Vector3(3.6f, .8f, 1.5f), dark, default(Vector3), false);    // gondola
        Models.Prim(PrimitiveType.Sphere, root.transform, new Vector3(3.6f, -Dia * .5f - .35f, 0), new Vector3(.9f, .8f, 1.4f), dark, default(Vector3), false);
        for (int i = 0; i < 4; i++)                                                                                                        // tail fins
        {
            float a = i * 90f + 45f;
            var fin = Models.Prim(PrimitiveType.Cube, root.transform, Vector3.zero, new Vector3(3.4f, 2.8f, .22f), i % 2 == 0 ? red : navy, new Vector3(a, 0, 0), false);
            fin.transform.localPosition = new Vector3(-Len * .5f + 1.6f, 0, 0);
            fin.transform.localRotation = Quaternion.Euler(a, 0, 0);
        }
        Models.Prim(PrimitiveType.Sphere, root.transform, new Vector3(-Len * .5f + .5f, 0, 0), new Vector3(1.6f, 1.6f, 1.6f), white, default(Vector3), false);

        // scrolling banner on the side the camera sees (-z)
        var tex = MakeStrip(out stripW);
        var sh = Shader.Find("Unlit/Texture");
        banner = sh != null ? new Material(sh) : Models.Mat(Color.white, tex);
        banner.mainTexture = tex;
        var go = new GameObject("Banner");
        go.transform.SetParent(root.transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = BannerMesh();
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = banner;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
        banner.mainTextureScale = new Vector2((float)Window / stripW, 1f);
    }

    /// <summary>A curved strip hugging the side of the envelope (the -z side, facing the camera) along most of its length.</summary>
    static Mesh BannerMesh()
    {
        const int cols = 48, rows = 4;
        float half = Len * .40f, h = half * 2f * 9f / Window, R = Dia * .5f;
        var v = new Vector3[(cols + 1) * (rows + 1)];
        var uv = new Vector2[v.Length];
        for (int i = 0; i <= cols; i++)
        {
            float u = i / (float)cols, x = (u - .5f) * 2f * half;
            float rad = R * Mathf.Sqrt(Mathf.Max(0f, 1f - (2f * x / Len) * (2f * x / Len)));    // envelope radius at x
            for (int j = 0; j <= rows; j++)
            {
                float t = j / (float)rows, y = (t - .5f) * h;
                float z = -Mathf.Sqrt(Mathf.Max(.01f, rad * rad - y * y)) * 1.012f;
                v[j * (cols + 1) + i] = new Vector3(x, y + .1f, z);
                uv[j * (cols + 1) + i] = new Vector2(u, t);
            }
        }
        var tri = new int[cols * rows * 6]; int k = 0;
        for (int j = 0; j < rows; j++)
            for (int i = 0; i < cols; i++)
            {
                int a = j * (cols + 1) + i, b = a + cols + 1;
                tri[k++] = a; tri[k++] = b; tri[k++] = a + 1;
                tri[k++] = a + 1; tri[k++] = b; tri[k++] = b + 1;
            }
        var m = new Mesh { vertices = v, uv = uv, triangles = tri };
        m.RecalculateBounds();
        return m;
    }

    static readonly string[] Font =
    {
        "A:01110,10001,10001,11111,10001,10001,10001", "B:11110,10001,10001,11110,10001,10001,11110",
        "C:01110,10001,10000,10000,10000,10001,01110", "E:11111,10000,10000,11110,10000,10000,11111",
        "G:01110,10001,10000,10111,10001,10001,01111", "I:01110,00100,00100,00100,00100,00100,01110",
        "K:10001,10010,10100,11000,10100,10010,10001", "L:10000,10000,10000,10000,10000,10000,11111",
        "M:10001,11011,10101,10101,10001,10001,10001", "N:10001,11001,10101,10011,10001,10001,10001",
        "O:01110,10001,10001,10001,10001,10001,01110", "R:11110,10001,10001,11110,10100,10010,10001",
        "S:01111,10000,10000,01110,00001,00001,11110", "T:11111,00100,00100,00100,00100,00100,00100",
        "V:10001,10001,10001,10001,10001,01010,00100", "W:10001,10001,10001,10101,10101,11011,10001",
        "6:00110,01000,10000,11110,10001,10001,01110", "4:00010,00110,01010,10010,11111,00010,00010",
    };

    static Texture2D MakeStrip(out int width)
    {
        string text = "";
        foreach (var l in Lines) text += l.ToUpper() + "      ";        // gap between the lines; the strip then loops
        width = text.Length * 6;
        const int H = 9;
        var bg = new Color32(16, 18, 40, 255);
        var on = new Color32(255, 190, 50, 255);
        var px = new Color32[width * H];
        for (int i = 0; i < px.Length; i++) px[i] = bg;
        for (int c = 0; c < text.Length; c++)
        {
            string rows = null;
            foreach (var g in Font) if (g[0] == text[c]) rows = g.Substring(2);
            if (rows == null) continue;
            var rs = rows.Split(',');
            for (int r = 0; r < 7; r++)
                for (int k = 0; k < 5; k++)
                    if (rs[r][k] == '1') px[(1 + (6 - r)) * width + c * 6 + k] = on;
        }
        var tex = new Texture2D(width, H, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
        tex.SetPixels32(px); tex.Apply(false, true);
        return tex;
    }

    /// <summary>camX / pf: where the camera and plane are, so the blimp stays in view up in the sky.</summary>
    public void Update(float camX, float pf, float t, float dt)
    {
        x += Speed * dt;
        if (x > Range) x = -Range;
        root.transform.position = new Vector3(camX + x, 13.5f + Mathf.Sin(t * .35f) * .5f, pf + 58f);
        root.transform.rotation = Quaternion.Euler(0, 0, Mathf.Sin(t * .27f) * 1.5f);
        var off = banner.mainTextureOffset;
        off.x = (t * ScrollPx / stripW) % 1f;                  // text runs right-to-left and wraps
        banner.mainTextureOffset = off;
    }
}
