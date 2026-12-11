using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable] public class GlyphData { public string key; public int x, y, w, h, left, top; public float adv; }
[Serializable] public class GlyphRef { public string id; public float adv, xo, yo; }
[Serializable] public class RunData { public string s; public string f; public GlyphRef[] g; }
[Serializable] public class AtlasData { public int refSize, w, h; public float wu, wv; public GlyphData[] glyphs; public RunData[] runs; }

public static class UiAtlas
{
    public static AtlasData D;
    public static Dictionary<string, GlyphData> Glyphs;
    public static Dictionary<string, GlyphRef[]> Runs;
    public static Texture2D Tex;

    public static void Load()
    {
        if (D != null) return;
        var ta = Resources.Load<TextAsset>("UiAtlas");
        if (ta == null) { Debug.LogError("UiAtlas.json missing"); return; }
        D = JsonUtility.FromJson<AtlasData>(ta.text);
        Glyphs = new Dictionary<string, GlyphData>(D.glyphs.Length);
        foreach (var g in D.glyphs) Glyphs[g.key] = g;
        Runs = new Dictionary<string, GlyphRef[]>(D.runs.Length);
        foreach (var r in D.runs) Runs[r.s] = r.g;
        Tex = Resources.Load<Texture2D>("UiAtlasTex");
        if (Tex == null) Debug.LogError("UiAtlasTex.png missing");
    }
}

// Immediate-mode UI mesh in Godot canvas units (origin top-left, y down).
// The mesh is emitted in world units for an orthographic camera covering the screen in pixels.
public class Mesh2
{
    public List<Vector3> v = new List<Vector3>();
    public List<Color32> c = new List<Color32>();
    public List<Vector2> uv = new List<Vector2>();
    public List<int> t = new List<int>();

    float sc, ox, oy;
    static readonly List<GlyphRef> tmp = new List<GlyphRef>();
    static readonly List<string> missing = new List<string>();

    public Mesh2(float uiScale, float screenW, float screenH)
    {
        sc = uiScale; ox = -screenW * 0.5f; oy = screenH * 0.5f;
        UiAtlas.Load();
    }

    public void Clear() { v.Clear(); c.Clear(); uv.Clear(); t.Clear(); }

    int AddVert(float x, float y, float u, float vv, Color32 col)
    {
        v.Add(new Vector3(x * sc + ox, oy - y * sc, 0f));
        uv.Add(new Vector2(u, vv));
        // the HUD colours were authored in gamma space, as Godot draws them; in a linear project the
        // same numbers would come out darker, so they are converted once, here, on the way in
        c.Add((Color32)(((Color)col).linear));
        return v.Count - 1;
    }

    void Tri(int a, int b, int cc) { t.Add(a); t.Add(b); t.Add(cc); }

    // white texel of the atlas, used by every untextured shape
    float WU { get { return UiAtlas.D.wu; } }
    float WV { get { return UiAtlas.D.wv; } }

    public void Quad(float x, float y, float w, float h, Color32 col)
    {
        QuadUV(x, y, w, h, WU, WV, WU, WV, col);
    }

    public void QuadUV(float x, float y, float w, float h, float u0, float v0, float u1, float v1, Color32 col)
    {
        int a = AddVert(x, y, u0, v1, col);
        int b = AddVert(x + w, y, u1, v1, col);
        int cc = AddVert(x + w, y + h, u1, v0, col);
        int d = AddVert(x, y + h, u0, v0, col);
        Tri(a, b, cc); Tri(a, cc, d);
    }

    public void Rect(float x, float y, float w, float h, Color32 col)
    {
        if (w <= 0f || h <= 0f) return;
        Quad(x, y, w, h, col);
    }

    // the same from top to bottom
    public void RectV(float x, float y, float w, float h, Color32 top, Color32 bottom)
    {
        if (w <= 0f || h <= 0f) return;
        int a = AddVert(x, y, WU, WV, top);
        int b = AddVert(x + w, y, WU, WV, top);
        int cc = AddVert(x + w, y + h, WU, WV, bottom);
        int d = AddVert(x, y + h, WU, WV, bottom);
        Tri(a, b, cc); Tri(a, cc, d);
    }

    // a rectangle shaded from one colour on the left to another on the right (smooth, no bands)
    public void RectH(float x, float y, float w, float h, Color32 left, Color32 right)
    {
        if (w <= 0f || h <= 0f) return;
        int a = AddVert(x, y, WU, WV, left);
        int b = AddVert(x + w, y, WU, WV, right);
        int cc = AddVert(x + w, y + h, WU, WV, right);
        int d = AddVert(x, y + h, WU, WV, left);
        Tri(a, b, cc); Tri(a, cc, d);
    }

    public void RectOutline(float x, float y, float w, float h, float th, Color32 col)
    {
        Rect(x, y, w, th, col); Rect(x, y + h - th, w, th, col);
        Rect(x, y + th, th, h - 2 * th, col); Rect(x + w - th, y + th, th, h - 2 * th, col);
    }

    public void Circle(float cx, float cy, float r, Color32 col, int seg = 48)
    {
        int centre = AddVert(cx, cy, WU, WV, col);
        int first = v.Count;
        for (int i = 0; i <= seg; i++)
        {
            float a = i * Mathf.PI * 2f / seg;
            AddVert(cx + Mathf.Cos(a) * r, cy + Mathf.Sin(a) * r, WU, WV, col);
        }
        for (int i = 0; i < seg; i++) Tri(centre, first + i, first + i + 1);
    }

    public void Arc(float cx, float cy, float r, float th, Color32 col, int seg = 48)
    {
        int first = v.Count;
        float r0 = r - th * 0.5f, r1 = r + th * 0.5f;
        for (int i = 0; i <= seg; i++)
        {
            float a = i * Mathf.PI * 2f / seg;
            float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
            AddVert(cx + ca * r0, cy + sa * r0, WU, WV, col);
            AddVert(cx + ca * r1, cy + sa * r1, WU, WV, col);
        }
        for (int i = 0; i < seg; i++)
        {
            int a0 = first + i * 2, a1 = a0 + 1, b0 = a0 + 2, b1 = a0 + 3;
            Tri(a0, b0, b1); Tri(a0, b1, a1);
        }
    }

    // Godot draw_colored_polygon equivalent: fan from the centroid (all game polygons are star shaped)
    public void Poly(Vector2[] pts, Color32 col)
    {
        if (pts == null || pts.Length < 3) return;
        Vector2 ctr = Vector2.zero;
        for (int i = 0; i < pts.Length; i++) ctr += pts[i];
        ctr /= pts.Length;
        int centre = AddVert(ctr.x, ctr.y, WU, WV, col);
        int first = v.Count;
        for (int i = 0; i < pts.Length; i++) AddVert(pts[i].x, pts[i].y, WU, WV, col);
        for (int i = 0; i < pts.Length; i++) Tri(centre, first + i, first + (i + 1) % pts.Length);
    }

    // ---------- text ----------

    static bool IsArLetter(char ch)
    {
        return (ch >= 0x0621 && ch <= 0x0652) || (ch >= 0x0671 && ch <= 0x06D3) || ch == 0x0640;
    }

    struct Tok { public string s; public bool ar; }

    static List<Tok> Tokens(string s)
    {
        var list = new List<Tok>();
        int i = 0;
        while (i < s.Length)
        {
            char ch = s[i];
            int j = i;
            if (ch == ' ') { list.Add(new Tok { s = " ", ar = false }); i++; continue; }
            if (IsArLetter(ch))
            {
                while (j < s.Length && IsArLetter(s[j])) j++;
                list.Add(new Tok { s = s.Substring(i, j - i), ar = true });
            }
            else
            {
                while (j < s.Length && s[j] != ' ' && !IsArLetter(s[j])) j++;
                list.Add(new Tok { s = s.Substring(i, j - i), ar = false });
            }
            i = j;
        }
        bool rtl = false;
        for (int k = 0; k < list.Count; k++) if (list[k].ar) { rtl = true; break; }
        if (rtl) list.Reverse();
        return list;
    }

    static void AddChar(List<GlyphRef> outp, char ch)
    {
        GlyphRef[] g;
        if (UiAtlas.Runs.TryGetValue(ch.ToString(), out g)) outp.AddRange(g);
        else outp.Add(new GlyphRef { id = null, adv = UiAtlas.D.refSize * 0.3f });
    }

    static List<GlyphRef> GlyphsFor(Tok t)
    {
        tmp.Clear();
        if (t.ar)
        {
            GlyphRef[] g;
            if (UiAtlas.Runs.TryGetValue(t.s, out g)) tmp.AddRange(g);
            else
            {
                if (!missing.Contains(t.s)) { missing.Add(t.s); Debug.LogWarning("UI: unshaped arabic run [" + t.s + "]"); }
                for (int i = 0; i < t.s.Length; i++) AddChar(tmp, t.s[i]);
            }
        }
        else for (int i = 0; i < t.s.Length; i++) AddChar(tmp, t.s[i]);
        return tmp;
    }

    public static float TextWidth(string s, float size)
    {
        if (string.IsNullOrEmpty(s) || UiAtlas.D == null) return 0f;
        float k = size / UiAtlas.D.refSize, w = 0f;
        var toks = Tokens(s);
        for (int i = 0; i < toks.Count; i++)
        {
            var gl = GlyphsFor(toks[i]);
            for (int j = 0; j < gl.Count; j++) w += gl[j].adv * k;
        }
        return w;
    }

    // align: 0 left, 1 centre, 2 right, measured inside [x, x+width]
    public void Text(float x, float baseline, string s, float size, Color32 col, int align = 0, float width = 0f)
    {
        if (string.IsNullOrEmpty(s) || UiAtlas.D == null) return;
        float k = size / UiAtlas.D.refSize;
        if (align != 0)
        {
            float tw = TextWidth(s, size);
            if (align == 1) x += (width - tw) * 0.5f;
            else x += width - tw;
        }
        var toks = Tokens(s);
        float aw = UiAtlas.D.w, ah = UiAtlas.D.h;
        for (int i = 0; i < toks.Count; i++)
        {
            var gl = GlyphsFor(toks[i]);
            for (int j = 0; j < gl.Count; j++)
            {
                var g = gl[j];
                if (g.id != null)
                {
                    GlyphData gd;
                    if (UiAtlas.Glyphs.TryGetValue(g.id, out gd) && gd.w > 0 && gd.h > 0)
                    {
                        float gw = gd.w * k, gh = gd.h * k;
                        float dx = x + (gd.left + g.xo) * k;
                        float dy = baseline - (gd.top - g.yo) * k;
                        float u0 = gd.x / aw, u1 = (gd.x + gd.w) / aw;
                        float v1 = 1f - gd.y / ah, v0 = 1f - (gd.y + gd.h) / ah;
                        QuadUV(dx, dy, gw, gh, u0, v0, u1, v1, col);
                    }
                }
                x += g.adv * k;
            }
        }
    }
}
