using System.Collections.Generic;
using UnityEngine;

// The gun shop's counter (a panel over the paused game) and the arrested / knocked-out screen.
public partial class Hud
{
    struct ShopRow { public string key, name, sub; public int price; public Rect r; public bool owned, locked; }

    List<ShopRow> ShopLayout(Vector2 s)
    {
        var L = new List<ShopRow>();
        var m = st;
        string[] names = { "شومة", "ماسورة حديد", "مضرب", "مسدس", "طلق" };
        string[] subs = { "ضربتين وبيقع", "أتقل من الشومة", "ضربة واحدة وبيقع", "١٢ طلقة", "١٢ طلقة للمسدس" };
        float w = 620f, h = 62f, x = (s.x - w) * 0.5f, y = 196f;
        for (int i = 0; i < Elosta.GameRoot.ShopKeys.Length; i++)
        {
            string k = Elosta.GameRoot.ShopKeys[i];
            L.Add(new ShopRow {
                key = k, name = names[i], sub = subs[i] + (k == "ammo" && m.shop_owned == "pistol" ? " — معاك " + ArNum(m.shop_ammo) : ""),
                price = Elosta.GameRoot.ShopPrice[i], r = new Rect(x, y + i * (h + 10f), w, h),
                owned = k == m.shop_owned, locked = k == "ammo" && m.shop_owned != "pistol" });
        }
        L.Add(new ShopRow { key = "close", name = "اقفل", r = new Rect((s.x - 220f) * 0.5f, y + 5 * (h + 10f) + 12f, 220f, 56f) });
        return L;
    }

    public string ShopTap(Vector2 screen)
    {
        if (st.shop_t < 0.15f) return "";
        Vector2 p = ToCanvas(screen);
        foreach (var r in ShopLayout(CanvasSize)) if (r.r.Contains(p)) return r.key;
        return "";
    }

    void DrawShop(Mesh2 m2, Vector2 s)
    {
        var m = st;
        m2.Rect(0, 0, s.x, s.y, C(0, 0, 0, 0.55f));
        float w = 700f, x = (s.x - w) * 0.5f;
        m2.Rect(x, 96f, w, s.y - 150f, C(0.07f, 0.06f, 0.05f, 0.94f));
        m2.Rect(x, 96f, w, 4f, C(0.85f, 0.2f, 0.15f));
        m2.Text(x, 146f, "محل السلاح", 38, C(1f, 0.85f, 0.45f), 1, w);
        m2.Text(x + 30f, 146f, ArNum(m.shop_cash) + " ج", 26, C(0.62f, 1f, 0.52f), 0, 200f);
        foreach (var r in ShopLayout(s))
        {
            var R = r.r;
            if (r.key == "close")
            {
                m2.Rect(R.x, R.y, R.width, R.height, C(1f, 1f, 1f, 0.1f));
                m2.RectOutline(R.x, R.y, R.width, R.height, 1.5f, C(1f, 1f, 1f, 0.35f));
                m2.Text(R.x, R.y + 37f, r.name, 26, C(1, 1, 1), 1, R.width);
                continue;
            }
            bool afford = m.shop_cash >= r.price;
            float a = r.locked ? 0.45f : 1f;
            m2.Rect(R.x, R.y, R.width, R.height, r.owned ? C(0.25f, 0.22f, 0.08f, 0.9f) : C(1f, 1f, 1f, 0.06f));
            m2.Rect(R.x + R.width - 4f, R.y, 4f, R.height, C(0.85f, 0.2f, 0.15f, a));
            m2.Text(R.x, R.y + 30f, r.name, 26, C(1f, 1f, 1f, a), 2, R.width - 22f);
            m2.Text(R.x, R.y + 53f, r.sub, 16, C(1f, 1f, 1f, 0.55f * a), 2, R.width - 22f);
            string tag = r.owned ? "معاك" : ArNum(r.price) + " ج";
            var tc = r.owned ? C(1f, 0.85f, 0.4f) : (afford ? C(0.62f, 1f, 0.52f, a) : C(1f, 0.45f, 0.4f, a));
            m2.Text(R.x + 22f, R.y + 40f, tag, 24, tc, 0, 160f);
        }
        if (!string.IsNullOrEmpty(m.shop_note) && m.shop_note_t > 0f)
        {
            float tw = Mesh2.TextWidth(m.shop_note, 22) + 40f;
            m2.Rect((s.x - tw) * 0.5f, s.y - 92f, tw, 40f, C(0, 0, 0, 0.8f));
            m2.Text((s.x - tw) * 0.5f, s.y - 65f, m.shop_note, 22, C(1f, 0.9f, 0.6f), 1, tw);
        }
    }

    void DrawHurt(Mesh2 m2, Vector2 s)
    {
        var m = st;
        float a = Mathf.Clamp01(m.hurt_t / 0.5f) * 0.55f;
        if (m.health < 30f && m.health > 0f) a = Mathf.Max(a, (0.18f + 0.12f * Mathf.Sin(Time.unscaledTime * 5f)) * (1f - m.health / 30f) + 0.06f);
        if (a <= 0.005f) return;
        Color32 red = C(0.75f, 0f, 0f, a);
        Color32 clear = C(0.75f, 0f, 0f, 0f);
        float e = Mathf.Min(s.x, s.y) * 0.22f;
        m2.RectH(0, 0, e, s.y, red, clear);
        m2.RectH(s.x - e, 0, e, s.y, clear, red);
        m2.RectV(0, 0, s.x, e * 0.8f, red, clear);
        m2.RectV(0, s.y - e * 0.8f, s.x, e * 0.8f, clear, red);
    }

    // ---- the message card at the top: slides down, holds, slides back up ----
    void DrawToast(Mesh2 m2, Vector2 s)
    {
        var m = st;
        float left = m.msg_t;
        float total = 3.0f;
        float age = total - left;
        float inK = Mathf.Clamp01(age / 0.25f);
        float outK = Mathf.Clamp01(left / 0.35f);
        float k = Mathf.Min(1f - (1f - inK) * (1f - inK), outK);
        if (k <= 0f) return;
        string lab = string.IsNullOrEmpty(m.msg_label) ? "إشعار" : m.msg_label;
        Color acc;
        switch (lab)
        {
            case "الشرطة": acc = new Color(0.35f, 0.6f, 1f); break;
            case "فلوس": acc = new Color(0.55f, 1f, 0.5f); break;
            case "الصحة": acc = new Color(1f, 0.45f, 0.45f); break;
            case "سلاح": acc = new Color(1f, 0.55f, 0.3f); break;
            case "توصيل": acc = new Color(1f, 0.7f, 0.25f); break;
            case "عربية": acc = new Color(0.9f, 0.9f, 0.95f); break;
            default: acc = new Color(1f, 0.85f, 0.4f); break;
        }
        float tw = Mathf.Max(Mesh2.TextWidth(m.msg, 24), Mesh2.TextWidth(lab, 16)) + 60f;
        float w = Mathf.Clamp(tw, 300f, s.x - 700f);
        float h = 66f;
        float x = (s.x - w) * 0.5f;
        float y = Mathf.Lerp(-h - 10f, 18f, k);
        float a = Mathf.Min(1f, outK * 1.2f);
        m2.Rect(x + 3f, y + 4f, w, h, C(0, 0, 0, 0.35f * a));
        m2.Rect(x, y, w, h, C(0.06f, 0.06f, 0.07f, 0.88f * a));
        m2.Rect(x + w - 5f, y, 5f, h, C(acc.r, acc.g, acc.b, a));
        m2.Text(x, y + 33f, m.msg, 24, C(1f, 1f, 1f, a), 2, w - 22f);
        m2.Text(x, y + 57f, lab, 16, C(acc.r, acc.g, acc.b, 0.95f * a), 2, w - 22f);
    }

    // ---- «اتقبض عليك» / «اتبهدلت» ----
    void DrawOver(Mesh2 m2, Vector2 s)
    {
        var m = st;
        float t = m.over_t;
        if (t >= 4.2f)
        {
            m2.Rect(0, 0, s.x, s.y, C(0, 0, 0, Mathf.Clamp01(1f - (t - 4.2f) / 0.9f)));
            return;
        }
        // the colour drains: a grey wash over the slowed world
        float wash = Mathf.Clamp01(t / 0.6f);
        m2.Rect(0, 0, s.x, s.y, C(0.12f, 0.12f, 0.13f, 0.55f * wash));
        float bar = 70f * Mathf.Clamp01(t / 0.5f);
        m2.Rect(0, 0, s.x, bar, C(0, 0, 0, 0.95f));
        m2.Rect(0, s.y - bar, s.x, bar, C(0, 0, 0, 0.95f));
        bool busted = m.over_kind == "busted";
        string title = busted ? "اتقبض عليك" : "اتبهدلت";
        float k = Mathf.Clamp01((t - 0.3f) / 0.35f);
        if (k > 0f)
        {
            float size = Mathf.Lerp(150f, 96f, 1f - (1f - k) * (1f - k));
            Color tc = busted ? new Color(0.55f, 0.75f, 1f) : new Color(1f, 0.3f, 0.25f);
            m2.Text(0f + 4f, s.y * 0.5f + 4f, title, (int)size, C(0, 0, 0, 0.7f * k), 1, s.x);
            m2.Text(0f, s.y * 0.5f, title, (int)size, C(tc.r, tc.g, tc.b, k), 1, s.x);
        }
        if (t > 1.6f && m.over_lines != null)
        {
            for (int i = 0; i < m.over_lines.Length; i++)
            {
                float li = Mathf.Clamp01((t - 1.6f - i * 0.35f) / 0.3f);
                m2.Text(0f, s.y * 0.5f + 70f + i * 38f, m.over_lines[i], 28, C(1f, 1f, 1f, 0.9f * li), 1, s.x);
            }
        }
        // to black and back up
        float black = t < 3.6f ? 0f : (t < 4.2f ? (t - 3.6f) / 0.6f : Mathf.Clamp01(1f - (t - 4.2f) / 0.9f));
        if (black > 0f) m2.Rect(0, 0, s.x, s.y, C(0, 0, 0, black));
    }
}
