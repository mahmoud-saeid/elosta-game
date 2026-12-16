using System.Collections.Generic;
using UnityEngine;

public class HudState
{
    public float health = 100f;
    public int stars = 0;
    public float stars_flash_t = 0f;
    public int cash = 0;
    public string mode = "";
    public bool run_toggle = false;
    public string prompt = "";
    public string msg = "";
    public float msg_t = 0f;
    public string msg_label = "";
    // red at the screen's edges when he is hit, and a slow pulse when he is nearly done
    public float hurt_t;
    // the sprint's breath: 1 full, shown under the health bar only while it is not full
    public float stamina = 1f;
    public bool title_on = false;
    public bool stick_on = false;
    public Vector2 stick_origin = Vector2.zero;
    public Vector2 stick_pos = Vector2.zero;
    public float dead_t = 0f;
    public float car_hp = -1f;
    public float car_speed = 0f;
    public string m_state = "";
    public string m_title = "", m_obj = "", m_banner = "", m_fail = "", m_end = "";
    public float m_timer = -1f, m_meter = -1f;
    public float m_fade = 0f;
    public float m_strip = -1f, m_detect = -1f;
    public bool m_cp;   // a failed mission that has a save point: the retry button says so
    // the phone, from main.gd
    // the delivery order under way (hud.gd job panels)
    public string j_label = "";
    // the gun shop counter and the arrested / knocked-out screen (HudShop.cs)
    public bool shop_open;
    public float shop_t;
    public int shop_cash;
    public string shop_owned = "";
    public int shop_ammo;
    public string shop_note = "";
    public float shop_note_t;
    public string over_kind = "";
    public float over_t;
    public string[] over_lines;
    // the weapon in his hand, shown under the cash
    public string weapon = "";
    public bool weapon_gun;
    public int j_dist;
    public int j_left;
    // the front menu (HudMenu.cs)
    public string menu_page = "main";
    public float menu_t = 0f;
    public float menu_page_t = 0f;
    public float menu_black = 1f;
    public float menu_note_t = 0f;
    public string menu_note = "";
    public string menu_save_line = "";
    public bool menu_has_save;
    public bool menu_paused;
    public bool menu_music = true;
    public bool menu_sound = true;
    public bool menu_vib = true;
    public bool menu_confirm_reset;
    public int menu_gfx = 2;
    public int menu_mission_idx;
    public string[] menu_titles = new string[0];
    public int[] menu_pay = new int[0];
    public bool phone_open = false;
    public string phone_page = "";
}

// Port of hud.gd. Coordinates are Godot canvas units (1280x720 reference, y down).
public partial class Hud : MonoBehaviour
{
    public MeshFilter mf;
    public MeshRenderer mr;
    MeshFilter photoMf;
    MeshRenderer photoMr;
    Camera uiCam;
    public HudState st = new HudState();
    Mesh mesh;
    public int screenW = 1280, screenH = 720;

    static readonly string[] ARD = { "٠", "١", "٢", "٣", "٤", "٥", "٦", "٧", "٨", "٩" };

    public static string ArNum(int n)
    {
        int v = n < 0 ? -n : n;
        if (v == 0) return "٠";
        string o = "";
        while (v > 0) { o = ARD[v % 10] + o; v /= 10; }
        return o;
    }

    public static string ArTime(int sec)
    {
        int m = Mathf.Max(0, sec) / 60;
        int s2 = Mathf.Max(0, sec) % 60;
        string ss = ArNum(s2);
        if (s2 < 10) ss = "٠" + ss;
        return ArNum(m) + ":" + ss;
    }

    static Color32 C(float r, float g, float b) { return new Color(r, g, b, 1f); }
    static Color32 C(float r, float g, float b, float a) { return new Color(r, g, b, a); }

    public void Rebuild(int w, int h)
    {
        screenW = w; screenH = h;
        // the UI camera covers the whole canvas in pixels, as RenderShot sets it for the frames
        if (uiCam == null) uiCam = UiCamera();
        if (uiCam != null && Mathf.Abs(uiCam.orthographicSize - h * 0.5f) > 0.01f) uiCam.orthographicSize = h * 0.5f;
        if (mf == null) mf = GetComponent<MeshFilter>();
        if (mesh == null) { mesh = new Mesh(); mesh.name = "hud"; mesh.MarkDynamic(); }
        float uiScale = Mathf.Min(w / 1280f, h / 720f);
        Vector2 s = new Vector2(w / uiScale, h / uiScale);
        var m2 = new Mesh2(uiScale, w, h);
        Draw(m2, s);
        mesh.Clear();
        if (m2.v.Count > 0)
        {
            mesh.SetVertices(m2.v);
            mesh.SetColors(m2.c);
            mesh.SetUVs(0, m2.uv);
            mesh.SetTriangles(m2.t, 0);
        }
        if (mf != null) mf.sharedMesh = mesh;
        PlacePhoto(uiScale, w, h, s);
        PlaceMenuArt(uiScale, w, h, s);
    }

    static Camera UiCamera()
    {
        var go = GameObject.Find("UI Camera");
        return go != null ? go.GetComponent<Camera>() : null;
    }

    // the album photo is a texture, so it cannot ride in the glyph mesh: a quad of its own
    void PlacePhoto(float uiScale, int w, int h, Vector2 s)
    {
        bool show = st.phone_open && st.phone_page == "photo" && photoTex != null;
        if (!show) { if (photoMr != null && photoMr.enabled) photoMr.enabled = false; return; }
        if (photoMr == null)
        {
            var go = new GameObject("photoQuad");
            go.layer = 5;
            go.transform.SetParent(transform, false);
            photoMf = go.AddComponent<MeshFilter>();
            photoMr = go.AddComponent<MeshRenderer>();
            var q = new Mesh(); q.name = "photoQuad";
            q.vertices = new[] { new Vector3(-0.5f, -0.5f, 0), new Vector3(0.5f, -0.5f, 0), new Vector3(0.5f, 0.5f, 0), new Vector3(-0.5f, 0.5f, 0) };
            q.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            q.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            q.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            photoMf.sharedMesh = q;
            // the material lives in Resources so the photo shader is in the build even though
            // the quad is made at runtime; Unlit/Texture is only a fallback
            var proto = Resources.Load<Material>("PhotoMat");
            var mat = proto != null ? new Material(proto) : new Material(Shader.Find("Unlit/Texture"));
            mat.mainTexture = photoTex;
            photoMr.sharedMaterial = mat;
            photoMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            photoMr.receiveShadows = false;
        }
        photoMr.enabled = true;
        var mat2 = photoMr.sharedMaterial;
        if (mat2 != null && mat2.mainTexture != photoTex) mat2.mainTexture = photoTex;
        Rect a = PhotoRect(s);
        float th = a.width * photoTex.height / (float)photoTex.width;
        float pw = a.width, ph = th;
        float py = a.y + (a.height - th) * 0.5f;
        photoMr.transform.localPosition = new Vector3((a.x + pw * 0.5f) * uiScale - w * 0.5f, h * 0.5f - (py + ph * 0.5f) * uiScale, -0.2f);
        photoMr.transform.localScale = new Vector3(pw * uiScale, ph * uiScale, 1f);
    }

    public void HudVisible(bool on)
    {
        if (mr != null) mr.enabled = on;
        if (photoMr != null) photoMr.enabled = on && st.phone_open && st.phone_page == "photo";
        if (!on) { if (artMr != null) artMr.enabled = false; if (logoMr != null) logoMr.enabled = false; }
    }

    void Update() { Rebuild(Screen.width, Screen.height); }

    // panel() from hud.gd: a black box with a gold top edge and centred text
    void Panel(Mesh2 m2, Vector2 s, string text, float y, int fsz, Color32 fg, float pad, float hgt)
    {
        if (string.IsNullOrEmpty(text)) return;
        float w = Mesh2.TextWidth(text, fsz) + pad * 2f;
        float x = s.x * 0.5f - w * 0.5f;
        m2.Rect(x, y, w, hgt, C(0, 0, 0, 0.58f));
        m2.Rect(x, y, w, 3, C(1f, 0.78f, 0.2f));
        m2.Text(x + pad, y + hgt * 0.5f + fsz * 0.36f, text, fsz, fg, 1, w - pad * 2f);
    }

    void TopBox(Mesh2 m2, float y, float hgt)
    {
        m2.Rect(20, y, 264, hgt, C(0, 0, 0, 0.72f));
        m2.RectOutline(20, y, 264, hgt, 2f, C(1, 1, 1, 0.16f));
    }

    void Star(Mesh2 m2, float cx, float cy, float r, Color32 col)
    {
        var pts = new Vector2[10];
        for (int i = 0; i < 10; i++)
        {
            float a = -Mathf.PI / 2f + i * Mathf.PI / 5f;
            float rr = (i % 2 == 0) ? r : r * 0.42f;
            pts[i] = new Vector2(cx + Mathf.Cos(a) * rr, cy + Mathf.Sin(a) * rr);
        }
        m2.Poly(pts, col);
    }

    public float UiScale { get { return Mathf.Max(0.0001f, Mathf.Min(Screen.width / 1280f, Screen.height / 720f)); } }

    public Vector2 CanvasSize { get { float k = UiScale; return new Vector2(Screen.width / k, Screen.height / k); } }

    // Unity touch points are y-up; the HUD draws in Godot canvas units with y down.
    public Vector2 ToCanvas(Vector2 screen) { float k = UiScale; return new Vector2(screen.x / k, (Screen.height - screen.y) / k); }

    // Port of hud.gd button_at: a tap inside a button circle, with a little slack for a thumb.
    public string ButtonAt(Vector2 screen)
    {
        Vector2 p = ToCanvas(screen);
        Vector2 s = CanvasSize;
        var btns = Centers(s);
        for (int i = 0; i < btns.Count; i++)
            if ((p - btns[i].c).magnitude <= btns[i].r * 1.15f) return btns[i].key;
        return "";
    }

    // The start button on the title screen.
    public bool StartRect(Vector2 screen)
    {
        Vector2 p = ToCanvas(screen);
        Vector2 s = CanvasSize;
        float bx = s.x / 2f - 170f, by = s.y * 0.62f;
        return p.x >= bx && p.x <= bx + 340f && p.y >= by && p.y <= by + 88f;
    }

    public struct Btn { public string key; public Vector2 c; public float r; }

    List<Btn> Centers(Vector2 s)
    {
        var d = new List<Btn>();
        var m = st;
        d.Add(new Btn { key = "menu", c = new Vector2(s.x - 56, 124), r = 32 });
        if (m.mode == "seated")
        {
            d.Add(new Btn { key = "tea", c = new Vector2(s.x / 2f - 150, s.y - 110), r = 60 });
            d.Add(new Btn { key = "shisha", c = new Vector2(s.x / 2f, s.y - 110), r = 60 });
            d.Add(new Btn { key = "stand", c = new Vector2(s.x / 2f + 150, s.y - 110), r = 60 });
            d.Add(new Btn { key = "phone", c = new Vector2(70, 300), r = 52 });
            d.Add(new Btn { key = "punch", c = new Vector2(s.x - 140, s.y - 150), r = 72 });
            return d;
        }
        if (m.mode == "car")
        {
            if (!string.IsNullOrEmpty(m.prompt)) d.Add(new Btn { key = "act", c = new Vector2(s.x - 140, s.y - 150), r = 72 });
            d.Add(new Btn { key = "horn", c = new Vector2(s.x - 130, s.y - 330), r = 58 });
            return d;
        }
        d.Add(new Btn { key = "punch", c = new Vector2(s.x - 140, s.y - 150), r = 72 });
        d.Add(new Btn { key = "kick", c = new Vector2(s.x - 290, s.y - 100), r = 58 });
        d.Add(new Btn { key = "run", c = new Vector2(s.x - 110, s.y - 310), r = 50 });
        d.Add(new Btn { key = "phone", c = new Vector2(70, 300), r = 52 });
        if (!string.IsNullOrEmpty(m.prompt)) d.Add(new Btn { key = "act", c = new Vector2(s.x - 300, s.y - 240), r = 62 });
        return d;
    }

    void Draw(Mesh2 m2, Vector2 s)
    {
        var m = st;
        if (m.title_on) { DrawTitle(m2, s); return; }
        if (m.phone_open) { DrawPhone(m2, s); return; }

        TopBox(m2, 12, 46);
        m2.Text(20, 45, "حي الباشوات", 27, C(1, 0.85f, 0.4f), 1, 264);

        float fl = Mathf.Clamp01(m.stars_flash_t / 0.4f);
        float plateX = s.x - 40 - 4 * 52 - 30;
        m2.Rect(plateX, 22, 4 * 52 + 60, 58, C(0, 0, 0, 0.55f));
        m2.RectOutline(plateX, 22, 4 * 52 + 60, 58, 1.5f, C(1, 1, 1, 0.18f));
        if (fl > 0f && m.stars > 0) m2.Circle(s.x - 40 - (m.stars - 1) * 52, 52, 38f * fl, C(1f, 0.55f, 0.1f, 0.4f * fl));
        for (int i = 0; i < 5; i++)
        {
            bool on = i < m.stars;
            float rr = (on && fl > 0f) ? 22f * (1f + 0.5f * fl) : 22f;
            if (on) Star(m2, s.x - 40 - i * 52, 52, rr + 3f, C(0, 0, 0, 0.8f));
            Star(m2, s.x - 40 - i * 52, 52, rr, on ? C(1f, 0.85f, 0.1f) : C(1, 1, 1, 0.28f));
        }

        DrawRadar(m2, s);

        TopBox(m2, 68, 30);
        m2.Rect(26, 74, 252f * Mathf.Clamp(m.health / 100f, 0f, 1f), 18, C(0.85f, 0.2f, 0.15f));
        m2.RectOutline(26, 74, 252, 18, 1.5f, C(0, 0, 0, 0.35f));

        TopBox(m2, 108, 40);
        m2.Text(20, 137, ArNum(m.cash) + " ج", 26, C(0.62f, 1f, 0.52f), 1, 264);
        if (!string.IsNullOrEmpty(m.weapon) && m.mode != "car")
        {
            TopBox(m2, 158f, 34f);
            m2.Text(20, 184, m.weapon, 22, C(1f, 0.85f, 0.5f), 1, 264);
        }

        // the car panel his HUD shows while you are driving: body health and the speed
        if (m.mode == "car" && m.car_hp >= 0f)
        {
            TopBox(m2, 158f, 30f);
            m2.Rect(26, 164, 252f * Mathf.Clamp(m.car_hp / 100f, 0f, 1f), 18, C(0.9f, 0.7f, 0.1f));
            m2.RectOutline(26, 164, 252, 18, 1.5f, C(0, 0, 0, 0.35f));
            TopBox(m2, 198f, 40f);
            m2.Text(20, 227, ArNum((int)(Mathf.Abs(m.car_speed) * 3.6f)) + " كم/س", 24, C(1, 1, 1), 1, 264);
        }

        if (!string.IsNullOrEmpty(m.j_label) && m.m_state != "active")
        {
            Panel(m2, s, m.j_label, 96f, 22, C(1f, 0.93f, 0.62f), 22f, 38f);
            Panel(m2, s, ArNum(m.j_dist) + " م — " + ArTime(m.j_left), 144f, 18, C(1f, 0.88f, 0.6f), 18f, 32f);
        }
        // the mission panels, laid out as missions.gd draw_hud does
        if ((m.m_state == "active" || m.m_state == "choice") && !string.IsNullOrEmpty(m.m_title))
        {
            Panel(m2, s, m.m_title, 92f, 34, C(1f, 0.8f, 0.35f), 22f, 34f);
            if (!string.IsNullOrEmpty(m.m_obj)) Panel(m2, s, m.m_obj, 132f, 26, C(1f, 0.96f, 0.8f), 26f, 42f);
            float y = 180f;
            if (m.m_timer >= 0f)
            {
                Panel(m2, s, "الوقت: " + ArTime((int)m.m_timer), y, 22,
                    m.m_timer > 20f ? C(1f, 0.88f, 0.6f) : C(1f, 0.4f, 0.3f), 22f, 36f);
                y += 40f;
            }
            if (m.m_meter >= 0f)
            {
                Panel(m2, s, "العداد: " + ArNum((int)Mathf.Round(m.m_meter)) + " ج", y, 24, C(0.62f, 1f, 0.52f), 24f, 38f);
                y += 42f;
            }
            // mission four's attention bar
            if (m.m_detect >= 0f)
            {
                float bw = 260f, bx = s.x * 0.5f - bw * 0.5f;
                m2.Rect(bx, y, bw, 20f, C(0, 0, 0, 0.6f));
                m2.Rect(bx + 2f, y + 2f, (bw - 4f) * Mathf.Clamp01(m.m_detect), 16f,
                    C(1f, 0.25f + 0.5f * (1f - m.m_detect), 0.1f));
                m2.RectOutline(bx, y, bw, 20f, 2f, C(1, 1, 1, 0.5f));
                m2.Text(bx, y + 40f, "الانتباه", 18, C(1f, 0.9f, 0.7f), 1, bw);
                y += 48f;
            }
            // mission three's strip bar
            if (m.m_strip >= 0f)
            {
                float bw2 = 260f, bx2 = s.x * 0.5f - bw2 * 0.5f;
                m2.Rect(bx2, y, bw2, 20f, C(0, 0, 0, 0.6f));
                m2.Rect(bx2 + 2f, y + 2f, (bw2 - 4f) * Mathf.Clamp01(m.m_strip), 16f, C(0.85f, 0.3f, 0.1f));
                m2.RectOutline(bx2, y, bw2, 20f, 2f, C(1, 1, 1, 0.5f));
            }
            if (m.m_strip >= 0f) y += 30f;
            DrawTargetArrow(m2, s, y);
        }
        if (m.m_state == "success" && !string.IsNullOrEmpty(m.m_banner))
        {
            m2.Rect(0, 0, s.x, s.y, C(0, 0, 0, 0.35f));
            Panel(m2, s, m.m_banner, s.y * 0.5f - 70f, 50, C(0.62f, 1f, 0.52f), 32f, 64f);
            if (!string.IsNullOrEmpty(m.m_title)) Panel(m2, s, "المهمة: " + m.m_title, s.y * 0.5f + 2f, 28, C(1f, 0.9f, 0.6f), 28f, 40f);
            if (!string.IsNullOrEmpty(m.m_end)) Panel(m2, s, m.m_end, s.y * 0.5f + 52f, 22, C(1, 1, 1), 28f, 38f);
        }
        if (m.m_state == "failed" && !string.IsNullOrEmpty(m.m_fail))
        {
            m2.Rect(0, 0, s.x, s.y, C(0.25f, 0f, 0f, 0.5f));
            Panel(m2, s, "فشلت المهمة", s.y * 0.5f - 120f, 40, C(1f, 0.4f, 0.3f), 50f, 64f);
            Panel(m2, s, m.m_fail, s.y * 0.5f - 44f, 26, C(1f, 1f, 1f), 30f, 44f);
            var failLbl = new[] { m.m_cp ? "كمّل من نقطة الحفظ" : "حاول تاني (تفاعل)", "اخرج" };
            for (int i = 0; i < 2; i++)
            {
                float bx = i == 0 ? s.x * 0.5f - 330f : s.x * 0.5f + 20f;
                float by = s.y * 0.5f + 40f;
                m2.Rect(bx, by, 310f, 76f, C(0.12f, 0.12f, 0.14f, 0.92f));
                m2.RectOutline(bx, by, 310f, 76f, 3f, C(1f, 0.8f, 0.25f));
                m2.Text(bx, by + 48f, failLbl[i], 26, C(1f, 0.95f, 0.8f), 1, 310f);
            }
        }
        if (m.m_state == "choice")
        {
            m2.Rect(0, 0, s.x, s.y, C(0, 0, 0, 0.45f));
            Panel(m2, s, "سيد، اختار", s.y * 0.5f - 90f, 34, C(1f, 0.85f, 0.4f), 40f, 56f);
            Panel(m2, s, "تفضل مع المعلم ولا تبدأ صفحة جديدة؟", s.y * 0.5f - 28f, 24, C(1, 1, 1), 30f, 40f);
            var choiceLbl = new[] { "أفضل مع المعلم (١)", "صفحة جديدة (٢)" };
            for (int i = 0; i < 2; i++)
            {
                float bx = i == 0 ? s.x * 0.5f - 330f : s.x * 0.5f + 20f;
                float by = s.y * 0.5f + 10f;
                m2.Rect(bx, by, 310f, 84f, C(0.12f, 0.12f, 0.14f, 0.92f));
                m2.RectOutline(bx, by, 310f, 84f, 3f, C(1f, 0.8f, 0.25f));
                m2.Text(bx, by + 52f, choiceLbl[i], 28, C(1f, 0.95f, 0.8f), 1, 310f);
            }
        }

        if (m.stick_on)
        {
            m2.Circle(m.stick_origin.x, m.stick_origin.y, 70, C(1, 1, 1, 0.14f));
            Vector2 d = m.stick_pos - m.stick_origin;
            if (d.magnitude > 70f) d = d.normalized * 70f;
            m2.Circle(m.stick_origin.x + d.x, m.stick_origin.y + d.y, 32, C(1, 1, 1, 0.4f));
        }
        else m2.Circle(150, s.y - 140, 70, C(1, 1, 1, 0.1f));

        var labels = new Dictionary<string, string>();
        labels["punch"] = "ضرب"; labels["kick"] = "ركل"; labels["run"] = "جري"; labels["act"] = "تفاعل";
        labels["tea"] = "شاي"; labels["shisha"] = "شيشة"; labels["stand"] = "قوم"; labels["phone"] = "موبايل"; labels["menu"] = "قايمة"; labels["horn"] = "كلاكس";
        // at the workshop the same button repairs the car instead of getting out
        if (m.weapon_gun) labels["punch"] = "نار";
        if (m.mode == "car") labels["act"] = (m.prompt != null && m.prompt.StartsWith("صلّح")) ? "صلّح" : "انزل";
        var btns = Centers(s);
        for (int i = 0; i < btns.Count; i++)
        {
            var b = btns[i];
            Color col = new Color(0.8f, 0.15f, 0.1f, 0.55f);
            if (b.key == "kick") col = new Color(0.9f, 0.55f, 0.1f, 0.55f);
            else if (b.key == "run") col = new Color(0.15f, 0.5f, 0.7f, 0.55f);
            else if (b.key == "act") col = new Color(0.15f, 0.65f, 0.3f, 0.7f);
            else if (b.key == "tea" || b.key == "shisha" || b.key == "stand") col = new Color(0.5f, 0.3f, 0.1f, 0.75f);
            else if (b.key == "menu") col = new Color(0f, 0f, 0f, 0.5f);
            else if (b.key == "horn") col = new Color(0.95f, 0.68f, 0.08f, 0.65f);
            if (b.key == "run" && m.run_toggle) col = new Color(0.2f, 0.8f, 0.4f, 0.8f);
            m2.Circle(b.c.x, b.c.y, b.r, col);
            m2.Arc(b.c.x, b.c.y, b.r, 3f, C(1, 1, 1, 0.6f), 40);
            m2.Text(b.c.x - b.r, b.c.y + (b.key == "menu" ? 7 : 11), labels[b.key], b.key == "menu" ? 18 : 30, C(1, 1, 1), 1, b.r * 2);
        }

        if (!string.IsNullOrEmpty(m.prompt))
        {
            m2.Rect(s.x / 2f - 190, s.y - 250, 380, 46, C(0, 0, 0, 0.6f));
            m2.Text(s.x / 2f - 190, s.y - 217, m.prompt, 28, C(1, 0.9f, 0.5f), 1, 380);
        }

        DrawHurt(m2, s);
        if (m.stamina < 0.995f && m.mode == "foot")
        {
            m2.Rect(26, 100, 232 * Mathf.Clamp01(m.stamina), 4, m.stamina < 0.25f ? C(1f, 0.5f, 0.3f) : C(1f, 0.86f, 0.35f));
        }
        if (m.msg_t > 0f && !string.IsNullOrEmpty(m.msg)) DrawToast(m2, s);

        if (m.dead_t > 0f && string.IsNullOrEmpty(m.over_kind))
        {
            m2.Rect(0, 0, s.x, s.y, C(0.3f, 0, 0, 0.6f));
            m2.Text(0, s.y / 2f, "مُتّ!", 80, C(1, 0.3f, 0.2f), 1, s.x);
        }

        // the scene cut his missions.gd fades through
        if (m.m_fade > 0f) m2.Rect(0, 0, s.x, s.y, C(0f, 0f, 0f, Mathf.Clamp01(m.m_fade)));
        if (m.shop_open) DrawShop(m2, s);
        if (!string.IsNullOrEmpty(m.over_kind)) DrawOver(m2, s);
    }

}
