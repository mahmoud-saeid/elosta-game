using System.Collections.Generic;
using UnityEngine;

// Port of the phone screens in hud.gd: home, map, camera, taxi, album, messages, settings.
// Same panel, rows, colours, strings and hit tests as draw_phone and phone_tap.
public partial class Hud
{
    public Texture2D photoTex;
    public int photoN;
    public string taxiState = "";
    public Elosta.GameRoot root;

    public struct Pin { public string name; public float x, z; public Color col; public bool big; }
    public List<Pin> pins = new List<Pin>();

    struct Row { public Rect rc; public string key; public string label; public string sub; }

    static Color32 CC(Color c) { return c; }

    // pf() in hud.gd
    Rect PF(Vector2 s)
    {
        float w = 380f;
        float h = Mathf.Min(s.y - 80f, 620f);
        return new Rect(s.x * 0.5f - w * 0.5f, s.y * 0.5f - h * 0.5f, w, h);
    }

    // phead() in hud.gd
    Rect PHead(Mesh2 m2, Vector2 s, string title, string sub)
    {
        Rect r = PF(s);
        m2.Rect(r.x - 8f, r.y - 8f, r.width + 16f, r.height + 16f, C(0.05f, 0.05f, 0.06f));
        m2.Rect(r.x, r.y, r.width, r.height, C(0.10f, 0.11f, 0.14f));
        m2.Rect(r.x, r.y, r.width, 92f, C(0.16f, 0.42f, 0.38f));
        m2.Text(r.x, r.y + 42f, title, 34, C(1, 1, 1), 1, r.width);
        if (!string.IsNullOrEmpty(sub)) m2.Text(r.x, r.y + 78f, sub, 21, C(1, 1, 1, 0.82f), 1, r.width);
        if (!string.IsNullOrEmpty(st.phone_page))
        {
            m2.Rect(r.x + 12f, r.y + 12f, 76f, 34f, C(1, 1, 1, 0.18f));
            m2.Text(r.x + 12f, r.y + 37f, "رجوع", 20, C(1, 1, 1, 0.95f), 1, 76f);
        }
        return r;
    }

    public void DrawPhone(Mesh2 m2, Vector2 s)
    {
        m2.Rect(0, 0, s.x, s.y, C(0, 0, 0, 0.55f));
        switch (st.phone_page)
        {
            case "map": DrawMap(m2, s); break;
            case "camera": DrawCam(m2, s); break;
            case "taxi": DrawTaxi(m2, s); break;
            case "photo": DrawPhoto(m2, s); break;
            case "msgs": DrawMsgs(m2, s); break;
            case "set": DrawSet(m2, s); break;
            default: DrawHome(m2, s); break;
        }
    }

    List<Row> PhoneRows(Vector2 s)
    {
        Rect r = PF(s);
        var outRows = new List<Row>();
        string[][] rows = {
            new[] { "الرسايل", "٢ جديدة", "p:msgs" },
            new[] { "الخرايط", "الجيزة", "p:map" },
            new[] { "تاكسي البلد", "اطلب عربية", "p:taxi" },
            new[] { "الكاميرا", "صوّر", "p:camera" },
            new[] { "الإعدادات", "", "p:set" },
        };
        float ry = r.y + 108f;
        foreach (var row in rows)
        {
            outRows.Add(new Row { rc = new Rect(r.x + 14f, ry, r.width - 28f, 60f), key = row[2], label = row[0], sub = row[1] });
            ry += 70f;
        }
        return outRows;
    }

    void DrawHome(Mesh2 m2, Vector2 s)
    {
        Rect r = PHead(m2, s, "الموبايل", "حي الباشوات — ٤ جيجا");
        foreach (var row in PhoneRows(s))
        {
            m2.Rect(row.rc.x, row.rc.y, row.rc.width, row.rc.height, C(1, 1, 1, 0.07f));
            m2.Rect(row.rc.x, row.rc.y, 6f, row.rc.height, C(0.3f, 0.75f, 0.62f));
            m2.Text(row.rc.x + 22f, row.rc.y + 41f, row.label, 27, C(1, 1, 1), 2, row.rc.width - 40f);
            if (!string.IsNullOrEmpty(row.sub))
                m2.Text(row.rc.x + 18f, row.rc.y + 40f, row.sub, 20, C(1, 1, 1, 0.62f), 0, row.rc.width - 70f);
        }
        m2.Text(r.x, r.y + r.height - 22f, "اضغط موبايل تاني عشان تقفل", 19, C(1, 1, 1, 0.6f), 1, r.width);
    }

    Rect MapArea(Vector2 s)
    {
        Rect r = PF(s);
        return new Rect(r.x + 12f, r.y + 102f, r.width - 24f, r.height - 144f);
    }

    void EnsurePins()
    {
        if (pins == null || pins.Count == 0) pins = Elosta.GameRoot.DefaultPins();
    }

    void DrawMap(Mesh2 m2, Vector2 s)
    {
        EnsurePins();
        PHead(m2, s, "الخرايط", "القاهرة — الجيزة");
        Rect a = MapArea(s);
        m2.Rect(a.x, a.y, a.width, a.height, C(0.10f, 0.12f, 0.11f));
        const float bx0 = -236f, bz0 = -296f, bw = 472f, bd = 376f;
        float sc = Mathf.Min(a.width / bw, a.height / bd);
        float ox = a.x + (a.width - bw * sc) * 0.5f;
        float oy = a.y + (a.height - bd * sc) * 0.5f;
        for (int i = 0; i < CityMapData.water.Length; i++)
        {
            var w = CityMapData.water[i];
            m2.Rect(ox + (w[0] - bx0) * sc, oy + (w[1] - bz0) * sc, w[2] * sc, w[3] * sc, C(0.14f, 0.27f, 0.34f));
        }
        for (int i = 0; i < CityMapData.blocks.Length; i++)
        {
            var b = CityMapData.blocks[i];
            m2.Rect(ox + (b[0] - bx0) * sc, oy + (b[1] - bz0) * sc, b[2] * sc, b[3] * sc, C(0.21f, 0.26f, 0.22f));
        }
        for (int i = 0; i < CityMapData.roads.Length; i++)
        {
            var rr = CityMapData.roads[i];
            m2.Rect(ox + (rr[0] - bx0) * sc, oy + (rr[1] - bz0) * sc, rr[2] * sc, rr[3] * sc, C(0.52f, 0.52f, 0.54f));
        }
        DrawLandmarks(m2, (gx, gz) => new Vector2(ox + (gx - bx0) * sc, oy + (gz - bz0) * sc), sc, r2 => a.Overlaps(r2));
        for (int i = 0; i < pins.Count; i++)
        {
            var pin = pins[i];
            float px = ox + (pin.x - bx0) * sc;
            float py = oy + (pin.z - bz0) * sc;
            if (pin.big)
            {
                m2.Circle(px, py, 10f, C(0, 0, 0, 0.6f));
                m2.Circle(px, py, 6.5f, CC(pin.col));
                // deviation from hud.gd:323, approved: his label box (130 wide, ending 12px left of
                // the pin when the pin is west of zero) runs past the panel edge for a pin in the
                // western third, which clips the name. Same box, same alignment, clamped inside the map.
                float boxX = pin.x >= 0f ? px + 12f : px - 142f;
                boxX = Mathf.Clamp(boxX, a.x + 4f, a.x + a.width - 134f);
                m2.Text(boxX, py + 6f, pin.name, 16, C(1, 1, 1, 0.95f), pin.x >= 0f ? 0 : 2, 130f);
            }
            else m2.Circle(px, py, 4f, CC(pin.col));
        }
        // the player marker: his arrow, built from the player's own facing
        float gx = 0f, gz = 0f, dx = 0f, dz = 1f;
        if (root != null && root.player != null)
        {
            Transform tf = root.player.transform;
            if (root.player.mode == "car" && root.driveCar != null) tf = root.driveCar.transform;
            Vector3 wp = tf.position, fw = tf.forward;
            gx = wp.x; gz = -wp.z; dx = fw.x; dz = -fw.z;
            float dl = Mathf.Sqrt(dx * dx + dz * dz);
            if (dl > 0.0001f) { dx /= dl; dz /= dl; }
        }
        float mx = ox + (gx - bx0) * sc, my = oy + (gz - bz0) * sc;
        m2.Circle(mx, my, 13f, C(1, 0.85f, 0.2f, 0.22f));
        float pxv = -dz, pzv = dx;
        m2.Poly(new[] {
            new Vector2(mx + dx * 11f, my + dz * 11f),
            new Vector2(mx - dx * 6f + pxv * 6f, my - dz * 6f + pzv * 6f),
            new Vector2(mx - dx * 6f - pxv * 6f, my - dz * 6f - pzv * 6f) }, C(1, 0.86f, 0.2f));
        m2.Text(a.x + 8f, a.y + 22f, "انت هنا", 16, C(1, 0.86f, 0.2f, 0.95f), 0, 120f);
        m2.Text(a.x + 30f, a.y + a.height - 26f, "شمال", 16, C(1, 1, 1, 0.75f), 0, 60f);
        Line(m2, a.x + 22f, a.y + a.height - 22f, a.x + 22f, a.y + a.height - 44f, 2f, C(1, 1, 1, 0.75f));
        Line(m2, a.x + 22f, a.y + a.height - 44f, a.x + 18f, a.y + a.height - 38f, 2f, C(1, 1, 1, 0.75f));
        Line(m2, a.x + 22f, a.y + a.height - 44f, a.x + 26f, a.y + a.height - 38f, 2f, C(1, 1, 1, 0.75f));
        m2.Text(a.x, a.y + a.height + 26f, "برج القاهرة · باب زويلة · القلعة · الأهرامات وأبو الهول", 17, C(1, 1, 1, 0.7f), 1, a.width);
    }

    // draw_line, which the HUD mesh has no primitive for
    static void Line(Mesh2 m2, float x0, float y0, float x1, float y1, float th, Color32 col)
    {
        Vector2 a = new Vector2(x0, y0), b = new Vector2(x1, y1);
        Vector2 d = b - a;
        if (d.sqrMagnitude < 0.000001f) return;
        d.Normalize();
        Vector2 n = new Vector2(-d.y, d.x) * (th * 0.5f);
        m2.Poly(new[] { a + n, b + n, b - n, a - n }, col);
    }

    Rect CamView(Vector2 s) { return new Rect(s.x * 0.17f, 118f, s.x * 0.66f, s.y - 262f); }
    Rect ShutterRect(Vector2 s) { return new Rect(s.x * 0.5f - 46f, s.y - 128f, 92f, 92f); }

    void DrawCam(Mesh2 m2, Vector2 s)
    {
        Rect v = CamView(s);
        Color32 bar = C(0.03f, 0.05f, 0.06f, 0.94f);
        m2.Rect(0, 0, s.x, v.y, bar);
        m2.Rect(0, v.y + v.height, s.x, s.y - v.y - v.height, bar);
        m2.Rect(0, v.y, v.x, v.height, bar);
        m2.Rect(v.x + v.width, v.y, s.x - v.x - v.width, v.height, bar);
        m2.Text(0, 62f, "الكاميرا", 40, C(1, 1, 1), 1, s.x);
        m2.Text(0, 96f, "صوّر اللي حواليك", 21, C(1, 1, 1, 0.75f), 1, s.x);
        m2.Rect(24f, 26f, 96f, 40f, C(1, 1, 1, 0.14f));
        m2.Text(24f, 55f, "رجوع", 22, C(1, 1, 1, 0.95f), 1, 96f);
        float k = 30f;
        Vector2[] corners = { new Vector2(v.x, v.y), new Vector2(v.x + v.width, v.y), new Vector2(v.x, v.y + v.height), new Vector2(v.x + v.width, v.y + v.height) };
        float[] sx = { 1f, -1f, 1f, -1f }, sy = { 1f, 1f, -1f, -1f };
        for (int i = 0; i < 4; i++)
        {
            Line(m2, corners[i].x, corners[i].y, corners[i].x + k * sx[i], corners[i].y, 3f, C(1, 1, 1, 0.9f));
            Line(m2, corners[i].x, corners[i].y, corners[i].x, corners[i].y + k * sy[i], 3f, C(1, 1, 1, 0.9f));
        }
        float cx = v.x + v.width * 0.5f, cy = v.y + v.height * 0.5f;
        Line(m2, cx - 16f, cy, cx + 16f, cy, 2f, C(1, 1, 1, 0.55f));
        Line(m2, cx, cy - 16f, cx, cy + 16f, 2f, C(1, 1, 1, 0.55f));
        Rect sh = ShutterRect(s);
        float scx = sh.x + sh.width * 0.5f, scy = sh.y + sh.height * 0.5f;
        m2.Circle(scx, scy, 46f, C(1, 1, 1, 0.18f));
        m2.Circle(scx, scy, 36f, C(1, 1, 1, 0.92f));
        m2.Circle(scx, scy, 28f, C(0.88f, 0.89f, 0.9f));
        m2.Text(0, s.y - 16f, "الصور: " + ArNum(photoN), 19, C(1, 1, 1, 0.7f), 1, s.x);
    }

    List<Row> TaxiRows(Vector2 s)
    {
        EnsurePins();
        Rect r = PF(s);
        var outRows = new List<Row>();
        int n = Mathf.Min(pins.Count, 10);
        // deviation from hud.gd:390, approved: his avail (panel height - 118) puts the last row's
        // bottom edge on the footer's baseline drawn at hud.gd:403, so the footer prints over row ten.
        // The footer's own 26 px come out of the row area instead of a row, so all ten destinations
        // stay on the list. At 620 the row height goes 42.2 -> 39.6, still above his 38 floor.
        float avail = r.height - 144f;
        float rh = Mathf.Clamp(avail / (float)n - 8f, 38f, 54f);
        float ry = r.y + 104f;
        for (int i = 0; i < n; i++)
        {
            outRows.Add(new Row { rc = new Rect(r.x + 14f, ry, r.width - 28f, rh), key = "taxi:" + i, label = pins[i].name });
            ry += rh + 8f;
        }
        return outRows;
    }

    void DrawTaxi(Mesh2 m2, Vector2 s)
    {
        string sub = taxiState == "coming" ? "العربية في السكة" : (taxiState == "arrived" ? "العربية مستنياك" : "اطلب عربية توصلّك");
        PHead(m2, s, "تاكسي البلد", sub);
        foreach (var row in TaxiRows(s))
        {
            m2.Rect(row.rc.x, row.rc.y, row.rc.width, row.rc.height, C(1, 1, 1, 0.07f));
            m2.Rect(row.rc.x + row.rc.width - 6f, row.rc.y, 6f, row.rc.height, C(0.95f, 0.78f, 0.2f));
            m2.Text(row.rc.x + 18f, row.rc.y + row.rc.height * 0.66f, row.label, 23, C(1, 1, 1), 2, row.rc.width - 40f);
            m2.Text(row.rc.x + 14f, row.rc.y + row.rc.height * 0.64f, "١٥ ج", 18, C(1, 1, 1, 0.6f), 0, 80f);
        }
        Rect r = PF(s);
        m2.Text(r.x, r.y + r.height - 22f, "التاكسي بيوقف جانب الطريق", 18, C(1, 1, 1, 0.6f), 1, r.width);
    }

    // the album's photo window, in canvas units; the photo itself is a quad, not mesh glyphs
    public Rect PhotoRect(Vector2 s)
    {
        Rect r = PF(s);
        return new Rect(r.x + 16f, r.y + 108f, r.width - 32f, r.height - 190f);
    }

    void DrawPhoto(Mesh2 m2, Vector2 s)
    {
        PHead(m2, s, "الألبوم", "آخر صورة");
        Rect r = PF(s);
        Rect a = PhotoRect(s);
        m2.Rect(a.x, a.y, a.width, a.height, C(0.04f, 0.04f, 0.05f));
        m2.Text(r.x, r.y + r.height - 60f, "اتخزنت في موبايلك — " + ArNum(photoN) + " صورة", 19, C(1, 1, 1, 0.75f), 1, r.width);
    }

    void DrawMsgs(Mesh2 m2, Vector2 s)
    {
        PHead(m2, s, "الرسايل", "٢ جديدة");
        Rect r = PF(s);
        string[][] msgs = {
            new[] { "الست أم خالد", "ابني رجع البيت امتى؟" },
            new[] { "محمود الميكانيكي", "العربية جاهزة بكرة الصبح" },
            new[] { "قهوة البلد", "الشيشة وصلت، تعالى" },
            new[] { "شركة التاكسي", "فاتورتك الشهرية ٤٠ ج" },
        };
        float ry = r.y + 108f;
        foreach (var msg in msgs)
        {
            m2.Rect(r.x + 14f, ry, r.width - 28f, 76f, C(1, 1, 1, 0.07f));
            m2.Text(r.x + 22f, ry + 30f, msg[0], 22, C(0.4f, 0.85f, 0.7f), 2, r.width - 44f);
            m2.Text(r.x + 22f, ry + 60f, msg[1], 19, C(1, 1, 1, 0.8f), 2, r.width - 44f);
            ry += 86f;
        }
    }

    void DrawSet(Mesh2 m2, Vector2 s)
    {
        PHead(m2, s, "الإعدادات", "");
        Rect r = PF(s);
        string[][] items = {
            new[] { "الصوت", "مفتوح" },
            new[] { "الجرافيك", "عالي" },
            new[] { "اللغة", "عربي" },
            new[] { "عن اللعبة", "الأسطى ١.٠" },
        };
        float ry = r.y + 108f;
        foreach (var it in items)
        {
            m2.Rect(r.x + 14f, ry, r.width - 28f, 58f, C(1, 1, 1, 0.07f));
            m2.Text(r.x + 22f, ry + 38f, it[0], 23, C(1, 1, 1), 2, r.width - 44f);
            m2.Text(r.x + 22f, ry + 37f, it[1], 19, C(1, 1, 1, 0.6f), 0, 120f);
            ry += 68f;
        }
    }

    // phone_tap in hud.gd: the key his phone_tap() switches on
    public string PhoneTap(Vector2 p)
    {
        Vector2 s = CanvasSize;
        string page = st.phone_page ?? "";
        Rect r = PF(s);
        if (page != "" && new Rect(r.x + 12f, r.y + 12f, 76f, 34f).Contains(p)) return "back";
        if (page == "")
        {
            foreach (var row in PhoneRows(s)) if (row.rc.Contains(p)) return row.key;
        }
        else if (page == "camera")
        {
            if (ShutterRect(s).Contains(p)) return "shutter";
        }
        else if (page == "taxi")
        {
            foreach (var row in TaxiRows(s)) if (row.rc.Contains(p)) return row.key;
        }
        else if (page == "photo")
        {
            if (PhotoRect(s).Contains(p)) return "p:camera";
        }
        if (r.Contains(p)) return "noop";
        return "close";
    }
}
