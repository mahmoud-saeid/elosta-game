using UnityEngine;

// The update notice on the front menu: what is new, a button to the website, and an X (and a plain
// button) to play on without it. Closed once, it stays closed until the game is opened again.
public partial class Hud
{
    [System.NonSerialized] public bool updOpen;
    string updNew = "";
    string updHere = "";
    float updT0;

    public void ShowUpdate(string newest, string here) { updNew = ArVer(newest); updHere = ArVer(here); updOpen = true; updT0 = -1f; }

    public bool UpdShown { get { return updOpen && st.title_on; } }

    static string ArVer(string v)
    {
        string o = "";
        foreach (char ch in v) o += ch >= '0' && ch <= '9' ? ARD[ch - '0'] : ch.ToString();
        return o;
    }

    static Rect UpdBox(Vector2 s) { return new Rect(s.x * 0.5f - 320f, s.y * 0.5f - 180f, 640f, 360f); }
    static Rect UpdGo(Vector2 s) { Rect b = UpdBox(s); return new Rect(b.x + 324f, b.y + 256f, 284f, 72f); }
    static Rect UpdStay(Vector2 s) { Rect b = UpdBox(s); return new Rect(b.x + 32f, b.y + 256f, 276f, 72f); }
    static Vector2 UpdX(Vector2 s) { Rect b = UpdBox(s); return new Vector2(b.x + 44f, b.y + 44f); }

    // while the notice is up it takes every tap, so nothing behind it starts by accident
    string UpdTap(Vector2 p, Vector2 s)
    {
        if ((p - UpdX(s)).magnitude <= 44f || UpdStay(s).Contains(p)) return "upd:x";
        return UpdGo(s).Contains(p) ? "upd:go" : "";
    }

    void DrawUpdate(Mesh2 m2, Vector2 s)
    {
        if (updT0 < 0f) updT0 = st.menu_t;
        float k = EaseOut((st.menu_t - updT0) / 0.35f);
        m2.Rect(0, 0, s.x, s.y, C(0f, 0f, 0f, 0.62f * k));
        Rect b = UpdBox(s);
        b.y += (1f - k) * 30f;
        m2.Rect(b.x + 6f, b.y + 8f, b.width, b.height, C(0f, 0f, 0f, 0.5f * k));
        m2.RectV(b.x, b.y, b.width, b.height, C(0.09f, 0.13f, 0.27f, 0.98f * k), C(0.04f, 0.06f, 0.15f, 0.98f * k));
        m2.RectOutline(b.x, b.y, b.width, b.height, 2f, C(0.98f, 0.76f, 0.24f, 0.75f * k));
        m2.Rect(b.x, b.y, b.width, 6f, C(0.98f, 0.76f, 0.24f, k));

        m2.Text(b.x, b.y + 82f, "نزل تحديث جديد!", 44, C(1f, 0.82f, 0.32f, k), 1, b.width);
        m2.Text(b.x, b.y + 146f, "نسخة " + updNew + " من جاتا بالمصري جاهزة", 29, C(1f, 1f, 1f, k), 1, b.width);
        m2.Text(b.x, b.y + 194f, "انت بتلعب بنسخة " + updHere + "، والتحميل من موقع اللعبة", 22, C(1f, 1f, 1f, 0.7f * k), 1, b.width);

        Rect go = UpdGo(s), no = UpdStay(s);
        go.y += (1f - k) * 30f; no.y += (1f - k) * 30f;
        m2.Rect(go.x, go.y, go.width, go.height, C(0.98f, 0.76f, 0.24f, k));
        m2.Rect(go.x, go.y, go.width, 4f, C(1f, 0.92f, 0.62f, k));
        m2.Text(go.x, go.y + 47f, "حدّث دلوقتي", 30, C(0.14f, 0.07f, 0.02f, k), 1, go.width);
        m2.Rect(no.x, no.y, no.width, no.height, C(1f, 1f, 1f, 0.08f * k));
        m2.RectOutline(no.x, no.y, no.width, no.height, 1.5f, C(1f, 1f, 1f, 0.35f * k));
        m2.Text(no.x, no.y + 46f, "كمّل لعب", 28, C(1f, 1f, 1f, 0.95f * k), 1, no.width);

        Vector2 x = UpdX(s);
        x.y += (1f - k) * 30f;
        m2.Circle(x.x, x.y, 27f, C(0.80f, 0.16f, 0.14f, k));
        m2.Arc(x.x, x.y, 27f, 2.5f, C(1f, 1f, 1f, 0.8f * k), 40);
        UpdBar(m2, x, 1f, k);
        UpdBar(m2, x, -1f, k);
    }

    // one stroke of the X
    static void UpdBar(Mesh2 m2, Vector2 c, float dir, float k)
    {
        Vector2 d = new Vector2(0.7071f, 0.7071f * dir), n = new Vector2(-d.y, d.x);
        const float len = 13f, w = 2.6f;
        m2.Poly(new[] { c + d * len + n * w, c + d * len - n * w, c - d * len - n * w, c - d * len + n * w }, C(1f, 1f, 1f, k));
    }
}
