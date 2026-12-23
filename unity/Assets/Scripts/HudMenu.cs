using System.Collections.Generic;
using UnityEngine;

// The front menu: the street plays behind it (GameRoot flies the camera down it), the title and
// the choices sit on a dark band on the right, the way a console game opens. Three pages:
// main (continue / missions / open world / settings), the mission list, the settings.
// One layout function serves both the drawing and the taps, so they can never disagree.
public partial class Hud
{
    struct MItem
    {
        public string key, label, sub, tag;
        public Rect r;
        public int style;    // 0 plain, 1 primary (gold), 2 pill, 3 pill selected, 4 danger, 5 locked row, 6 mission row
        public float delay;
    }

    const float MenuMargin = 64f;

    List<MItem> MenuLayout(Vector2 s)
    {
        var m = st;
        var L = new List<MItem>();
        float right = s.x - MenuMargin;
        if (m.menu_page == "missions")
        {
            float w = 560f, x = right - w, y = 250f;
            for (int i = 0; i < 5; i++)
            {
                bool done = i < m.menu_mission_idx, open = i == m.menu_mission_idx;
                string tag = done ? "خلصت" : (open ? "متاحة" : "مقفولة");
                L.Add(new MItem {
                    key = (done || open) ? "mission:" + i : "", label = (i < m.menu_titles.Length ? m.menu_titles[i] : ""),
                    sub = ArNum(i < m.menu_pay.Length ? m.menu_pay[i] : 0) + " ج", tag = tag,
                    r = new Rect(x, y + i * 70f, w, 60f), style = (done || open) ? 6 : 5, delay = 0.05f * i });
            }
            L.Add(new MItem { key = "back", label = "رجوع", r = new Rect(right - 200f, y + 5 * 70f + 16f, 200f, 56f), style = 0, delay = 0.3f });
            return L;
        }
        if (m.menu_page == "settings")
        {
            float y = 250f, pw = 128f, ph = 50f;
            string[] gq = { "عالية", "متوسطة", "خفيفة" };
            for (int i = 0; i < 3; i++)
                L.Add(new MItem { key = "gfx:" + (2 - i), label = gq[i], r = new Rect(right - 210f - (i + 1) * (pw + 10f), y, pw, ph),
                    style = m.menu_gfx == 2 - i ? 3 : 2, delay = 0.02f * i });
            string[] onoff = { "شغالة", "مقفولة" };
            for (int i = 0; i < 2; i++)
            {
                bool on = i == 0;
                L.Add(new MItem { key = "music:" + (on ? 1 : 0), label = onoff[i], r = new Rect(right - 210f - (i + 1) * (pw + 10f), y + 70f, pw, ph),
                    style = m.menu_music == on ? 3 : 2, delay = 0.08f });
                L.Add(new MItem { key = "sound:" + (on ? 1 : 0), label = onoff[i], r = new Rect(right - 210f - (i + 1) * (pw + 10f), y + 140f, pw, ph),
                    style = m.menu_sound == on ? 3 : 2, delay = 0.12f });
                L.Add(new MItem { key = "vib:" + (on ? 1 : 0), label = onoff[i], r = new Rect(right - 210f - (i + 1) * (pw + 10f), y + 210f, pw, ph),
                    style = m.menu_vib == on ? 3 : 2, delay = 0.14f });
            }
            L.Add(new MItem { key = "reset", label = m.menu_confirm_reset ? "متأكد؟ دوس تاني" : "امسح الحفظ وابدأ من الأول",
                r = new Rect(right - 420f, y + 290f, 420f, 56f), style = 4, delay = 0.16f });
            L.Add(new MItem { key = "back", label = "رجوع", r = new Rect(right - 200f, y + 360f, 200f, 56f), style = 0, delay = 0.2f });
            return L;
        }
        // main page
        {
            float w = 420f, x = right - w, y = 276f, h = 72f, gap = 14f;
            string cont = m.menu_paused ? "كمّل اللعب" : (m.menu_has_save ? "كمّل" : "ابدأ القصة");
            string csub = m.menu_paused ? "رجوع للعبة من مكانك" : (m.menu_has_save ? m.menu_save_line : "أول يوم في الحارة");
            L.Add(new MItem { key = "continue", label = cont, sub = csub, r = new Rect(x, y, w, h), style = 1, delay = 0f });
            L.Add(new MItem { key = "missions", label = "المهمات", sub = "اختار أي مهمة فتحتها", r = new Rect(x, y + (h + gap), w, h), delay = 0.06f });
            L.Add(new MItem { key = "free", label = "العالم المفتوح", sub = "من غير مهمات، اتحرك براحتك", r = new Rect(x, y + 2 * (h + gap), w, h), delay = 0.12f });
            L.Add(new MItem { key = "settings", label = "الإعدادات", sub = "الجرافيك والصوت", r = new Rect(x, y + 3 * (h + gap), w, h), delay = 0.18f });
        }
        return L;
    }

    // a tap on the menu: the key of the item under it, or ""
    public string MenuTap(Vector2 screen)
    {
        Vector2 p = ToCanvas(screen);
        if (UpdShown) return UpdTap(p, CanvasSize);
        if (st.menu_page_t < 0.2f) return "";
        foreach (var it in MenuLayout(CanvasSize))
            if (!string.IsNullOrEmpty(it.key) && it.r.Contains(p)) return it.key;
        return "";
    }

    static float EaseOut(float k) { k = Mathf.Clamp01(k); return 1f - (1f - k) * (1f - k) * (1f - k); }

    void DrawTitle(Mesh2 m2, Vector2 s)
    {
        var m = st;
        float t = m.menu_t;
        float fadeIn = EaseOut(t / 0.9f);

        // the band: clear on the left where the street (or the key art) shows, dark behind the
        // menu on the right; a few wide steps of a smooth ramp, so the dark comes in along a curve
        bool art = MenuArtOn;
        // on the key art the main page keeps his face clear; the mission list and the settings
        // are wider, so their dark starts further left and goes deeper
        bool subPage = m.menu_page == "missions" || m.menu_page == "settings";
        float bandX = s.x * (art ? (subPage ? 0.24f : 0.44f) : 0.30f);
        float bandMax = art ? (subPage ? 0.92f : 0.88f) : 0.86f;
        float[] at = { 0f, 0.25f, 0.5f, 0.75f, 1f };
        for (int i = 0; i < at.Length - 1; i++)
        {
            float x0 = bandX + (s.x - bandX) * at[i], x1 = bandX + (s.x - bandX) * at[i + 1];
            float a0 = Mathf.SmoothStep(0f, bandMax, at[i]) * fadeIn, a1 = Mathf.SmoothStep(0f, bandMax, at[i + 1]) * fadeIn;
            m2.RectH(x0, 0, x1 - x0, s.y, C(0.03f, 0.02f, 0.01f, a0), C(0.03f, 0.02f, 0.01f, a1));
        }
        if (art)
        {
            // the picture is bright; shade its top and bottom so the bars and the small text sit
            // on dark, and the eye goes to his face
            m2.RectV(0, 0, s.x, 150f, C(0f, 0f, 0f, 0.5f * fadeIn), C(0f, 0f, 0f, 0f));
            m2.RectV(0, s.y * 0.58f, s.x, s.y * 0.42f, C(0f, 0f, 0f, 0f), C(0.02f, 0.01f, 0f, 0.7f * fadeIn));
        }
        // letterbox bars, the film look
        float bar = 38f * fadeIn;
        m2.Rect(0, 0, s.x, bar, C(0, 0, 0, 0.92f));
        m2.Rect(0, s.y - bar, s.x, bar, C(0, 0, 0, 0.92f));

        float right = s.x - MenuMargin;
        float slide = (1f - EaseOut((t - 0.15f) / 0.7f)) * 50f;
        float ta = Mathf.Clamp01((t - 0.15f) / 0.6f);
        // title: the drawn logo (its own quad, HudMenuArt.cs); the plain text only if it is missing
        string sub = m.menu_page == "missions" ? "المهمات" : (m.menu_page == "settings" ? "الإعدادات" : "حي الباشوات — الجيزة");
        if (MenuLogoOn)
        {
            Rect lr = MenuLogoRect(s);
            float subY = lr.yMax + 32f;
            m2.Text(right - 640f + slide + 2f, subY + 2f, sub, 28, C(0f, 0f, 0f, 0.6f * ta), 2, 640f);
            m2.Text(right - 640f + slide, subY, sub, 28, C(1f, 1f, 1f, 0.9f * ta), 2, 640f);
        }
        else
        {
            string title = "جاتا بالمصري";
            m2.Text(right - 640f + 3f + slide, 150f + 3f, title, 78, C(0.1f, 0.03f, 0f, 0.7f * ta), 2, 640f);
            m2.Text(right - 640f + slide, 150f, title, 78, C(1f, 0.82f, 0.32f, ta), 2, 640f);
            float lw = 320f * EaseOut((t - 0.35f) / 0.6f);
            m2.Rect(right - lw + slide, 170f, lw, 3f, C(1f, 0.8f, 0.4f, ta));
            m2.Text(right - 640f + slide, 212f, sub, 28, C(1f, 1f, 1f, 0.85f * ta), 2, 640f);
        }

        if (m.menu_page == "settings")
        {
            string[] rows = { "الجرافيك", "الموسيقى", "الأصوات", "الاهتزاز" };
            for (int i = 0; i < rows.Length; i++)
                m2.Text(right - 200f, 250f + i * 70f + 34f, rows[i], 28, C(1f, 1f, 1f, 0.92f * ta), 2, 200f);
        }

        foreach (var it in MenuLayout(s))
        {
            float k = EaseOut((m.menu_page_t - it.delay) / 0.5f);
            if (k <= 0f) continue;
            var r = it.r;
            float ox = (1f - k) * 60f;
            float x = r.x + ox, y = r.y, w = r.width, h = r.height;
            switch (it.style)
            {
                case 1:   // primary: gold
                    m2.Rect(x + 4, y + 5, w, h, C(0, 0, 0, 0.45f * k));
                    m2.Rect(x, y, w, h, C(0.98f, 0.76f, 0.24f, k));
                    m2.Rect(x, y, w, 4, C(1f, 0.92f, 0.62f, k));
                    m2.Text(x, y + 36, it.label, 32, C(0.14f, 0.07f, 0.02f, k), 2, w - 24f);
                    if (!string.IsNullOrEmpty(it.sub)) m2.Text(x, y + 61, it.sub, 18, C(0.25f, 0.14f, 0.05f, 0.9f * k), 2, w - 24f);
                    break;
                case 2:   // option
                case 3:   // option, chosen
                    bool on = it.style == 3;
                    m2.Rect(x, y, w, h, on ? C(0.98f, 0.76f, 0.24f, k) : C(1f, 1f, 1f, 0.08f * k));
                    m2.RectOutline(x, y, w, h, 1.5f, on ? C(1f, 0.9f, 0.6f, k) : C(1f, 1f, 1f, 0.3f * k));
                    m2.Text(x, y + 33, it.label, 24, on ? C(0.14f, 0.07f, 0.02f, k) : C(1f, 1f, 1f, 0.9f * k), 1, w);
                    break;
                case 4:   // danger
                    m2.Rect(x, y, w, h, C(0.55f, 0.08f, 0.06f, (m.menu_confirm_reset ? 0.95f : 0.6f) * k));
                    m2.RectOutline(x, y, w, h, 1.5f, C(1f, 0.5f, 0.4f, 0.6f * k));
                    m2.Text(x, y + 37, it.label, 24, C(1f, 1f, 1f, k), 1, w);
                    break;
                case 5:   // a mission still locked
                case 6:   // a mission that can be played
                    bool lockd = it.style == 5;
                    bool doneM = it.tag == "خلصت";
                    m2.Rect(x, y, w, h, C(0f, 0f, 0f, (lockd ? 0.35f : 0.55f) * k));
                    m2.Rect(x + w - 4f, y, 4f, h, lockd ? C(1f, 1f, 1f, 0.15f * k) : C(1f, 0.8f, 0.3f, k));
                    float cx = x + w - 38f, cy = y + h * 0.5f;
                    m2.Circle(cx, cy, 20f, lockd ? C(1f, 1f, 1f, 0.12f * k) : C(1f, 0.8f, 0.3f, 0.95f * k));
                    int idx = Mathf.RoundToInt((y - 250f) / 70f);
                    m2.Text(cx - 20f, cy + 9f, ArNum(idx + 1), 24, lockd ? C(1f, 1f, 1f, 0.5f * k) : C(0.14f, 0.07f, 0.02f, k), 1, 40f);
                    m2.Text(x, y + 38f, it.label, 26, C(1f, 1f, 1f, (lockd ? 0.45f : 1f) * k), 2, w - 76f);
                    Color tagC = doneM ? new Color(0.55f, 1f, 0.5f) : (lockd ? new Color(1f, 1f, 1f, 0.4f) : new Color(1f, 0.82f, 0.35f));
                    m2.Text(x + 18f, y + 30f, it.tag, 20, C(tagC.r, tagC.g, tagC.b, tagC.a * k), 0, 120f);
                    m2.Text(x + 18f, y + 52f, it.sub, 16, C(1f, 1f, 1f, 0.5f * k), 0, 120f);
                    break;
                default:  // plain: dark glass with a gold edge on the reading side
                    m2.Rect(x, y, w, h, C(0f, 0f, 0f, 0.5f * k));
                    m2.Rect(x + w - 4f, y, 4f, h, C(1f, 0.8f, 0.3f, k));
                    m2.RectOutline(x, y, w, h, 1f, C(1f, 1f, 1f, 0.12f * k));
                    if (!string.IsNullOrEmpty(it.sub))
                    {
                        m2.Text(x, y + 36, it.label, 30, C(1f, 1f, 1f, k), 2, w - 24f);
                        m2.Text(x, y + 61, it.sub, 17, C(1f, 1f, 1f, 0.55f * k), 2, w - 24f);
                    }
                    else m2.Text(x, y + h * 0.5f + 10f, it.label, 26, C(1f, 1f, 1f, k), 1, w);
                    break;
            }
        }

        if (!string.IsNullOrEmpty(m.menu_note) && m.menu_note_t > 0f)
        {
            float tw = Mesh2.TextWidth(m.menu_note, 22) + 44f;
            m2.Rect(right - tw, s.y - 120f, tw, 40f, C(0, 0, 0, 0.7f * Mathf.Clamp01(m.menu_note_t)));
            m2.Text(right - tw, s.y - 93f, m.menu_note, 22, C(1f, 0.9f, 0.6f, Mathf.Clamp01(m.menu_note_t)), 1, tw);
        }
        if (m.menu_page == "main") m2.Text(right - 400f, s.y - bar - 14f, "نسخة تجريبية — ٢٠٢٦", 17, C(1, 1, 1, 0.45f * ta), 2, 400f);

        if (UpdShown) DrawUpdate(m2, s);

        // the opening: up out of black
        float black = m.menu_black;
        if (black > 0f) m2.Rect(0, 0, s.x, s.y, C(0, 0, 0, black));
    }
}
