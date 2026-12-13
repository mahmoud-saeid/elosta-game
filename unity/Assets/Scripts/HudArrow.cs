using System.Collections.Generic;
using UnityEngine;

// The way to the mission's target: an arrow under the mission panels that turns with the camera,
// pointing where the target lies on the ground, with the distance under it. It hides once he is
// at the target, so it never points at his own feet.
public partial class Hud
{
    void DrawTargetArrow(Mesh2 m2, Vector2 s, float y)
    {
        if (root == null || root.player == null) return;
        var ms = root.missions != null ? root.missions : Elosta.MissionSystem.I;
        if (ms == null || ms.state != "active" || !ms.hasTarget) return;
        Transform tf = root.player.transform;
        if (root.player.mode == "car" && root.driveCar != null) tf = root.driveCar.transform;
        Vector3 to = ms.target - tf.position; to.y = 0f;
        float dist = to.magnitude;
        if (dist < 7f) return;
        Vector3 fw = root.gameCam != null ? root.gameCam.transform.forward : tf.forward;
        fw.y = 0f;
        if (fw.sqrMagnitude < 0.0001f) fw = Vector3.forward;
        float a = Vector3.SignedAngle(fw.normalized, to / dist, Vector3.up) * Mathf.Deg2Rad;
        float cx = s.x * 0.5f, cy = y + 40f;
        // a dark disc with a gold rim, the arrow on it
        m2.Circle(cx, cy, 38f, C(0f, 0f, 0f, 0.62f));
        m2.Circle(cx, cy, 34f, C(0.08f, 0.08f, 0.06f, 0.55f));
        float dx = Mathf.Sin(a), dy = -Mathf.Cos(a);   // screen up is the camera's forward
        float px = -dy, py = dx;
        float pulse = 1f + 0.06f * Mathf.Sin(Time.unscaledTime * 5f);
        float L = 27f * pulse, W = 17f * pulse;
        Color32 gold = C(1f, 0.82f, 0.2f);
        // the head
        m2.Poly(new[] {
            new Vector2(cx + dx * L, cy + dy * L),
            new Vector2(cx + px * W - dx * 2f, cy + py * W - dy * 2f),
            new Vector2(cx - px * W - dx * 2f, cy - py * W - dy * 2f) }, gold);
        // the shaft
        float sw = 6.5f;
        m2.Poly(new[] {
            new Vector2(cx + px * sw, cy + py * sw),
            new Vector2(cx - px * sw, cy - py * sw),
            new Vector2(cx - px * sw - dx * 22f, cy - py * sw - dy * 22f),
            new Vector2(cx + px * sw - dx * 22f, cy + py * sw - dy * 22f) }, gold);
        string d = dist >= 1000f ? ArNum(Mathf.RoundToInt(dist / 100f) / 10) + "." + ArNum(Mathf.RoundToInt(dist / 100f) % 10) + " كم"
                                 : ArNum(Mathf.RoundToInt(dist / 5f) * 5) + " م";
        float tw = Mesh2.TextWidth(d, 20) + 22f;
        m2.Rect(cx - tw * 0.5f, cy + 42f, tw, 28f, C(0f, 0f, 0f, 0.6f));
        m2.Text(cx - tw * 0.5f, cy + 63f, d, 20, C(1f, 0.95f, 0.8f), 1, tw);
    }

    // Cut a convex shape to a rectangle (Sutherland-Hodgman), so a landmark half off the
    // radar's edge still shows its inside half.
    static List<Vector2> ClipToRect(List<Vector2> pts, Rect r)
    {
        for (int e = 0; e < 4 && pts.Count > 0; e++)
        {
            var outp = new List<Vector2>();
            for (int i = 0; i < pts.Count; i++)
            {
                Vector2 a = pts[i], b = pts[(i + 1) % pts.Count];
                bool ina = InEdge(a, r, e), inb = InEdge(b, r, e);
                if (ina) outp.Add(a);
                if (ina != inb) outp.Add(EdgeCut(a, b, r, e));
            }
            pts = outp;
        }
        return pts;
    }

    static bool InEdge(Vector2 p, Rect r, int e)
    {
        switch (e)
        {
            case 0: return p.x >= r.xMin;
            case 1: return p.x <= r.xMax;
            case 2: return p.y >= r.yMin;
            default: return p.y <= r.yMax;
        }
    }

    static Vector2 EdgeCut(Vector2 a, Vector2 b, Rect r, int e)
    {
        float t;
        if (e == 0) t = (r.xMin - a.x) / (b.x - a.x);
        else if (e == 1) t = (r.xMax - a.x) / (b.x - a.x);
        else if (e == 2) t = (r.yMin - a.y) / (b.y - a.y);
        else t = (r.yMax - a.y) / (b.y - a.y);
        return Vector2.Lerp(a, b, t);
    }

    static void ClippedPoly(Mesh2 m2, Rect clip, Color32 col, params Vector2[] pts)
    {
        var c = ClipToRect(new List<Vector2>(pts), clip);
        if (c.Count >= 3) m2.Poly(c.ToArray(), col);
    }

    // A pyramid seen from above: its four faces in the sun's shades, apex in the middle.
    static void DrawPyramidTop(Mesh2 m2, Rect clip, float cx, float cy, float h)
    {
        Vector2 c = new Vector2(cx, cy);
        Vector2 nw = new Vector2(cx - h, cy - h), ne = new Vector2(cx + h, cy - h);
        Vector2 se = new Vector2(cx + h, cy + h), sw = new Vector2(cx - h, cy + h);
        ClippedPoly(m2, clip, C(0.93f, 0.82f, 0.58f), nw, ne, c);
        ClippedPoly(m2, clip, C(0.84f, 0.72f, 0.50f), ne, se, c);
        ClippedPoly(m2, clip, C(0.66f, 0.55f, 0.38f), se, sw, c);
        ClippedPoly(m2, clip, C(0.76f, 0.64f, 0.44f), sw, nw, c);
    }

    // The landmarks on a map: toMap turns Godot (x, z) into the map's pixels, k is pixels a metre,
    // and clip is the map's rectangle; whatever crosses its edge is cut there.
    static void DrawLandmarks(Mesh2 m2, System.Func<float, float, Vector2> toMap, float k, Rect clip)
    {
        var sx = CityMapData.sphinx;
        Vector2 sp = toMap(sx[0], sx[1]);
        float hx = sx[2] * k, hz = sx[3] * k;
        ClippedPoly(m2, clip, C(0.72f, 0.60f, 0.42f),
            new Vector2(sp.x - hx, sp.y - hz), new Vector2(sp.x + hx, sp.y - hz),
            new Vector2(sp.x + hx, sp.y + hz), new Vector2(sp.x - hx, sp.y + hz));
        // its head, at the east end
        float hr = Mathf.Max(2f, hz * 0.8f);
        Vector2 hp = new Vector2(sp.x + hx - hz * 0.5f, sp.y);
        if (clip.Contains(hp - Vector2.one * hr) && clip.Contains(hp + Vector2.one * hr))
            m2.Circle(hp.x, hp.y, hr, C(0.86f, 0.75f, 0.54f), 16);
        foreach (var p in CityMapData.pyramids)
        {
            Vector2 c = toMap(p[0], p[1]);
            DrawPyramidTop(m2, clip, c.x, c.y, p[2] * k);
        }
        Vector2 t = toMap(CityMapData.tower[0], CityMapData.tower[1]);
        float tr = Mathf.Max(4f, 6.5f * k);
        if (clip.Contains(t - Vector2.one * (tr + 2f)) && clip.Contains(t + Vector2.one * (tr + 2f)))
        {
            m2.Circle(t.x, t.y, tr + 2f, C(0f, 0f, 0f, 0.6f), 24);
            m2.Circle(t.x, t.y, tr, C(0.95f, 0.62f, 0.22f), 24);
            m2.Circle(t.x, t.y, tr * 0.45f, C(1f, 0.9f, 0.7f), 16);
        }
    }
}
