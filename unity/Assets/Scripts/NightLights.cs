using System.Collections.Generic;
using UnityEngine;

namespace Elosta
{
    // The city at night. A phone renders one or two real lights per object at most, so the
    // street lamps alone left the road black between them. The light you see is drawn instead:
    //   - a warm pool on the ground under every lamp and a soft glow round its head
    //   - pools of shop light along both pavements, and the shop signs lit
    //   - headlights (a glow at each lamp and a long pool on the road ahead) and red tail lights
    //     on every car
    //   - lit windows on the outer blocks (Game/Facade reads _GameNight)
    // Everything is additive, so the night stays readable without lifting the dark sky.
    [ExecuteAlways]
    public class NightLights : MonoBehaviour
    {
        public static NightLights I;
        public float night;
        bool built;
        Material poolMat, haloMat, shopMat, headMat, headPoolMat, tailMat, roadMat;
        readonly List<Transform> halos = new List<Transform>();
        readonly List<Material> signMats = new List<Material>();
        readonly List<Material> shopTexMats = new List<Material>();
        // the Cairo Tower lit for the night: its lattice washed gold from below, the crown bright
        readonly List<Material> towerBody = new List<Material>();
        readonly List<Material> towerCrown = new List<Material>();
        Material towerWashMat;
        Transform haloRoot;

        static readonly Color LampCol = new Color(1f, 0.78f, 0.45f);
        static readonly Color ShopCol = new Color(1f, 0.86f, 0.62f);

        void OnEnable() { I = this; }

        static Material NewAdd()
        {
            var sh = Shader.Find("Game/FxPuff");
            if (sh == null) sh = Shader.Find("Sprites/Default");
            var m = new Material(sh);
            m.SetFloat("_Shape", 0f);
            m.SetFloat("_SrcBlend", 1f);
            m.SetFloat("_DstBlend", 1f);
            m.renderQueue = 3005;
            return m;
        }

        static Mesh quad;
        static GameObject Quad(string name, Transform parent, Material m)
        {
            if (quad == null)
            {
                var tmp = GameObject.CreatePrimitive(PrimitiveType.Quad);
                quad = tmp.GetComponent<MeshFilter>().sharedMesh;
                if (Application.isPlaying) Object.Destroy(tmp); else Object.DestroyImmediate(tmp);
            }
            var g = new GameObject(name);
            if (parent != null) g.transform.SetParent(parent, false);
            g.AddComponent<MeshFilter>().sharedMesh = quad;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return g;
        }

        // a pool of light lying on the ground
        GameObject Pool(Transform parent, Vector3 at, float w, float l, Material m, float yaw = 0f)
        {
            var g = Quad("pool", parent, m);
            g.transform.position = at;
            g.transform.rotation = Quaternion.Euler(90f, yaw, 0f);
            g.transform.localScale = new Vector3(w, l, 1f);
            return g;
        }

        void Build()
        {
            built = true;
            poolMat = NewAdd(); haloMat = NewAdd(); shopMat = NewAdd(); roadMat = NewAdd();
            headMat = NewAdd(); headPoolMat = NewAdd(); tailMat = NewAdd();
            var root = new GameObject("NightLights").transform;
            haloRoot = root;

            // the lamps: every point light the world builder placed
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (l.type != LightType.Point || l.GetComponentInParent<Car>() != null) continue;
                if (l.transform.root.name == "Explosion" || l.transform.root.name == "Muzzle") continue;
                Vector3 p = l.transform.position;
                if (p.y < 2f) continue;
                float gy = Mathf.Abs(p.x) < 6f || Mathf.Abs(p.z) > 72f ? 0.045f : 0.19f;
                Pool(root, new Vector3(p.x, gy, p.z), 9f, 9f, poolMat);
                var h = Quad("halo", root, haloMat);
                h.transform.position = p;
                h.transform.localScale = Vector3.one * 1.6f;
                halos.Add(h.transform);
            }
            // the bridge's rail lamps over the Nile, and their light on its deck
            for (int bi = 0; bi < 5; bi++)
                foreach (float bx in new[] { -7.8f, 7.8f })
                {
                    var bh = Quad("halo", root, haloMat);
                    bh.transform.position = new Vector3(bx, 4.8f, 94f + bi * 10f);
                    bh.transform.localScale = Vector3.one * 1.5f;
                    halos.Add(bh.transform);
                    Pool(root, new Vector3(bx * 0.6f, 0.40f, 94f + bi * 10f), 7f, 8f, poolMat);
                }
            // the avenue's road lit end to end, the way a lamp-lined Cairo street reads at night
            for (float z = -68f; z <= 68f; z += 9f)
                foreach (float lx in new[] { -2.6f, 2.6f })
                    Pool(root, new Vector3(lx, 0.045f, z + (lx > 0f ? 4.5f : 0f)), 7.5f, 11f, roadMat);
            // shop light spilling onto both pavements of the avenue
            for (float z = -66f; z <= 66f; z += 8.5f)
                foreach (float sx in new[] { -1f, 1f })
                    Pool(root, new Vector3(sx * 7.6f, 0.2f, z + (sx > 0 ? 3f : 0f)), 3.6f, 6.5f, shopMat);
            // the outer roads get a lamp pool every so often as well
            for (float x = -196f; x <= 196f; x += 22f)
                Pool(root, new Vector3(x, 0.05f, 84f), 10f, 10f, poolMat);
            for (float z = 100f; z <= 248f; z += 22f)
                Pool(root, new Vector3(-196f, 0.05f, z), 10f, 10f, poolMat);

            // shop signs and shop interiors glow (the street kit's own materials)
            var seen = new HashSet<Material>();
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                foreach (var m in r.sharedMaterials)
                {
                    if (m == null || seen.Contains(m) || m.mainTexture == null) continue;
                    seen.Add(m);
                    string tn = m.mainTexture.name.ToLowerInvariant();
                    if (r.gameObject.name == "shop_sign") signMats.Add(m);
                    else if (tn.Contains("shop_albedo")) shopTexMats.Add(m);
                }
            }
            foreach (var m in signMats) Glow(m, 0f);
            foreach (var m in shopTexMats) Glow(m, 0f);
            BuildTower(root);
            Debug.Log("NIGHT lamps=" + halos.Count + " signs=" + signMats.Count + " shops=" + shopTexMats.Count);
        }

        // The tower: the world builder names its model lm-cairo-tower and its materials after the
        // Blender ones (tower_concrete, tower_glass ...). The lattice shaft and the white parts glow
        // gold through their own texture, so the lattice pattern stays; the glass crown glows
        // brighter; a warm wash of floodlight lies on the plaza round its foot.
        void BuildTower(Transform root)
        {
            var tower = GameObject.Find("lm-cairo-tower");
            if (tower == null) { Debug.Log("NIGHT tower not found"); return; }
            var seen = new HashSet<Material>();
            foreach (var r in tower.GetComponentsInChildren<Renderer>())
                foreach (var m in r.sharedMaterials)
                {
                    if (m == null || !seen.Add(m)) continue;
                    string n = m.name.ToLowerInvariant();
                    if (n.Contains("red")) continue;   // the beacon is lit day and night already
                    if (n.Contains("glass")) towerCrown.Add(m);
                    else if (n.Contains("concrete") || n.Contains("white") || n.Contains("core")) towerBody.Add(m);
                }
            foreach (var m in towerBody) Glow(m, 0f);
            foreach (var m in towerCrown) Glow(m, 0f);
            towerWashMat = NewAdd();
            Vector3 p = tower.transform.position;
            Pool(root, new Vector3(p.x, p.y + 0.06f, p.z), 34f, 34f, towerWashMat);
            Debug.Log("NIGHT tower body=" + towerBody.Count + " crown=" + towerCrown.Count);
        }

        static void Glow(Material m, float k) { Glow(m, Color.white * k); }

        static void Glow(Material m, Color c)
        {
            float k = c.maxColorComponent;
            if (m.HasProperty("_EmissionColor"))
            {
                if (m.GetTexture("_EmissionMap") == null && m.HasProperty("_EmissionMap")) m.SetTexture("_EmissionMap", m.mainTexture);
                m.SetColor("_EmissionColor", c);
                if (k > 0.001f) m.EnableKeyword("_EMISSION"); else m.DisableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            else if (m.HasProperty("emissiveFactor"))
            {
                if (m.HasProperty("emissiveTexture") && m.GetTexture("emissiveTexture") == null) m.SetTexture("emissiveTexture", m.mainTexture);
                m.SetColor("emissiveFactor", c);
                if (k > 0.001f) m.EnableKeyword("_EMISSION"); else m.DisableKeyword("_EMISSION");
            }
        }

        // the cars' own lamps: added to each car the first time it is seen
        public void AddCarLights(Car c, Vector3 center, Vector3 ext)
        {
            if (!built) Build();
            var g = new GameObject("carLights");
            g.transform.SetParent(c.transform, false);
            float front = center.z + ext.z, back = center.z - ext.z;
            float y = center.y - ext.y * 0.15f;
            float sx = Mathf.Max(0.3f, ext.x - 0.32f);
            foreach (float s in new[] { -1f, 1f })
            {
                var h = Quad("head", g.transform, headMat);
                h.transform.localPosition = new Vector3(s * sx, y, front + 0.04f);
                h.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                h.transform.localScale = Vector3.one * 0.55f;
                var t = Quad("tail", g.transform, tailMat);
                t.transform.localPosition = new Vector3(s * sx, y + 0.1f, back - 0.04f);
                t.transform.localScale = Vector3.one * 0.38f;
            }
            var p = Quad("beam", g.transform, headPoolMat);
            p.transform.localPosition = new Vector3(0f, center.y - ext.y + 0.06f, front + 5.2f);
            p.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            p.transform.localScale = new Vector3(3.4f, 10f, 1f);
        }

        public void Set(float n)
        {
            night = n;
            Shader.SetGlobalFloat("_GameNight", n);
            // 1.1: the night street is wet, so the lamps and shop signs shine back off the asphalt
            Shader.SetGlobalFloat("_GameWet", 0.6f * Mathf.Clamp01(n * 1.6f));
            if (n > 0.02f && !built) Build();
            if (!built) return;
            // the lamps come up as the light goes, a touch before full dark
            float k = Mathf.Clamp01(n * 1.6f);
            poolMat.color = new Color(LampCol.r, LampCol.g, LampCol.b, 0.6f * k);
            roadMat.color = new Color(LampCol.r, LampCol.g, LampCol.b, 0.26f * k);
            haloMat.color = new Color(LampCol.r, LampCol.g, LampCol.b, 0.9f * k);
            shopMat.color = new Color(ShopCol.r, ShopCol.g, ShopCol.b, 0.42f * k);
            headMat.color = new Color(1f, 0.96f, 0.86f, 1f * k);
            headPoolMat.color = new Color(1f, 0.93f, 0.78f, 0.30f * k);
            tailMat.color = new Color(1f, 0.1f, 0.06f, 0.95f * k);
            foreach (var m in signMats) if (m != null) Glow(m, 0.85f * k);
            foreach (var m in shopTexMats) if (m != null) Glow(m, 0.45f * k);
            foreach (var m in towerBody) if (m != null) Glow(m, new Color(1f, 0.70f, 0.36f) * (0.62f * k));
            foreach (var m in towerCrown) if (m != null) Glow(m, new Color(1f, 0.86f, 0.58f) * (1.05f * k));
            if (towerWashMat != null) towerWashMat.color = new Color(1f, 0.74f, 0.40f, 0.55f * k);
            if (haloRoot != null && haloRoot.gameObject.activeSelf != (k > 0.01f)) haloRoot.gameObject.SetActive(k > 0.01f);
        }

        void LateUpdate()
        {
            if (!built || night < 0.02f) return;
            var cam = Camera.main;
            if (cam == null) return;
            Vector3 cp = cam.transform.position;
            foreach (var h in halos)
                if (h != null) h.rotation = Quaternion.LookRotation(h.position - cp);
        }
    }
}
