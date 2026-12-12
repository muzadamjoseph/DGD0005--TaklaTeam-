// Gato: Fish Grab - fonts, pictures and colours of every screen (IMGUI), in one place so they all match.
// Everything is drawn as if the screen were 1280 x 720 and then scaled, so the layout is the same on every monitor.
using System.Collections.Generic;
using UnityEngine;

public class UiSkin : MonoBehaviour
{
    public static UiSkin I;
    public const float H = 720f;

    [Header("Fonts")]
    public Font anton;      // win headline
    public Font bangers;    // STUNNED, SAFE, READY
    public Font digits;     // RTT, scores, join code
    public Font oswald;     // labels, key caps, buttons
    public Font roboto;     // messages, feed, errors

    [Header("Pictures (9-slice frames)")]
    public Texture2D panel, button, keycap, hitburst, winBanner, cooldown;

    public static readonly Color Gold = Hex("#E3A900"), Cyan = Hex("#00E8E8"), Slate = Hex("#455663"),
                                 Red = Hex("#FF6A3D"), Text = Hex("#E8E2D6"), Dim = Hex("#8C939A");

    private void Awake() => I = this;

    public static Color Hex(string h) { ColorUtility.TryParseHtmlString(h, out Color c); return c; }
    public static string Rgb(Color c) => ColorUtility.ToHtmlStringRGB(c);

    /// Call at the start of OnGUI. Returns the width of the 720-high virtual screen.
    public static float Begin()
    {
        float s = Screen.height / H;
        GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
        return Screen.width / s;
    }

    /// Screen pixels (for example from WorldToScreenPoint) to the virtual 720-high screen.
    public static Vector2 FromScreen(Vector3 sp) => new Vector2(sp.x, Screen.height - sp.y) * (H / Screen.height);

    // ---------- text ----------

    private static readonly Dictionary<long, GUIStyle> Styles = new Dictionary<long, GUIStyle>();

    public static GUIStyle Txt(Font f, int size, TextAnchor a = TextAnchor.MiddleLeft, bool wrap = false)
    {
        long key = ((long)(f != null ? f.GetInstanceID() : 0) << 20) ^ (size << 8) ^ ((int)a << 1) ^ (wrap ? 1 : 0);
        if (!Styles.TryGetValue(key, out GUIStyle s))
        {
            s = new GUIStyle(GUI.skin.label) { font = f, fontSize = size, alignment = a, richText = true, wordWrap = wrap, clipping = TextClipping.Overflow };
            s.normal.textColor = Color.white;   // the colour comes from GUI.color (see Shadow)
            Styles[key] = s;
        }
        return s;
    }

    /// Text with a dark drop shadow, so it reads on the busy background.
    public static void Shadow(Rect r, string text, GUIStyle s, Color c, float off = 2f)
    {
        Color old = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.85f * c.a);
        GUI.Label(new Rect(r.x + off, r.y + off, r.width, r.height), text, s);
        GUI.color = c;
        GUI.Label(r, text, s);
        GUI.color = old;
    }

    // ---------- frames ----------

    private static GUIStyle _panel, _button, _key, _trough, _banner;

    private static GUIStyle Frame(Texture2D t, int l, int r, int top, int bottom)
    {
        GUIStyle s = new GUIStyle { border = new RectOffset(l, r, top, bottom) };
        s.normal.background = t;
        return s;
    }

    public static void Panel(Rect r, float alpha = 1f) => Draw(r, ref _panel, I?.panel, 24, 24, 24, 24, alpha);
    public static void Key(Rect r, float alpha = 1f) => Draw(r, ref _key, I?.keycap, 10, 10, 10, 10, alpha);
    public static void Trough(Rect r) => Draw(r, ref _trough, I?.cooldown, 6, 6, 6, 6, 1f);
    public static void Banner(Rect r, Color tint) => Draw(r, ref _banner, I?.winBanner, 48, 48, 16, 16, 1f, tint);

    private static void Draw(Rect r, ref GUIStyle s, Texture2D t, int l, int rr, int top, int bottom, float alpha, Color? tint = null)
    {
        if (Event.current.type != EventType.Repaint) return;
        Color old = GUI.color;
        GUI.color = (tint ?? Color.white) * new Color(1f, 1f, 1f, alpha);
        if (t == null) GUI.Box(r, GUIContent.none);            // no picture: Unity's grey box
        else
        {
            if (s == null) s = Frame(t, l, rr, top, bottom);
            s.Draw(r, false, false, false, false);
        }
        GUI.color = old;
    }

    public static bool Button(Rect r, string label, int size = 16)
    {
        if (_button == null && I != null && I.button != null)
        {
            _button = Frame(I.button, 12, 12, 12, 12);
            _button.hover.background = _button.active.background = I.button;
            _button.font = I.oswald;
            _button.alignment = TextAnchor.MiddleCenter;
            _button.normal.textColor = Text;
            _button.hover.textColor = Cyan;
            _button.active.textColor = Gold;
        }
        GUIStyle s = _button ?? GUI.skin.button;
        s.fontSize = size;
        return GUI.Button(r, label, s);
    }

    /// One key cap with its letters, then a short label after it. Returns the x where the next thing can start.
    public static float KeyHint(float x, float y, string key, string label, bool test = false)
    {
        GUIStyle kf = Txt(I?.oswald, test ? 12 : 14, TextAnchor.MiddleCenter);
        float kw = Mathf.Max(test ? 28f : 34f, kf.CalcSize(new GUIContent(key)).x + 14f);
        float kh = test ? 22f : 28f;
        Rect k = new Rect(x, y - kh / 2f, kw, kh);
        Key(k, test ? 0.85f : 1f);
        Shadow(k, key, kf, Text, 1f);
        GUIStyle lf = Txt(I?.oswald, test ? 12 : 14);
        float lw = lf.CalcSize(new GUIContent(label)).x;
        Shadow(new Rect(k.xMax + 5f, y - 12f, lw + 4f, 24f), label, lf, test ? Dim : Text, 1f);
        return k.xMax + 5f + lw + (test ? 12f : 18f);
    }
}
