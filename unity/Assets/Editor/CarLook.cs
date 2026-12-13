using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Elosta
{
    // A newer look for the cars, applied to every car as the scene is built:
    //   - body: Game/CarPaint, glossy metallic paint with a clear-coat edge on the panels and
    //     satin black on the trim (PaintBody still tints it: the material keeps "body_pbr" in
    //     its name and the paint is _Color)
    //   - glass: dark tinted, transparent and mirror-smooth instead of near-white
    //   - lamps: lit (head white, tail red, from the light atlas) so they read by day too
    //   - tyres: black rubber, and on each one a five-spoke alloy wheel with a bright lip
    public static class CarLook
    {
        static readonly Dictionary<Material, Material> swap = new Dictionary<Material, Material>();
        static Material rimMat, rimDark, rimHub;
        static Mesh cyl, cube;

        static Texture Tex(Material m, params string[] names)
        {
            foreach (var n in names) if (m.HasProperty(n) && m.GetTexture(n) != null) return m.GetTexture(n);
            return m.mainTexture;
        }

        static Material Convert(Material src)
        {
            Material dst;
            if (swap.TryGetValue(src, out dst)) return dst;
            string n = src.name.ToLowerInvariant();
            if (n.Contains("body_pbr"))
            {
                dst = new Material(Shader.Find("Game/CarPaint"));
                dst.SetTexture("_MainTex", Tex(src, "baseColorTexture", "_BaseMap", "_MainTex"));
                var nt = Tex(src, "normalTexture", "_BumpMap");
                if (nt != null && nt != src.mainTexture) dst.SetTexture("_BumpMap", nt);
                // keep the paint the scene setup gave the car: the modern cars carry no colour in
                // their texture, so without this every one of them came out white
                Color pc = Color.white;
                if (src.HasProperty("baseColorFactor")) pc = src.GetColor("baseColorFactor");
                else if (src.HasProperty("_BaseColor")) pc = src.GetColor("_BaseColor");
                else if (src.HasProperty("_Color")) pc = src.GetColor("_Color");
                pc.a = 1f;
                dst.color = pc;
            }
            else if (n.Contains("glass") || n.Contains("window"))
            {
                dst = new Material(Shader.Find("Standard"));
                dst.SetFloat("_Mode", 3f);
                dst.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
                dst.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                dst.SetInt("_ZWrite", 0);
                dst.DisableKeyword("_ALPHATEST_ON");
                dst.DisableKeyword("_ALPHABLEND_ON");
                dst.EnableKeyword("_ALPHAPREMULTIPLY_ON");
                dst.renderQueue = 3000;
                dst.color = new Color(0.04f, 0.055f, 0.07f, 0.62f);
                dst.SetFloat("_Glossiness", 0.96f);
                dst.SetFloat("_Metallic", 0.1f);
            }
            else if (n.Contains("light") || n.Contains("glow"))
            {
                dst = new Material(Shader.Find("Standard"));
                var t = Tex(src, "baseColorTexture", "_MainTex");
                dst.mainTexture = t;
                dst.SetFloat("_Glossiness", 0.9f);
                dst.EnableKeyword("_EMISSION");
                dst.SetTexture("_EmissionMap", t);
                dst.SetColor("_EmissionColor", new Color(1.3f, 1.25f, 1.2f));
                dst.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            else if (n.Contains("tire") || n.Contains("tyre"))
            {
                dst = new Material(Shader.Find("Standard"));
                dst.mainTexture = Tex(src, "baseColorTexture", "_MainTex");
                dst.color = new Color(0.55f, 0.55f, 0.55f);
                dst.SetFloat("_Glossiness", 0.18f);
            }
            else dst = src;
            if (dst != src) dst.name = src.name + "_look";
            swap[src] = dst;
            return dst;
        }

        static Material Std(Color c, float gloss, float metal)
        {
            var m = new Material(Shader.Find("Standard"));
            m.color = c;
            m.SetFloat("_Glossiness", gloss);
            m.SetFloat("_Metallic", metal);
            return m;
        }

        static void Part(Transform parent, Mesh mesh, Material mat, Vector3 pos, Quaternion rot, Vector3 scale)
        {
            var g = new GameObject("rim");
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.transform.localRotation = rot;
            g.transform.localScale = scale;
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        static void Rims(GameObject car)
        {
            if (cyl == null)
            {
                var a = GameObject.CreatePrimitive(PrimitiveType.Cylinder); cyl = a.GetComponent<MeshFilter>().sharedMesh; Object.DestroyImmediate(a);
                var b = GameObject.CreatePrimitive(PrimitiveType.Cube); cube = b.GetComponent<MeshFilter>().sharedMesh; Object.DestroyImmediate(b);
                // bright enough to read as silver even where the reflection probe has little to give
                rimMat = Std(new Color(0.88f, 0.89f, 0.9f), 0.78f, 0.55f);
                rimDark = Std(new Color(0.12f, 0.12f, 0.13f), 0.4f, 0.2f);
                rimHub = Std(new Color(0.75f, 0.75f, 0.77f), 0.75f, 0.6f);
            }
            var rs = car.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return;
            Bounds cb = rs[0].bounds;
            foreach (var r in rs) cb.Encapsulate(r.bounds);
            foreach (var t in car.GetComponentsInChildren<Transform>())
            {
                if (!t.name.ToLowerInvariant().Contains("_wheel_")) continue;
                var mf = t.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                // the modern cars model their own alloy rims; only the old ones get these primitives
                if (HasOwnRim(t)) continue;
                Bounds b = mf.sharedMesh.bounds;
                // the axle is the wheel's local x (Car turns it about x); the outer face is the
                // side away from the car's middle
                Vector3 outW = t.position - cb.center; outW.y = 0f;
                float side = Mathf.Sign(t.InverseTransformDirection(outW).x);
                if (side == 0f) side = 1f;
                float d = Mathf.Min(b.size.y, b.size.z);
                float x0 = b.center.x + side * (b.extents.x + 0.004f);
                var axle = Quaternion.Euler(0f, 0f, 90f);   // cylinder's y onto the axle
                // the lip, the dark well behind the spokes, five spokes, the hub
                Part(t, cyl, rimMat, new Vector3(x0, b.center.y, b.center.z), axle, new Vector3(d * 0.70f, 0.004f, d * 0.70f));
                Part(t, cyl, rimDark, new Vector3(x0 + side * 0.003f, b.center.y, b.center.z), axle, new Vector3(d * 0.60f, 0.004f, d * 0.60f));
                for (int k = 0; k < 5; k++)
                {
                    float ang = k * 72f;
                    var rot = Quaternion.Euler(ang, 0f, 0f);
                    Vector3 off = rot * new Vector3(0f, d * 0.15f, 0f);
                    Part(t, cube, rimMat, new Vector3(x0 + side * 0.008f, b.center.y + off.y, b.center.z + off.z), rot,
                        new Vector3(0.008f, d * 0.27f, d * 0.075f));
                }
                Part(t, cyl, rimHub, new Vector3(x0 + side * 0.012f, b.center.y, b.center.z), axle, new Vector3(d * 0.17f, 0.006f, d * 0.17f));
            }
        }

        static bool HasOwnRim(Transform wheel)
        {
            var wr = wheel.GetComponent<Renderer>();
            if (wr == null) return false;
            foreach (var m in wr.sharedMaterials)
                if (m != null && m.name.ToLowerInvariant().Contains("rim_alloy")) return true;
            return false;
        }

        public static void Apply(GameObject car)
        {
            if (car == null) return;
            int n = 0;
            foreach (var r in car.GetComponentsInChildren<Renderer>(true))
            {
                if (r.transform.name == "rim" || r.transform.parent != null && r.transform.parent.name == "driver") continue;
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    var m2 = Convert(mats[i]);
                    if (m2 != mats[i]) { mats[i] = m2; changed = true; n++; }
                }
                if (changed) r.sharedMaterials = mats;
            }
            Rims(car);
            Debug.Log("SETUP carlook " + car.name + " mats=" + n);
        }
    }
}
