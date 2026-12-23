using UnityEngine;

// The front menu's two pictures. Like the album photo they are textures, so they cannot ride in
// the glyph mesh; each is a quad of its own on the UI layer:
//   the key art (Resources/Menu/menu_art, the owner's icon picture) fills the screen behind the
//   menu, drawn before the glyph mesh, only on the front menu (not when paused over the game);
//   the logo (Resources/Menu/menu_logo, «جاتا بالمصري», tools/menu_art.py) sits over it at the
//   top of the menu column, drawn after the glyph mesh.
public partial class Hud
{
    MeshRenderer artMr, logoMr;
    Texture2D artTex, logoTex;
    bool menuArtTried;

    void LoadMenuArt()
    {
        if (menuArtTried) return;
        menuArtTried = true;
        artTex = Resources.Load<Texture2D>("Menu/menu_art");
        logoTex = Resources.Load<Texture2D>("Menu/menu_logo");
        Debug.Log("[menu] art " + (artTex != null ? artTex.width + "x" + artTex.height : "missing")
            + " logo " + (logoTex != null ? logoTex.width + "x" + logoTex.height : "missing"));
    }

    // the key art covers the street on the front menu
    public bool MenuArtOn { get { LoadMenuArt(); return st.title_on && !st.menu_paused && artTex != null; } }
    bool MenuLogoOn { get { LoadMenuArt(); return st.title_on && logoTex != null; } }

    MeshRenderer MenuQuad(string name, Texture2D tex, int queue)
    {
        var go = new GameObject(name);
        go.layer = 5;
        go.transform.SetParent(transform, false);
        var qf = go.AddComponent<MeshFilter>();
        var qr = go.AddComponent<MeshRenderer>();
        var q = new Mesh(); q.name = name; q.MarkDynamic();
        q.vertices = new[] { new Vector3(-0.5f, -0.5f, 0), new Vector3(0.5f, -0.5f, 0), new Vector3(0.5f, 0.5f, 0), new Vector3(-0.5f, 0.5f, 0) };
        q.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
        q.triangles = new[] { 0, 1, 2, 0, 2, 3 };
        q.colors = new[] { Color.white, Color.white, Color.white, Color.white };
        qf.sharedMesh = q;
        var proto = Resources.Load<Material>("PhotoMat");
        var mat = proto != null ? new Material(proto) : new Material(Shader.Find("Unlit/Transparent"));
        mat.mainTexture = tex;
        mat.renderQueue = queue;   // Game/Ui is Overlay (4000): the art goes before it, the logo after
        qr.sharedMaterial = mat;
        qr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        qr.receiveShadows = false;
        return qr;
    }

    // a quad over canvas rect a (y down), with alpha
    static void SetMenuQuad(MeshRenderer qr, Rect a, float alpha, float uiScale, int w, int h)
    {
        var q = qr.GetComponent<MeshFilter>().sharedMesh;
        var c = new Color(1f, 1f, 1f, Mathf.Clamp01(alpha));
        q.colors = new[] { c, c, c, c };
        qr.transform.localPosition = new Vector3((a.x + a.width * 0.5f) * uiScale - w * 0.5f, h * 0.5f - (a.y + a.height * 0.5f) * uiScale, -0.2f);
        qr.transform.localScale = new Vector3(a.width * uiScale, a.height * uiScale, 1f);
    }

    // where the art sits: it covers the canvas, the man's face (x 0.43, y 0.22 of the picture)
    // placed about a third in from the left and a third down, a slow push-in over 40 seconds
    Rect MenuArtRect(Vector2 s)
    {
        float zoom = 1f + 0.06f * (0.5f - 0.5f * Mathf.Cos(st.menu_t * Mathf.PI * 2f / 40f));
        float size = Mathf.Max(s.x, s.y) * zoom;
        float left = Mathf.Clamp(0.34f * s.x - 0.43f * size, s.x - size, 0f);
        float top = Mathf.Clamp(0.36f * s.y - 0.22f * size, s.y - size, 0f);
        return new Rect(left, top, size, size);
    }

    // the logo: big on the main page, smaller over the mission list and the settings
    public Rect MenuLogoRect(Vector2 s)
    {
        bool main = st.menu_page != "missions" && st.menu_page != "settings";
        float lw = main ? 320f : 230f;
        float lh = logoTex != null ? lw * logoTex.height / (float)logoTex.width : lw * 0.6f;
        float right = s.x - MenuMargin;
        return new Rect(right - lw, main ? 24f : 36f, lw, lh);
    }

    void PlaceMenuArt(float uiScale, int w, int h, Vector2 s)
    {
        bool visible = mr == null || mr.enabled;
        bool art = visible && MenuArtOn, logo = visible && MenuLogoOn && !UpdShown;
        if (!art) { if (artMr != null && artMr.enabled) artMr.enabled = false; }
        else
        {
            if (artMr == null) artMr = MenuQuad("menuArt", artTex, 3999);
            artMr.enabled = true;
            SetMenuQuad(artMr, MenuArtRect(s), 1f, uiScale, w, h);
        }
        if (!logo) { if (logoMr != null && logoMr.enabled) logoMr.enabled = false; }
        else
        {
            if (logoMr == null) logoMr = MenuQuad("menuLogo", logoTex, 4001);
            logoMr.enabled = true;
            float t = st.menu_t;
            float k = EaseOut((t - 0.1f) / 0.7f);
            float slide = (1f - EaseOut((t - 0.15f) / 0.7f)) * 50f;
            Rect r = MenuLogoRect(s);
            float sc = 1f + 0.22f * (1f - k);
            var c = r.center + new Vector2(slide, 0f);
            r = new Rect(c.x - r.width * sc * 0.5f, c.y - r.height * sc * 0.5f, r.width * sc, r.height * sc);
            // the logo is drawn after the glyph mesh, so it fades with the opening black itself
            SetMenuQuad(logoMr, r, k * (1f - st.menu_black), uiScale, w, h);
        }
    }
}
