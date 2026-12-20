using UnityEngine;

/// <summary>Tiny IMGUI helpers. Everything is laid out on a virtual screen that is 600 units tall.</summary>
public static class Ui
{
    public const float H = 600f;
    public static float W = 800f, Scale = 1f;
    static GUIStyle ls;

    // C64 palette
    public static readonly Color White = Color.white, Yellow = new Color32(0xB8, 0xC7, 0x6F, 255),
        Cyan = new Color32(0x70, 0xA4, 0xB2, 255), LGreen = new Color32(0x9A, 0xD2, 0x84, 255),
        LRed = new Color32(0x9A, 0x67, 0x59, 255), Red = new Color32(0xC8, 0x50, 0x40, 255),
        Blue = new Color32(0x35, 0x28, 0x79, 255), LBlue = new Color32(0x6C, 0x5E, 0xB5, 255),
        Grey = new Color32(0x6C, 0x6C, 0x6C, 255), DGrey = new Color32(0x30, 0x30, 0x30, 255),
        Black = Color.black;

    public static void Begin()
    {
        Scale = Screen.height / H;
        W = Screen.width / Scale;
        GUI.matrix = Matrix4x4.Scale(new Vector3(Scale, Scale, 1f));
        if (ls == null)
        {
            ls = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, wordWrap = false, richText = false, clipping = TextClipping.Overflow };
#if UNITY_ANDROID || UNITY_IOS
            ls.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");     // phones have no Consolas
#else
            try { ls.font = Font.CreateDynamicFontFromOSFont(new[] { "Consolas", "Courier New", "Lucida Console" }, 32); } catch { }
#endif
        }
    }

    public static void Box(Rect r, Color c)
    {
        var o = GUI.color;
        GUI.color = c;
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = o;
    }

    public static void Frame(Rect r, Color c, float t = 2)
    {
        Box(new Rect(r.x, r.y, r.width, t), c);
        Box(new Rect(r.x, r.yMax - t, r.width, t), c);
        Box(new Rect(r.x, r.y, t, r.height), c);
        Box(new Rect(r.xMax - t, r.y, t, r.height), c);
    }

    public static void Text(string s, Rect r, int size, Color c, TextAnchor a = TextAnchor.UpperLeft, bool shadow = true)
    {
        ls.fontSize = size;
        ls.alignment = a;
        if (shadow)
        {
            ls.normal.textColor = Color.black;
            float o = Mathf.Max(1f, size / 14f);
            GUI.Label(new Rect(r.x + o, r.y + o, r.width, r.height), s, ls);
        }
        ls.normal.textColor = c;
        GUI.Label(r, s, ls);
    }

    public static void Text(string s, float x, float y, int size, Color c)
    {
        Text(s, new Rect(x, y, 900, size * 1.5f), size, c);
    }

    public static void TextC(string s, float y, int size, Color c)
    {
        Text(s, new Rect(0, y, W, size * 1.5f), size, c, TextAnchor.UpperCenter);
    }

    public static bool Click(Rect r) { return GUI.Button(r, GUIContent.none, GUIStyle.none); }
    public static bool Hover(Rect r) { return r.Contains(Event.current.mousePosition); }
}
