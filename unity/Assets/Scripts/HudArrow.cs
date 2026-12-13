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

    // A pyramid seen from above: its four faces in the sun's shades, apex in the middle.
    static void DrawPyramidTop(Mesh2 m2, float cx, float cy, float h)
    {
        Vector2 c = new Vector2(cx, cy);
        Vector2 nw = new Vector2(cx - h, cy - h), ne = new Vector2(cx + h, cy - h);
        Vector2 se = new Vector2(cx + h, cy + h), sw = new Vector2(cx - h, cy + h);
        m2.Poly(new[] { nw, ne, c }, C(0.93f, 0.82f, 0.58f));
        m2.Poly(new[] { ne, se, c }, C(0.84f, 0.72f, 0.50f));
        m2.Poly(new[] { se, sw, c }, C(0.66f, 0.55f, 0.38f));
        m2.Poly(new[] { sw, nw, c }, C(0.76f, 0.64f, 0.44f));
    }

    // The landmarks on a map: toMap turns Godot (x, z) into the map's pixels, k is pixels a metre.
    // inside says whether a pixel rectangle lies wholly inside the map, as the faces are not clipped.
    static void DrawLandmarks(Mesh2 m2, System.Func<float, float, Vector2> toMap, float k, System.Func<Rect, bool> inside)
    {
        var sx = CityMapData.sphinx;
        Vector2 sp = toMap(sx[0], sx[1]);
        var sr = new Rect(sp.x - sx[2] * k, sp.y - sx[3] * k, sx[2] * 2f * k, sx[3] * 2f * k);
        if (inside(sr))
        {
            m2.Rect(sr.x, sr.y, sr.width, sr.height, C(0.72f, 0.60f, 0.42f));
            // its head, at the east end
            m2.Circle(sr.xMax - sx[3] * k * 0.5f, sp.y, Mathf.Max(2f, sx[3] * k * 0.8f), C(0.86f, 0.75f, 0.54f), 16);
        }
        foreach (var p in CityMapData.pyramids)
        {
            Vector2 c = toMap(p[0], p[1]);
            float h = p[2] * k;
            var r = new Rect(c.x - h, c.y - h, 2f * h, 2f * h);
            if (inside(r)) DrawPyramidTop(m2, c.x, c.y, h);
        }
        Vector2 t = toMap(CityMapData.tower[0], CityMapData.tower[1]);
        float tr = Mathf.Max(4f, 6.5f * k);
        if (inside(new Rect(t.x - tr, t.y - tr, 2f * tr, 2f * tr)))
        {
            m2.Circle(t.x, t.y, tr + 2f, C(0f, 0f, 0f, 0.6f), 24);
            m2.Circle(t.x, t.y, tr, C(0.95f, 0.62f, 0.22f), 24);
            m2.Circle(t.x, t.y, tr * 0.45f, C(1f, 0.9f, 0.7f), 16);
        }
    }
}
