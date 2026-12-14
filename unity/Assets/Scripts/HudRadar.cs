using System.Collections.Generic;
using UnityEngine;

// The radar: a north-up square of the city round the player, under the stars. Roads, blocks and
// the Nile from the phone map's data, the avenue's pavements and buildings, and blips for what
// matters: the mission (or the man who gives it), the delivery, the shops, weapons on the ground,
// police cars flashing and anyone fighting him. A mission, delivery or police blip off the edge
// is pinned to the border, pointing the way.
public partial class Hud
{
    const float RadarSize = 172f;
    const float RadarRange = 118f;          // metres across
    readonly List<Vector4> blips = new List<Vector4>();

    public static Rect RadarRect(Vector2 s) { return new Rect(s.x - RadarSize - 34f, 170f, RadarSize, RadarSize); }

    // The way to the mission's target (or the delivery) along the roads, as a yellow line on the
    // radar, like a sat-nav. It follows the same road graph the taxi drives, from the road nearest
    // him to the road nearest the target, then straight to the target. Worked out again a few
    // times a second; nothing is drawn when the target is close or there is none.
    List<Vector3> route = new List<Vector3>();
    float routeT;
    Vector3 routeGoal;
    bool routeOn;
    public int RouteCount { get { return routeOn ? route.Count : 0; } }
    public float RouteLength { get { return routeOn ? Elosta.TaxiNav.Length(route) : 0f; } }

    public void UpdateRoute(Vector3 from, bool force)
    {
        Vector3 goal;
        if (root == null || !root.RouteGoal(out goal)) { routeOn = false; return; }
        Vector2 d = new Vector2(goal.x - from.x, goal.z - from.z);
        if (d.magnitude < 22f) { routeOn = false; return; }
        if (!Application.isPlaying) force = true;   // the editor's frames: no clock runs
        if (!force && routeOn && Time.unscaledTime < routeT && (goal - routeGoal).sqrMagnitude < 1f) return;
        routeT = Time.unscaledTime + 0.4f;
        routeGoal = goal;
        route.Clear();
        route.Add(new Vector3(from.x, 0f, from.z));
        var mid = Elosta.TaxiNav.Route(from, goal, 0f);
        // the road route starts at the road nearest him; skip its first point if it is behind him
        route.AddRange(mid);
        route.Add(new Vector3(goal.x, 0f, goal.z));
        routeOn = true;
    }

    void DrawRoute(Mesh2 m2, Rect R, float cx, float cy, float pgx, float pgz, float sc, Vector3 from)
    {
        UpdateRoute(from, false);
        if (!routeOn || route.Count < 2) return;
        // a dot every 2 m, clipped to the radar: dark under, yellow on top
        for (int pass = 0; pass < 2; pass++)
        {
            float half = pass == 0 ? 3.2f : 1.9f;
            Color32 col = pass == 0 ? C(0f, 0f, 0f, 0.55f) : C(1f, 0.82f, 0.12f, 0.95f);
            for (int i = 1; i < route.Count; i++)
            {
                Vector3 a = route[i - 1], b = route[i];
                float len = new Vector2(b.x - a.x, b.z - a.z).magnitude;
                int n = Mathf.Max(1, Mathf.CeilToInt(len / 2f));
                for (int k = 0; k <= n; k++)
                {
                    Vector3 q = Vector3.Lerp(a, b, k / (float)n);
                    float x = cx + (q.x - pgx) * sc, y = cy + (-q.z - pgz) * sc;
                    if (x < R.x + half || x > R.xMax - half || y < R.y + half || y > R.yMax - half) continue;
                    m2.Rect(x - half, y - half, half * 2f, half * 2f, col);
                }
            }
        }
    }

    void DrawRadar(Mesh2 m2, Vector2 s)
    {
        if (root == null || root.player == null) return;
        var R = RadarRect(s);
        float sc = RadarSize / RadarRange;
        Transform tf = root.player.transform;
        if (root.player.mode == "car" && root.driveCar != null) tf = root.driveCar.transform;
        // Godot frame, as the map data is: x as is, z flipped
        float pgx = tf.position.x, pgz = -tf.position.z;
        float cx = R.x + R.width * 0.5f, cy = R.y + R.height * 0.5f;

        m2.Rect(R.x - 3f, R.y - 3f, R.width + 6f, R.height + 6f, C(0f, 0f, 0f, 0.55f));
        m2.Rect(R.x, R.y, R.width, R.height, C(0.11f, 0.13f, 0.12f, 0.88f));

        System.Action<float, float, float, float, Color32> rect = (x0, z0, w, d, col) =>
        {
            float ax = cx + (x0 - pgx) * sc, ay = cy + (z0 - pgz) * sc;
            float bx = ax + w * sc, by = ay + d * sc;
            ax = Mathf.Max(ax, R.x); ay = Mathf.Max(ay, R.y);
            bx = Mathf.Min(bx, R.xMax); by = Mathf.Min(by, R.yMax);
            if (bx > ax && by > ay) m2.Rect(ax, ay, bx - ax, by - ay, col);
        };
        foreach (var w in CityMapData.water) rect(w[0], w[1], w[2], w[3], C(0.14f, 0.30f, 0.40f));
        foreach (var b in CityMapData.blocks) rect(b[0], b[1], b[2], b[3], C(0.26f, 0.30f, 0.27f));
        // the avenue's two rows of buildings and its pavements
        rect(-21f, -72f, 12f, 144f, C(0.26f, 0.30f, 0.27f));
        rect(9f, -72f, 12f, 144f, C(0.26f, 0.30f, 0.27f));
        rect(-9f, -72f, 3f, 144f, C(0.38f, 0.38f, 0.36f));
        rect(6f, -72f, 3f, 144f, C(0.38f, 0.38f, 0.36f));
        foreach (var r in CityMapData.roads) rect(r[0], r[1], r[2], r[3], C(0.56f, 0.56f, 0.58f));
        // the pyramids, the Sphinx and the tower, where the models stand
        DrawLandmarks(m2, (gx, gz) => new Vector2(cx + (gx - pgx) * sc, cy + (gz - pgz) * sc), sc, R);

        DrawRoute(m2, R, cx, cy, pgx, pgz, sc, tf.position);

        blips.Clear();
        root.RadarBlips(blips);
        float t = Time.unscaledTime;
        foreach (var bl in blips)
        {
            int kind = (int)bl.z;
            float bx = cx + (bl.x - pgx) * sc, by = cy + (-bl.y - pgz) * sc;
            bool pin = kind == 0 || kind == 1 || kind == 2 || kind == 6;
            bool outside = bx < R.x + 6f || bx > R.xMax - 6f || by < R.y + 6f || by > R.yMax - 6f;
            if (outside)
            {
                if (!pin) continue;
                // pinned to the border along the line from the centre
                float dx = bx - cx, dy = by - cy;
                float k = Mathf.Min((R.width * 0.5f - 7f) / Mathf.Max(0.001f, Mathf.Abs(dx)), (R.height * 0.5f - 7f) / Mathf.Max(0.001f, Mathf.Abs(dy)));
                bx = cx + dx * k; by = cy + dy * k;
            }
            switch (kind)
            {
                case 0:   // the mission's target
                    m2.Circle(bx, by, 8f, C(0, 0, 0, 0.7f));
                    m2.Circle(bx, by, 6f, C(1f, 0.85f, 0.15f));
                    break;
                case 1:   // the man with the next mission
                    m2.Circle(bx, by, 9f, C(0, 0, 0, 0.7f));
                    m2.Circle(bx, by, 7f, C(1f, 0.85f, 0.15f));
                    m2.Text(bx - 8f, by + 6f, "!", 17, C(0.2f, 0.1f, 0f), 1, 16f);
                    break;
                case 2:   // the delivery
                    m2.Circle(bx, by, 8f, C(0, 0, 0, 0.7f));
                    m2.Circle(bx, by, 6f, C(1f, 0.55f, 0.1f));
                    break;
                case 3:   // a shop or service
                    m2.Circle(bx, by, 5f, C(0, 0, 0, 0.6f));
                    m2.Circle(bx, by, 3.6f, C(0.35f, 0.9f, 0.45f));
                    break;
                case 4:   // a weapon on the ground
                    m2.Circle(bx, by, 3.2f, C(1f, 1f, 1f, 0.9f));
                    break;
                case 5:   // the gun shop
                    m2.Rect(bx - 5f, by - 5f, 10f, 10f, C(0, 0, 0, 0.7f));
                    m2.Rect(bx - 3.6f, by - 3.6f, 7.2f, 7.2f, C(0.9f, 0.2f, 0.15f));
                    break;
                case 6:   // a police car, flashing
                    bool red = Mathf.Repeat(t * 3f, 1f) < 0.5f;
                    m2.Circle(bx, by, 6f, C(0, 0, 0, 0.6f));
                    m2.Circle(bx, by, 4.6f, red ? C(1f, 0.2f, 0.2f) : C(0.3f, 0.5f, 1f));
                    break;
                case 7:   // somebody after him
                    m2.Circle(bx, by, 3.6f, C(1f, 0.25f, 0.2f));
                    break;
            }
        }

        // him: an arrow along his facing
        Vector3 fw = tf.forward;
        float fx = fw.x, fz = -fw.z;
        float fl = Mathf.Sqrt(fx * fx + fz * fz);
        if (fl > 0.0001f) { fx /= fl; fz /= fl; } else { fx = 0f; fz = -1f; }
        float px = -fz, pz = fx;
        m2.Poly(new[] {
            new Vector2(cx + fx * 10f, cy + fz * 10f),
            new Vector2(cx - fx * 6f + px * 6.5f, cy - fz * 6f + pz * 6.5f),
            new Vector2(cx - fx * 6f - px * 6.5f, cy - fz * 6f - pz * 6.5f) }, C(1f, 1f, 1f));
        m2.RectOutline(R.x, R.y, R.width, R.height, 2f, C(1f, 1f, 1f, 0.35f));
        // north
        m2.Text(R.x + 4f, R.y + 18f, "ش", 15, C(1f, 1f, 1f, 0.7f), 0, 20f);
    }
}
