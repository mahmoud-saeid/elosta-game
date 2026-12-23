using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEditor.SceneManagement;
using Elosta;

// Builds the street scene from world.json (dumped from the Godot game after its own boot).
// Handedness: Godot is right-handed (-Z forward), Unity left-handed (+Z forward).
// Convert once, here: position (x,y,z)->(x,y,-z); quaternion (x,y,z,w)->(-x,-y,z,w).
public static partial class WorldBuilder
{
    [Serializable] class XF { public float[] p; public float[] q; public float[] s; }
    [Serializable] class Mat { public float[] color; public float rough; public string tex; public float[] uvs; public float[] uvo; public float[] emis; public float alpha; public int detail; }
    [Serializable] class Node { public string kind, name, mesh, path, shape, text, res; public float[] size; public XF xf; public Mat mat; public float[] color; public float energy, range, px; public int fs; }
    [Serializable] class World { public Node[] nodes; }

    static Dictionary<string, Material> matCache = new Dictionary<string, Material>();
    static Dictionary<string, Mesh> meshCache = new Dictionary<string, Mesh>();

    public static Vector3 P(float[] p) { return new Vector3(p[0], p[1], -p[2]); }
    public static Quaternion Q(float[] q) { return new Quaternion(-q[0], -q[1], q[2], q[3]); }

    static string TexPath(string t)
    {
        if (t.StartsWith("gen://")) return "Assets/Textures/Gen/" + t.Substring(6);
        if (t.StartsWith("res://assets/")) return "Assets/Game/" + t.Substring(13);
        return null;
    }

    static Material GetMat(Mat m, string hint = null)
    {
        if (m == null || m.color == null) m = new Mat { color = new float[] { 0.8f, 0.8f, 0.8f, 1f }, rough = 0.9f };
        string key = string.Join(",", m.color) + "|" + m.rough + "|" + m.tex + "|" + (m.uvs != null ? string.Join(",", m.uvs) : "") + "|" + (m.uvo != null ? string.Join(",", m.uvo) : "") + "|" + (m.emis != null ? string.Join(",", m.emis) : "") + "|" + m.alpha + "|" + hint;
        Material mat;
        if (matCache.TryGetValue(key, out mat)) return mat;
        mat = new Material(Shader.Find("Standard"));
        mat.color = new Color(m.color[0], m.color[1], m.color[2], 1f);
        mat.SetFloat("_Glossiness", Mathf.Clamp01(1f - m.rough) * 0.5f);
        mat.SetFloat("_Metallic", 0f);
        if (!string.IsNullOrEmpty(m.tex))
        {
            var tp = TexPath(m.tex);
            if (tp != null)
            {
                var t = AssetDatabase.LoadAssetAtPath<Texture2D>(tp);
                if (t != null)
                {
                    mat.mainTexture = t;
                    if (m.uvs != null) mat.mainTextureScale = new Vector2(m.uvs[0], m.uvs[1]);
                    if (m.uvo != null) mat.mainTextureOffset = new Vector2(m.uvo[0], m.uvo[1]);
                }
                else Debug.LogWarning("missing tex " + tp);
            }
        }
        else if (m.uvs != null) { }
        // his road texture carries the lane markings and the wear and is very dark (mean 0.20).
        // Multiplying it with a tint cannot lift the base without blowing the markings, so the road
        // gets its own shader that mixes the texture toward a mid grey instead.
        if (hint == "asphalt" && mat.mainTexture != null)
        {
            var roadShader = Shader.Find("Game/Road");
            if (roadShader != null)
            {
                var rm = new Material(roadShader);
                rm.mainTexture = mat.mainTexture;
                rm.SetColor("_MidGrey", new Color(0.55f, 0.55f, 0.57f));
                rm.SetFloat("_TexKeep", 0.65f);
                rm.SetFloat("_Glossiness", 0.12f);
                // the close-up asphalt (tools/asphalt_detail.py): grain, cracks, patches and sheen
                var det = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Game/tex/asphalt_detail_orm.png");
                if (det != null) rm.SetTexture("_DetailTex", det);
                else rm.SetFloat("_DetailAmt", 0f);
                Debug.Log("ROAD detail " + (det != null));
                matCache[key] = rm;
                return rm;
            }
            mat.SetFloat("_Glossiness", 0.12f);
        }
        if (m.emis != null) { mat.EnableKeyword("_EMISSION"); mat.SetColor("_EmissionColor", new Color(m.emis[0], m.emis[1], m.emis[2])); }
        if (m.alpha > 0f && m.alpha < 0.999f)
        {
            mat.SetFloat("_Mode", 3);
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.EnableKeyword("_ALPHABLEND_ON");
            mat.renderQueue = 3000;
            var c = mat.color; c.a = m.alpha; mat.color = c;
        }
        // plain, untextured, opaque surfaces get a real CC0 material instead of flat colour;
        // triplanar, so a wall and a kerb share one texture at the same world density
        if (string.IsNullOrEmpty(m.tex) && m.emis == null && !(m.alpha > 0f && m.alpha < 0.999f))
        {
            var tri = MakeTri(m, hint);
            if (tri != null) mat = tri;
        }
        matCache[key] = mat;
        return mat;
    }

    // which CC0 set a surface gets, from the colour he already gave it
    static string TexClass(float[] c)
    {
        float r = c[0], g = c[1], b = c[2];
        float lum = 0.2126f * r + 0.7152f * g + 0.0722f * b;
        float mx = Mathf.Max(r, Mathf.Max(g, b)), mn = Mathf.Min(r, Mathf.Min(g, b));
        float sat = mx <= 0.001f ? 0f : (mx - mn) / mx;
        if (lum < 0.30f) return "asphalt";
        if (sat < 0.12f) return lum < 0.48f ? "concrete" : "pave";
        if (r > g * 1.25f && r > b * 1.6f) return "brick";
        return "plaster";
    }

    static Material MakeTri(Mat m, string hint = null)
    {
        string cls = TexClass(m.color);
        // a wide flat slab on the ground is pavement whatever colour he gave it; the road keeps asphalt
        if (hint == "asphalt") cls = "asphalt";
        else if (hint == "pave" && cls != "asphalt") cls = hint;
        var alb = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Game/tex/" + cls + "_c.jpg");
        if (alb == null) return null;
        var rough = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Game/tex/" + cls + "_r.jpg");
        var sh = Shader.Find(hint == "facade" ? "Game/Facade" : "Game/CityTri");
        if (sh == null) sh = Shader.Find("Game/CityTri");
        if (sh == null) return null;
        var mat = new Material(sh);
        mat.SetColor("_Color", new Color(m.color[0], m.color[1], m.color[2], 1f));
        mat.SetTexture("_MainTex", alb);
        if (rough != null) mat.SetTexture("_GlossMap", rough);
        mat.SetFloat("_Glossiness", Mathf.Clamp01(1f - m.rough) * 0.5f);
        mat.SetFloat("_Metallic", 0f);
        mat.SetFloat("_Scale", cls == "asphalt" ? 0.11f : (cls == "pave" ? 0.42f : 0.28f));
        mat.SetFloat("_TexStrength", cls == "plaster" ? 0.5f : 1.0f);
        if (cls == "asphalt")
        {
            // his road colour is a 0.55 grey and the CC0 set is dark on its own; lift the tint and
            // let the grain carry the detail, so the lane wear and the kerb line read
            var c0 = Color.Lerp(new Color(m.color[0], m.color[1], m.color[2]), new Color(0.80f, 0.80f, 0.82f), 0.65f);
            mat.SetColor("_Color", c0);
            mat.SetFloat("_TexStrength", 0.78f);
            mat.SetFloat("_Scale", 0.16f);
        }
        return mat;
    }

    // Godot CylinderMesh: top_radius, bottom_radius, height, centred on origin, Y up.
    static Mesh Cylinder(float rt, float rb, float h)
    {
        string key = "cyl" + rt + "," + rb + "," + h;
        Mesh m;
        if (meshCache.TryGetValue(key, out m)) return m;
        int seg = 24;
        var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
        float hh = h / 2f;
        float slope = (rb - rt) / h;
        for (int i = 0; i <= seg; i++)
        {
            float a = (float)i / seg * Mathf.PI * 2f;
            float cx = Mathf.Cos(a), sz = Mathf.Sin(a);
            var nn = new Vector3(cx, slope, sz).normalized;
            v.Add(new Vector3(cx * rt, hh, sz * rt)); n.Add(nn); uv.Add(new Vector2((float)i / seg, 1));
            v.Add(new Vector3(cx * rb, -hh, sz * rb)); n.Add(nn); uv.Add(new Vector2((float)i / seg, 0));
        }
        for (int i = 0; i < seg; i++)
        {
            int a = i * 2, b = a + 1, c = a + 2, d = a + 3;
            tri.Add(a); tri.Add(c); tri.Add(b);
            tri.Add(b); tri.Add(c); tri.Add(d);
        }
        for (int cap = 0; cap < 2; cap++)
        {
            float r = cap == 0 ? rt : rb; float y = cap == 0 ? hh : -hh; float ny = cap == 0 ? 1 : -1;
            if (r <= 0.0001f) continue;
            int center = v.Count; v.Add(new Vector3(0, y, 0)); n.Add(new Vector3(0, ny, 0)); uv.Add(new Vector2(0.5f, 0.5f));
            for (int i = 0; i <= seg; i++)
            {
                float a = (float)i / seg * Mathf.PI * 2f;
                v.Add(new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r)); n.Add(new Vector3(0, ny, 0)); uv.Add(new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f));
            }
            for (int i = 0; i < seg; i++)
            {
                if (cap == 0) { tri.Add(center); tri.Add(center + 2 + i); tri.Add(center + 1 + i); }
                else { tri.Add(center); tri.Add(center + 1 + i); tri.Add(center + 2 + i); }
            }
        }
        m = new Mesh(); m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(tri, 0);
        meshCache[key] = m; return m;
    }

    static Mesh Prim(PrimitiveType t)
    {
        string key = "prim" + t; Mesh m;
        if (meshCache.TryGetValue(key, out m)) return m;
        var go = GameObject.CreatePrimitive(t); m = go.GetComponent<MeshFilter>().sharedMesh; UnityEngine.Object.DestroyImmediate(go);
        meshCache[key] = m; return m;
    }

    // A block on the avenue: body 12 m deep, centred 15 m off the street centre line, base on the
    // ground, frontage between 11 and 14 m along the street.
    static bool IsKitBlock(Node n)
    {
        if (n == null || n.kind != "mesh" || n.mesh != "box") return false;
        if (n.xf == null || n.xf.p == null || n.size == null) return false;
        if (Mathf.Abs(n.size[0] - 12f) > 0.05f) return false;
        if (Mathf.Abs(Mathf.Abs(n.xf.p[0]) - 15f) > 0.5f) return false;
        if (n.size[1] < 9f || n.size[2] < 9.5f || n.size[2] > 15f) return false;
        return Mathf.Abs(n.xf.p[1] - n.size[1] * 0.5f) < 0.05f;
    }

    // ---- the landmarks: the three Giza pyramids and the Cairo Tower, modelled in Blender ----
    // (tools/blender/build_landmarks.py). The dump had a four-sided cone for each pyramid and a
    // stack of boxes and rings for the tower; those nodes are dropped by position and these placed.
    const string LmDir = "Assets/Game/v2/lm/";
    static readonly Dictionary<Material, Material> lmSwap = new Dictionary<Material, Material>();

    static bool OldLandmark(Node n)
    {
        if (n.xf == null || n.xf.p == null) return false;
        if (n.kind != "mesh" && n.kind != "col") return false;
        float x = n.xf.p[0], y = n.xf.p[1], z = n.xf.p[2];
        if (y < 1.5f) return false;   // the tower's 30 m plaza and its collider stay
        // the old tower: base block, kiosks, columns, core, rings, top, mast, canopy, sign board
        if (Mathf.Abs(x) <= 8f && z <= -147.5f && z >= -168.5f) return true;
        // the old pyramids: a cone and its square box each, and Khafre's white cap
        if (Mathf.Abs(x + 150f) < 1f && Mathf.Abs(z + 244f) < 1f) return true;
        if (Mathf.Abs(x + 96f) < 1f && Mathf.Abs(z + 228f) < 1f) return true;
        if (Mathf.Abs(x + 196f) < 1f && Mathf.Abs(z + 222f) < 1f) return true;
        // the row of village houses that stood on the link road's edge in front of the pyramids,
        // and the old box Sphinx in the middle of the road: the road's markings (y 0.1) stay
        if (x >= -212.5f && x <= -91.5f && z >= -212.5f && z <= -199.5f) return true;
        return false;
    }

    static Material LmMat(Material src)
    {
        if (src == null) return null;
        Material d;
        if (lmSwap.TryGetValue(src, out d)) return d;
        string nm = src.name.ToLowerInvariant();
        d = new Material(Shader.Find("Standard"));
        Texture t = null;
        foreach (var pn in new[] { "baseColorTexture", "_BaseMap", "_MainTex" })
            if (src.HasProperty(pn) && src.GetTexture(pn) != null) { t = src.GetTexture(pn); break; }
        d.mainTexture = t;
        Color c = Color.white;
        if (src.HasProperty("baseColorFactor")) c = src.GetColor("baseColorFactor");
        else if (src.HasProperty("_BaseColor")) c = src.GetColor("_BaseColor");
        else if (src.HasProperty("_Color")) c = src.GetColor("_Color");
        c.a = 1f;
        // the pyramids' stone read too bright and orange in the game's sun: a little greyer and darker
        if (nm.Contains("pyramid")) c *= new Color(0.84f, 0.80f, 0.76f, 1f);
        c.a = 1f;
        d.color = c;
        float rough = src.HasProperty("roughnessFactor") ? src.GetFloat("roughnessFactor") : 0.85f;
        d.SetFloat("_Glossiness", Mathf.Clamp01(1f - rough) * 0.6f);
        d.SetFloat("_Metallic", src.HasProperty("metallicFactor") ? src.GetFloat("metallicFactor") : 0f);
        if (nm.Contains("glass")) { d.SetFloat("_Glossiness", 0.9f); d.SetFloat("_Metallic", 0.35f); }
        // the tower's lattice and crown glow at night (NightLights): keep the emission variant in the build
        if (nm.Contains("tower_") && !nm.Contains("red"))
        {
            d.EnableKeyword("_EMISSION");
            d.SetTexture("_EmissionMap", t);
            d.SetColor("_EmissionColor", Color.black);
            d.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        }
        if (nm.Contains("red"))
        {
            d.EnableKeyword("_EMISSION");
            d.SetColor("_EmissionColor", new Color(1.2f, 0.12f, 0.08f));
            d.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        }
        d.name = src.name + "_lm";
        lmSwap[src] = d;
        return d;
    }

    static GameObject PlaceLandmark(Transform parent, string file, Vector3 pos, float yaw)
    {
        var src = AssetDatabase.LoadAssetAtPath<GameObject>(LmDir + file + ".gltf");
        if (src == null) { Debug.LogError("LANDMARK missing " + LmDir + file + ".gltf"); return null; }
        var go = (GameObject)UnityEngine.Object.Instantiate(src);
        go.name = file;
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        var rends = go.GetComponentsInChildren<Renderer>();
        Bounds b = new Bounds(pos, Vector3.zero);
        foreach (var r in rends)
        {
            var ms = r.sharedMaterials;
            for (int i = 0; i < ms.Length; i++) ms[i] = LmMat(ms[i]);
            r.sharedMaterials = ms;
            b.Encapsulate(r.bounds);
        }
        Debug.Log("LANDMARK " + file + " renderers=" + rends.Length + " bounds " + b.min.ToString("F1") + " .. " + b.max.ToString("F1"));
        return go;
    }

    // A stepped pyramid is a truncated four-sided pyramid to walk into: a convex mesh, faces on
    // the axes like the model's.
    static void PyramidCollider(Transform parent, Vector3 c, float half, float apex, float top)
    {
        float ht = half * (1f - top / apex);
        var m = new Mesh();
        m.name = "colPyramidMesh";
        m.vertices = new[] {
            new Vector3(-half, 0f, -half), new Vector3(half, 0f, -half), new Vector3(half, 0f, half), new Vector3(-half, 0f, half),
            new Vector3(-ht, top, -ht), new Vector3(ht, top, -ht), new Vector3(ht, top, ht), new Vector3(-ht, top, ht) };
        m.triangles = new[] { 0, 4, 5, 0, 5, 1, 1, 5, 6, 1, 6, 2, 2, 6, 7, 2, 7, 3, 3, 7, 4, 3, 4, 0, 4, 7, 6, 4, 6, 5, 0, 1, 2, 0, 2, 3 };
        m.RecalculateNormals();
        m.RecalculateBounds();
        var g = new GameObject("colPyramid");
        g.transform.SetParent(parent, false);
        g.transform.position = c;
        var mc = g.AddComponent<MeshCollider>();
        mc.sharedMesh = m;
        mc.convex = true;
    }

    static void BoxCol(Transform parent, string name, Vector3 centre, Vector3 size)
    {
        var g = new GameObject(name);
        g.transform.SetParent(parent, false);
        g.transform.position = centre;
        g.AddComponent<BoxCollider>().size = size;
    }

    // Where each stands, in Unity coordinates. The pyramids sit a little further from the link
    // road than the dump's cones did (whose feet reached the road at z 212): Khufu's foot is at
    // z 230 now, and Menkaure moved off the end of the desert road (x -196) to x -212.
    public static readonly Vector3 KhufuPos = new Vector3(-150f, 0f, 256f);
    public static readonly Vector3 KhafrePos = new Vector3(-92f, 0f, 252f);
    public static readonly Vector3 MenkaurePos = new Vector3(-212f, 0f, 271f);
    public static readonly Vector3 TowerPos = new Vector3(0f, 0.65f, 160f);   // on the plaza slab
    // the Sphinx lies south-east of Khafre, off the link road (which ends at x -100), facing east
    public static readonly Vector3 SphinxPos = new Vector3(-74f, 0f, 220f);

    static void Landmarks(Transform root)
    {
        var lm = new GameObject("Landmarks");
        lm.transform.SetParent(root, false);
        PlaceLandmark(lm.transform, "lm-pyramid-khufu", KhufuPos, 0f);
        PlaceLandmark(lm.transform, "lm-pyramid-khafre", KhafrePos, 0f);
        PlaceLandmark(lm.transform, "lm-pyramid-menkaure", MenkaurePos, 0f);
        // the model's door faces its -Y in Blender, which comes in facing +z; turned round, it
        // faces the bridge from the north
        PlaceLandmark(lm.transform, "lm-cairo-tower", TowerPos, 180f);
        PyramidCollider(lm.transform, KhufuPos, 26f, 33f, 30.8f);
        PyramidCollider(lm.transform, KhafrePos, 23f, 30.5f, 30.4f);
        PyramidCollider(lm.transform, MenkaurePos, 14f, 17.5f, 17.0f);
        // the tower: its entrance hall and the shaft up to the crown
        BoxCol(lm.transform, "colTowerBase", TowerPos + new Vector3(0f, 2.75f, 0f), new Vector3(12.4f, 5.5f, 12.4f));
        BoxCol(lm.transform, "colTowerShaft", TowerPos + new Vector3(0f, 33f, 0f), new Vector3(4.8f, 56f, 4.8f));
        BoxCol(lm.transform, "colTowerCanopy", TowerPos + new Vector3(0f, 3.4f, -7.6f), new Vector3(6f, 0.3f, 3.4f));
        // the model's head is toward its +X in Blender, which comes in as -x; turned round it faces east
        PlaceLandmark(lm.transform, "lm-sphinx", SphinxPos, 180f);
        BoxCol(lm.transform, "colSphinxBody", SphinxPos + new Vector3(-3.2f, 2.3f, 0f), new Vector3(15f, 4.6f, 6.6f));
        BoxCol(lm.transform, "colSphinxChest", SphinxPos + new Vector3(3.2f, 3.3f, 0f), new Vector3(4.4f, 6.6f, 5.2f));
        BoxCol(lm.transform, "colSphinxPaws", SphinxPos + new Vector3(7.2f, 0.6f, 0f), new Vector3(8f, 1.2f, 5.2f));
    }

    public static void Build()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var json = File.ReadAllText("Assets/world.json.txt");
        var world = JsonUtility.FromJson<World>(json);
        FitToRiver(world);
        var root = new GameObject("Street");
        int nm = 0, nl = 0, nc = 0, ns = 0, nlab = 0, nlskip = 0; int nKerb = 0;
        // his street tree is a bark cylinder with three foliage spheres round it, and every tree
        // sits on a 2.6 m trunk at x = +/-6.6. The parts are dropped and a real tree is planted
        // on the same foot after the node loop.
        var treeBases = new List<Vector3>();
        int treeParts = 0;
        int ncaps = 0;
        int nFacade = 0;

        // ---- the modeller's street kit replaces the avenue blocks ----
        // A block is the body box, the facade and shop quads in front of it, the shop fittings,
        // the balcony slabs, the roof hut and the water tanks. All of that is dropped and the
        // kit's modules are stacked in its place, on the same footprint and the same height.
        var kitSkip = new HashSet<int>();
        int kitBlocks = 0;
        if (KitBuilder.Load())
        {
            for (int i = 0; i < world.nodes.Length; i++)
            {
                var b = world.nodes[i];
                if (!IsKitBlock(b)) continue;
                float bx = b.xf.p[0], cz = b.xf.p[2];
                float bw = b.size[0], bh = b.size[1], bf = b.size[2];
                int side = bx < 0 ? -1 : 1;
                // The body is 12 m deep centred 15 m out, so its street-facing face is the one
                // nearer the road: bx MINUS side times half the depth. Taking the far face put
                // every kit block 12 m behind the pavement, which is the pale band and the gap.
                float facade = bx - side * bw * 0.5f;
                // 2.2 m in front of the facade line catches every part of the old block: the
                // balcony slabs at 0.5 m, the AC units, the sign board and the awning at 1.8 m.
                // "In front" is toward the road, which is minus side.
                float front = facade - side * 2.2f;
                float xLo = Mathf.Min(bx - bw * 0.5f - 0.4f, front);
                float xHi = Mathf.Max(bx + bw * 0.5f + 0.4f, front);
                float zLo = cz - bf * 0.5f - 0.4f, zHi = cz + bf * 0.5f + 0.4f;
                kitSkip.Add(i);
                // only the block's own run of nodes, so the trees and lamps planted along the
                // pavement in a later pass are never touched
                int runEnd = world.nodes.Length;
                for (int k2 = i + 1; k2 < world.nodes.Length && k2 < i + 60; k2++)
                {
                    if (IsKitBlock(world.nodes[k2])) { runEnd = k2; break; }
                }
                for (int j = i + 1; j < runEnd; j++)
                {
                    var m = world.nodes[j];
                    if (m.xf == null || m.xf.p == null || m.size == null) continue;
                    if (m.kind != "mesh" && m.kind != "col") continue;
                    if (m.xf.p[0] < xLo || m.xf.p[0] > xHi) continue;
                    if (m.xf.p[1] < -1f || m.xf.p[1] > bh + 3.5f) continue;
                    if (m.xf.p[2] < zLo || m.xf.p[2] > zHi) continue;
                    kitSkip.Add(j);
                }
                KitBuilder.Block(root.transform, side, facade, cz, bf, bh, kitBlocks);
                if (kitBlocks < 4)
                    Debug.Log("KIT block side=" + side + " body x=" + bx.ToString("F1")
                        + " facade=" + facade.ToString("F1") + " cz=" + cz.ToString("F1"));
                kitBlocks++;
            }
            Debug.Log("KIT blocks=" + kitBlocks + " old nodes dropped=" + kitSkip.Count);
        }

        // His road strips and junction pads are all planes at the same height (3 cm), and they
        // overlap at every junction: the corniche strip runs straight across the 48 x 30 pad at the
        // foot of the avenue, the island roads cross each other, and so on. Two surfaces at the same
        // depth fight row by row, which drew the stepped light and dark stripes across the road.
        // Each overlapping plane gets its own level, 1.2 cm apart, biggest at the bottom.
        var roadLift = new Dictionary<int, float>();
        {
            var ids = new List<int>();
            for (int k = 0; k < world.nodes.Length; k++)
            {
                var r = world.nodes[k];
                if (r.kind == "mesh" && r.mesh == "plane" && r.size != null && r.size.Length >= 2 && r.size[0] >= 6f && r.size[1] >= 6f
                    && r.mat != null && !string.IsNullOrEmpty(r.mat.tex) && r.mat.tex.Contains("gen_4019122037") && r.xf != null)
                    ids.Add(k);
            }
            System.Func<int, Rect> foot = k =>
            {
                var r = world.nodes[k];
                float w = r.size[0] * r.xf.s[0], d = r.size[1] * r.xf.s[2];
                if (r.xf.q != null && r.xf.q.Length >= 4 && Mathf.Abs(r.xf.q[1]) > 0.3f) { float t = w; w = d; d = t; }
                return new Rect(r.xf.p[0] - w * 0.5f, -r.xf.p[2] - d * 0.5f, w, d);
            };
            ids.Sort((a, b) => (foot(b).width * foot(b).height).CompareTo(foot(a).width * foot(a).height));
            var level = new Dictionary<int, int>();
            int maxLv = 0;
            foreach (int k in ids)
            {
                var fk = foot(k);
                var used = new HashSet<int>();
                foreach (var kv in level)
                {
                    if (Mathf.Abs(world.nodes[kv.Key].xf.p[1] - world.nodes[k].xf.p[1]) > 0.005f) continue;
                    var fo = foot(kv.Key);
                    float ox = Mathf.Min(fk.xMax, fo.xMax) - Mathf.Max(fk.xMin, fo.xMin);
                    float oz = Mathf.Min(fk.yMax, fo.yMax) - Mathf.Max(fk.yMin, fo.yMin);
                    if (ox > 0.05f && oz > 0.05f) used.Add(kv.Value);
                }
                int lv = 0; while (used.Contains(lv)) lv++;
                level[k] = lv; maxLv = Mathf.Max(maxLv, lv);
                if (lv > 0) roadLift[k] = lv * 0.012f;
            }
            Debug.Log("WORLD road planes=" + ids.Count + " lifted=" + roadLift.Count + " levels=" + (maxLv + 1));
        }

        int ni = -1;
        int nOldLm = 0;
        foreach (var n in world.nodes)
        {
            ni++;
            if (n.xf == null || n.xf.p == null) continue;
            if (kitSkip.Contains(ni)) continue;
            // the dump's cone pyramids and box-and-ring tower give way to the modelled ones
            if (OldLandmark(n)) { nOldLm++; continue; }
            // 1.5: the painted river and the ground over it give way to a real channel (NileBuilder.cs)
            if (OldRiver(n)) continue;
            // his job marker: a translucent yellow beacon and its disc, captured in the dump at
            // the taxi stand. The game draws its own marker at the job target every time a job
            // starts, so a baked one would stand there permanently.
            if (n.kind == "mesh" && n.mat != null && n.mat.color != null
                && n.mat.alpha > 0f && n.mat.alpha < 0.99f
                && n.mat.color[0] > 0.9f && n.mat.color[1] > 0.7f && n.mat.color[2] < 0.35f)
            {
                nlab++;
                continue;
            }
            // the bark cylinder and the three foliage spheres are one tree; the trunk carries the
            // foot, so remember it here and skip both
            if (n.kind == "mesh" && n.mat != null && !string.IsNullOrEmpty(n.mat.tex)
                && (n.mat.tex.Contains("gen_3316738643") || n.mat.tex.Contains("gen_957964615")))
            {
                if (n.mat.tex.Contains("gen_957964615"))
                    treeBases.Add(new Vector3(n.xf.p[0], 0f, -n.xf.p[2]));
                treeParts++;
                continue;
            }
            if (n.kind == "mesh")
            {
                var go = new GameObject(n.name);
                go.transform.SetParent(root.transform, false);
                go.transform.position = P(n.xf.p);
                // His outer ground plane and the cross road both sit at exactly y = 0 in the dump, so
                // on a phone they fight for the same depth values and the road patches out. His plaza
                // planes are lifted 10 cm; the ground goes 6 cm down instead, so every road stays on
                // top of it. This is a guess at the missing roads outside the street, not a measurement.
                if (n.mesh == "plane" && n.size != null && n.size.Length >= 2 && n.size[0] * n.size[1] > 20000f)
                    go.transform.position += new Vector3(0f, -0.06f, 0f);
                if (roadLift.TryGetValue(ni, out float lift))
                    go.transform.position += new Vector3(0f, lift, 0f);
                go.transform.rotation = Q(n.xf.q);
                Vector3 s = new Vector3(n.xf.s[0], n.xf.s[1], n.xf.s[2]);
                Mesh mesh = null; Vector3 extra = Vector3.one;
                switch (n.mesh)
                {
                    case "box": mesh = Prim(PrimitiveType.Cube); extra = new Vector3(n.size[0], n.size[1], n.size[2]); break;
                    case "quad": mesh = Prim(PrimitiveType.Quad); extra = new Vector3(n.size[0], n.size[1], 1); break;
                    case "plane": mesh = Prim(PrimitiveType.Plane); extra = new Vector3(n.size[0] / 10f, 1, n.size[1] / 10f); break;
                    case "sphere": mesh = Prim(PrimitiveType.Sphere); extra = new Vector3(n.size[0] * 2, n.size[1], n.size[0] * 2); break;
                    case "cyl": mesh = Cylinder(n.size[0], n.size[1], n.size[2]); break;
                }
                if (mesh == null) { Debug.LogWarning("skip mesh " + n.mesh); UnityEngine.Object.DestroyImmediate(go); continue; }
                go.transform.localScale = Vector3.Scale(s, extra);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                // a wide flat slab at ground level is pavement, not a plastered wall: without the hint
                // the 3 m walk reads as a pale untextured band down both sides of the street
                string hint = null;
                // the road and the plazas are planes carrying his generated asphalt texture
                if (n.mesh == "plane" && n.size != null && n.size.Length >= 2 && n.size[0] >= 10f && n.size[1] >= 10f
                    && n.mat != null && !string.IsNullOrEmpty(n.mat.tex) && n.mat.tex.Contains("gen_4019122037"))
                    hint = "asphalt";
                else if (n.mesh == "box" && n.size != null && n.size.Length >= 3 && n.mat != null && n.mat.color != null
                    && n.size[1] <= 0.25f && Mathf.Min(n.size[0], n.size[2]) >= 1.5f)
                {
                    // and only the grey ones: his colourful thin slabs at the same height are the
                    // shop awnings, which must keep their own colour
                    float r0 = n.mat.color[0], g0 = n.mat.color[1], b0 = n.mat.color[2];
                    float mx0 = Mathf.Max(r0, Mathf.Max(g0, b0)), mn0 = Mathf.Min(r0, Mathf.Min(g0, b0));
                    if ((mx0 <= 0.001f ? 0f : (mx0 - mn0) / mx0) < 0.32f) hint = "pave";
                }
                // The tall plain blocks outside the street are whole buildings in his layout, but
                // only their road-facing side has a painted facade quad; every other wall was a
                // blank slab. They get windows, floors and a shopfront drawn on (Game/Facade).
                else if (n.mesh == "box" && n.xf.p[2] <= -70f && n.size != null && n.size.Length >= 3
                    && n.mat != null && string.IsNullOrEmpty(n.mat.tex) && n.mat.emis == null
                    && n.size[1] * n.xf.s[1] >= 5f && Mathf.Min(n.size[0] * n.xf.s[0], n.size[2] * n.xf.s[2]) >= 3f)
                {
                    hint = "facade";
                    nFacade++;
                }
                var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = GetMat(n.mat, hint);
                nm++;
                // The pavement was only a picture: the one ground box under the street has its top at
                // the road, so the player and the walkers stood 16 cm down inside the kerb. A raised
                // slab at ground level gets a collider of its own to stand on. It is named "kerb", not
                // "col", so the car, camera and chaser wall tests (which only count "col") pass over it.
                if (hint == "pave")
                {
                    float sy = n.size[1] * n.xf.s[1];
                    float top = n.xf.p[1] + sy * 0.5f, bottom = n.xf.p[1] - sy * 0.5f;
                    if (bottom < 0.12f && top > 0.05f && top < 0.45f)
                    {
                        var kg = new GameObject("kerb" + nKerb);
                        kg.transform.SetParent(go.transform, false);
                        var kb = kg.AddComponent<BoxCollider>();
                        kb.center = mesh.bounds.center; kb.size = mesh.bounds.size;
                        nKerb++;
                    }
                }
                // His pyramids carry a square box collider 10 % wider than the base radius, which is
                // well inside the real foot of a four-sided cone turned 45 degrees: you walked a few
                // metres into every face. The pyramid's own shape is its collider now.
                if (n.mesh == "cyl" && n.size != null && n.size.Length >= 3 && n.xf.p[2] <= -70f && n.size[2] * n.xf.s[1] >= 3f && n.size[1] >= 3f)
                {
                    var pc = new GameObject("colPyramid");
                    pc.transform.SetParent(go.transform, false);
                    var mc = pc.AddComponent<MeshCollider>();
                    mc.sharedMesh = mesh;
                    mc.convex = true;
                }
                // the pharmacy booth and the food kiosk on the pavements stood in the way of nothing:
                // the player walked into them and the camera went through their signs
                if (n.mesh == "box" && n.size != null && n.size.Length >= 3)
                {
                    float sx = n.size[0] * n.xf.s[0], sy = n.size[1] * n.xf.s[1], sz = n.size[2] * n.xf.s[2];
                    if (Mathf.Abs(n.xf.p[0]) >= 5.6f && Mathf.Abs(n.xf.p[0]) <= 8.9f && Mathf.Abs(n.xf.p[2]) < 72f
                        && Mathf.Min(sx, sz) >= 0.6f && Mathf.Max(sx, sz) <= 4.5f && sy >= 0.9f && n.xf.p[1] - sy * 0.5f < 0.4f)
                    {
                        var bcg = new GameObject("colBooth");
                        bcg.transform.SetParent(go.transform, false);
                        bcg.AddComponent<BoxCollider>();
                    }
                }
            }
            else if (n.kind == "col")
            {
                // His collision primitives, 1:1 from the dump: one 80 x 1 x 200 ground box under the
                // street, a box per building, a cylinder per tree trunk. Without them the scene has
                // no surface at all - the player's CharacterController has nothing to stand on, and
                // the moment physics runs (on the phone, never in an editor frame) he falls out of
                // the world and the camera follows him into empty sky.
                //
                // The 42 capsules are the pedestrians' bodies. The port spawns its own Npc objects
                // and moves them, so a static copy of a dumped capsule would be an invisible wall
                // standing in the road where a walker happened to be when the dump was taken.
                if (n.shape == "capsule") { ncaps++; continue; }
                // the invisible walls round the water: "colRiver", so the camera can look past them
                bool riverCol = ni >= 686 && ni <= 689;
                var cgo = new GameObject((riverCol ? "colRiver" : "col") + nc);
                cgo.transform.SetParent(root.transform, false);
                cgo.transform.position = P(n.xf.p);
                cgo.transform.rotation = Q(n.xf.q);
                Vector3 cs = new Vector3(n.xf.s[0], n.xf.s[1], n.xf.s[2]);
                if (n.shape == "box" && n.size != null && n.size.Length >= 3)
                {
                    var bc = cgo.AddComponent<BoxCollider>();
                    bc.size = Vector3.Scale(new Vector3(n.size[0], n.size[1], n.size[2]), cs);
                }
                else if (n.shape == "cyl" && n.size != null && n.size.Length >= 2)
                {
                    var cc = cgo.AddComponent<CapsuleCollider>();
                    cc.radius = n.size[0] * Mathf.Max(cs.x, cs.z);
                    cc.height = Mathf.Max(n.size[1] * cs.y, cc.radius * 2f);
                    cc.direction = 1;
                }
                else { UnityEngine.Object.DestroyImmediate(cgo); continue; }
                nc++;
            }
            else if (n.kind == "light")
            {
                // 55 point lights over the whole map, each paid for by every object near it. Only the
                // street's own lamps stay; the map's lights further out go dark at night, which is the
                // trade for the frame time.
                if (Mathf.Abs(n.xf.p[0]) > 12f || n.xf.p[2] > 90f || n.xf.p[2] < -80f) { nlskip++; continue; }
                var go = new GameObject("L"); go.transform.SetParent(root.transform, false); go.transform.position = P(n.xf.p);
                var l = go.AddComponent<Light>(); l.type = LightType.Point; l.color = new Color(n.color[0], n.color[1], n.color[2]); l.range = n.range; l.intensity = n.energy * 1.5f; l.shadows = LightShadows.None;
                nl++;
            }
            else if (n.kind == "scene") ns++;
            else if (n.kind == "label") nlab++;
        }
        Debug.Log("WORLD facades=" + nFacade);
        Debug.Log("LANDMARK old nodes dropped=" + nOldLm);
        Landmarks(root.transform);
        BuildNile(root.transform);
        Debug.Log("WORLD kerbs=" + nKerb); Debug.Log("WORLD built meshes=" + nm + " lights=" + nl + " lightsSkipped=" + nlskip + " cols=" + nc + " scenes=" + ns + " labels=" + nlab
            + " pedcaps skipped=" + ncaps);

        // ---- the city goes on: a ring of blocks round the edge of the map ----
        // Past the map's last road there was nothing, ground ending in sky, and the world read as
        // a set. The player is held inside x +/-226 and z 70..286; just outside that line stand
        // rows of tall plain blocks with the same drawn facades as the outer buildings, and the
        // desert floor runs on under them, so every view ends in more city.
        {
            var ringRoot = new GameObject("CityEdge");
            ringRoot.transform.SetParent(root.transform, false);
            var rnd = new System.Random(41);
            var cols = new[] { new float[] { 0.80f, 0.72f, 0.58f, 1f }, new float[] { 0.74f, 0.66f, 0.54f, 1f },
                               new float[] { 0.70f, 0.64f, 0.58f, 1f }, new float[] { 0.82f, 0.76f, 0.64f, 1f } };
            int nEdge = 0;
            System.Action<float, float, float, float, float> blockAt = (x, z, w, d, h) =>
            {
                var g = new GameObject("edge" + nEdge);
                g.transform.SetParent(ringRoot.transform, false);
                g.transform.position = new Vector3(x, h * 0.5f, z);
                g.transform.localScale = new Vector3(w, h, d);
                g.AddComponent<MeshFilter>().sharedMesh = Prim(PrimitiveType.Cube);
                var m = new Mat { color = cols[nEdge % cols.Length], rough = 0.9f };
                g.AddComponent<MeshRenderer>().sharedMaterial = GetMat(m, "facade");
                nEdge++;
            };
            // Where the avenue meets the corniche the last kit block ends at z 72 and the corner
            // building on the corniche starts at z 76, so a 4 m slot of dark empty space stood
            // between them on both sides of the road. A block of the same height closes it.
            foreach (float sx in new[] { -1f, 1f })
            {
                var g = new GameObject("infill" + (sx < 0f ? "W" : "E"));
                g.transform.SetParent(ringRoot.transform, false);
                g.transform.position = new Vector3(sx * 15f, 11f, 74f);
                g.transform.localScale = new Vector3(12f, 22f, 4.3f);
                g.AddComponent<MeshFilter>().sharedMesh = Prim(PrimitiveType.Cube);
                g.AddComponent<MeshRenderer>().sharedMaterial = GetMat(new Mat { color = cols[1], rough = 0.9f }, "facade");
                var cg = new GameObject("colInfill");
                cg.transform.SetParent(g.transform, false);
                cg.AddComponent<BoxCollider>();
            }
            Debug.Log("WORLD infill corniche corners=2");
            // the far south edge, across the whole map
            for (float x = -262f; x <= 262f; )
            {
                float w = 14f + (float)rnd.NextDouble() * 10f;
                blockAt(x + w * 0.5f, 300f + (float)rnd.NextDouble() * 4f, w, 16f, 14f + (float)rnd.NextDouble() * 26f);
                x += w + 1.5f;
            }
            // the east and west edges, from the street's end to the far edge
            foreach (float sx in new[] { -1f, 1f })
                for (float z = 64f; z <= 300f; )
                {
                    float d = 14f + (float)rnd.NextDouble() * 10f;
                    float ex = sx * (242f + (float)rnd.NextDouble() * 4f), eh = 12f + (float)rnd.NextDouble() * 24f;
                    if (!InRiverGap(sx, z, z + d)) blockAt(ex, z + d * 0.5f, 16f, d, eh);
                    z += d + 1.5f;
                }
            // a second, taller row behind, so gaps in the first never show sky at street level
            for (float x = -280f; x <= 280f; x += 30f)
                blockAt(x, 324f, 26f, 18f, 30f + (float)rnd.NextDouble() * 30f);
            foreach (float sx in new[] { -1f, 1f })
                for (float z = 70f; z <= 330f; z += 30f)
                {
                    float eh2 = 26f + (float)rnd.NextDouble() * 30f;
                    if (!InRiverGap(sx, z - 13f, z + 13f)) blockAt(sx * 268f, z, 18f, 26f, eh2);
                }
            // the ground under them is laid with the river (NileBuilder.cs), which cuts through it
            Debug.Log("WORLD city edge blocks=" + nEdge);
        }

        // ---- 1.2: the south end of the avenue goes on into the city ----
        // The avenue ended at z -78 in one flat 60 m board, drawn in the plain city colour, that the
        // haze turned into a brown wall at the end of every view down the street. The board is
        // hidden, and behind a cross street rows of blocks with the drawn facades step back and up
        // into the haze, with ground under them, so the street ends in more city.
        {
            int nHid = 0;
            foreach (var eR in root.GetComponentsInChildren<MeshRenderer>())
            {
                var eB = eR.bounds;
                if (eB.center.z < -75f && eB.center.z > -82f && eB.size.x > 40f && eB.size.z < 8f && Mathf.Abs(eB.center.x) < 10f)
                {
                    eR.enabled = false;
                    nHid++;
                    Debug.Log("WORLD street end board hidden " + eR.name + " size " + eB.size.ToString("F0"));
                }
            }
            var endRoot = new GameObject("StreetEndCity");
            endRoot.transform.SetParent(root.transform, false);
            var rndE = new System.Random(77);
            var colsE = new[] { new float[] { 0.80f, 0.72f, 0.58f, 1f }, new float[] { 0.74f, 0.66f, 0.54f, 1f },
                                new float[] { 0.70f, 0.64f, 0.58f, 1f }, new float[] { 0.82f, 0.76f, 0.64f, 1f },
                                new float[] { 0.66f, 0.60f, 0.55f, 1f } };
            int nEnd = 0;
            float[] rowZ = { -92f, -114f, -138f, -164f, -194f, -226f };
            for (int ri = 0; ri < rowZ.Length; ri++)
            {
                float span = 46f + ri * 22f;
                for (float eX = -span; eX <= span; )
                {
                    float eW = 12f + (float)rndE.NextDouble() * 12f;
                    float eH = 14f + ri * 6f + (float)rndE.NextDouble() * (14f + ri * 4f);
                    float eD = 14f + (float)rndE.NextDouble() * 6f;
                    var eG = new GameObject("endBlock" + nEnd);
                    eG.transform.SetParent(endRoot.transform, false);
                    eG.transform.position = new Vector3(eX + eW * 0.5f, eH * 0.5f, rowZ[ri] - (float)rndE.NextDouble() * 4f);
                    eG.transform.localScale = new Vector3(eW, eH, eD);
                    eG.AddComponent<MeshFilter>().sharedMesh = Prim(PrimitiveType.Cube);
                    eG.AddComponent<MeshRenderer>().sharedMaterial = GetMat(new Mat { color = colsE[nEnd % colsE.Length], rough = 0.9f }, "facade");
                    nEnd++;
                    eX += eW + 1.5f + (float)rndE.NextDouble() * 2f;
                }
            }
            // one taller tower a little off the axis, so the skyline has a point
            {
                var eT = new GameObject("endTower");
                eT.transform.SetParent(endRoot.transform, false);
                eT.transform.position = new Vector3(-18f, 34f, -176f);
                eT.transform.localScale = new Vector3(16f, 68f, 16f);
                eT.AddComponent<MeshFilter>().sharedMesh = Prim(PrimitiveType.Cube);
                eT.AddComponent<MeshRenderer>().sharedMaterial = GetMat(new Mat { color = colsE[2], rough = 0.9f }, "facade");
                nEnd++;
            }
            var gndE = new GameObject("endGround");
            gndE.transform.SetParent(endRoot.transform, false);
            gndE.transform.position = new Vector3(0f, -0.14f, -160f);
            gndE.transform.localScale = new Vector3(40f, 1f, 18f);
            gndE.AddComponent<MeshFilter>().sharedMesh = Prim(PrimitiveType.Plane);
            gndE.AddComponent<MeshRenderer>().sharedMaterial = GetMat(new Mat { color = new float[] { 0.40f, 0.39f, 0.38f, 1f }, rough = 1f });
            Debug.Log("WORLD street end city blocks=" + nEnd + " boards hidden=" + nHid);
        }

        // ---- his trees, as a tree ----
        // Both ficus models carry their own LOD1, which stays off: thirteen trees at 712
        // triangles is under ten thousand triangles, well inside the phone's budget, and a
        // second copy of every tree would only cost memory.
        var ficus = new[]
        {
            AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/trees/tree_ficus_round.gltf"),
            AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/trees/tree_ficus_broad.gltf")
        };
        int trees = 0;
        if ((ficus[0] != null || ficus[1] != null) && treeBases.Count > 0)
        {
            var treeRoot = new GameObject("Trees");
            treeRoot.transform.SetParent(root.transform, false);
            for (int i = 0; i < treeBases.Count; i++)
            {
                var src = ficus[i % 2] != null ? ficus[i % 2] : (ficus[0] != null ? ficus[0] : ficus[1]);
                if (src == null) continue;
                var t = (GameObject)UnityEngine.Object.Instantiate(src);
                t.name = "tree_" + i;
                t.transform.SetParent(treeRoot.transform, false);
                foreach (var tr in t.GetComponentsInChildren<Transform>(true))
                    if (tr.name.Contains("_LOD1")) tr.gameObject.SetActive(false);
                var rs = t.GetComponentsInChildren<Renderer>();
                if (rs.Length == 0) { UnityEngine.Object.DestroyImmediate(t); continue; }
                Bounds b0 = rs[0].bounds;
                foreach (var r in rs) b0.Encapsulate(r.bounds);
                // his tree stands 5.0 m to the top of the canopy and about 3 m wide
                float sc = b0.size.y > 0.01f ? 5.0f / b0.size.y : 1f;
                var baseP = treeBases[i];
                t.transform.rotation = Quaternion.Euler(0f, baseP.x > 0f ? -90f : 90f, 0f);
                t.transform.localScale = Vector3.one * sc;
                Bounds b1 = rs[0].bounds;
                foreach (var r in rs) b1.Encapsulate(r.bounds);
                t.transform.position = new Vector3(baseP.x - b1.center.x, -b1.min.y, baseP.z - b1.center.z);
                trees++;
            }
            Debug.Log("TREE ficus=" + trees + " bases=" + treeBases.Count + " old parts dropped=" + treeParts);
        }
        else Debug.LogWarning("TREE no ficus source or no tree bases: bases=" + treeBases.Count);

        // Fallen ficus leaves: three scattered patches on the pavement under every street tree and
        // two in the gutter beside the kerb, where the wind leaves them. Flat cut-out quads with a
        // generated leaf texture (leaves_scatter.png: dry yellow, brown and faded green, thick in
        // the middle and thin at the edge so a patch has no visible square). They take the sun's
        // shadows but cast none, and are batched with the street.
        var leafTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Game/tex/leaves_scatter.png");
        int nLeaf = 0;
        if (leafTex != null && treeBases.Count > 0)
        {
            var lm = new Material(Shader.Find("Standard"));
            lm.name = "Leaves";
            lm.mainTexture = leafTex;
            lm.SetFloat("_Mode", 1f);
            lm.SetFloat("_Cutoff", 0.5f);
            lm.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
            lm.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.Zero);
            lm.SetInt("_ZWrite", 1);
            lm.EnableKeyword("_ALPHATEST_ON");
            lm.DisableKeyword("_ALPHABLEND_ON");
            lm.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            lm.SetOverrideTag("RenderType", "TransparentCutout");
            lm.renderQueue = 2450;
            lm.SetFloat("_Glossiness", 0.06f);
            var leafRoot = new GameObject("Leaves");
            leafRoot.transform.SetParent(root.transform, false);
            var quad = Prim(PrimitiveType.Quad);
            var rnd = new System.Random(1234);
            Func<float, float, float> R = (a, b) => a + (float)rnd.NextDouble() * (b - a);
            foreach (var tb in treeBases)
            {
                float sx = tb.x >= 0f ? 1f : -1f;
                for (int k = 0; k < 5; k++)
                {
                    bool gutter = k >= 3;
                    float size = gutter ? R(1.0f, 1.5f) : R(2.0f, 3.0f);
                    // pavement runs 6 to 9 m out at 0.16 m; the gutter is the road just inside it
                    float x = gutter ? sx * R(5.35f, 5.6f) : sx * Mathf.Clamp(Mathf.Abs(tb.x) + R(-0.7f, 1.2f), 6.1f + size * 0.25f, 8.8f - size * 0.25f);
                    float y = gutter ? 0.012f : 0.168f;
                    float z = tb.z + (gutter ? R(-4f, 4f) : R(-2.2f, 2.2f));
                    var lg = new GameObject("leaves_" + nLeaf);
                    lg.transform.SetParent(leafRoot.transform, false);
                    lg.transform.position = new Vector3(x, y, z);
                    // a quad faces -z; 90 about x lays it face up
                    lg.transform.rotation = Quaternion.Euler(90f, R(0f, 360f), 0f);
                    lg.transform.localScale = new Vector3(size, size, 1f);
                    lg.AddComponent<MeshFilter>().sharedMesh = quad;
                    var lr = lg.AddComponent<MeshRenderer>();
                    lr.sharedMaterial = lm;
                    lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    lr.receiveShadows = true;
                    nLeaf++;
                }
            }
        }
        Debug.Log("LEAVES patches=" + nLeaf + " tex=" + (leafTex != null));

        // Environment (main.gd _env): sun rot(-48,-28), energy 0.88, colour (1,.92,.78); fog exp 0.0035; ambient 0.66
        var sunGo = new GameObject("Sun");
        var sun = sunGo.AddComponent<Light>(); sun.type = LightType.Directional; sun.color = new Color(1f, 0.92f, 0.78f); sun.intensity = 1.3f; sun.shadows = LightShadows.Soft; sun.shadowStrength = 0.85f;
        var gq = Quaternion.Euler(0, -28, 0) * Quaternion.Euler(-48, 0, 0); // Godot YXZ order, right-handed
        var gdir = gq * new Vector3(0, 0, -1); // godot light travels along -Z
        var udir = new Vector3(gdir.x, gdir.y, -gdir.z);
        sunGo.transform.rotation = Quaternion.LookRotation(udir);
        // shadows: two cascades out to 70 m so the far side of the street still gets them,
        // and 2x MSAA, which this GPU does cheaply and which boxes need badly
        QualitySettings.shadows = ShadowQuality.All;
        QualitySettings.shadowResolution = ShadowResolution.High;
        QualitySettings.shadowProjection = ShadowProjection.StableFit;
        QualitySettings.shadowCascades = 2;
        QualitySettings.shadowDistance = 70f;
        QualitySettings.antiAliasing = 2;
        QualitySettings.pixelLightCount = 4;

        // CC0 panorama from Poly Haven in place of the old sky; his shader keeps the warm horizon.
        var sky = AssetDatabase.LoadAssetAtPath<Texture>("Assets/Game/sky/sky_day.hdr");
        if (sky == null) sky = AssetDatabase.LoadAssetAtPath<Texture>("Assets/Game/sky/aristea_1k.hdr");
        var skyMat = new Material(Shader.Find("Game/GodotSky"));
        if (sky != null) skyMat.SetTexture("_MainTex", sky);
        skyMat.SetColor("_HorizonCol", new Color(0.86f, 0.79f, 0.67f));
        skyMat.SetFloat("_Soft", 0.10f);
        skyMat.SetFloat("_Exposure", 0.88f);
        AssetDatabase.CreateAsset(skyMat, "Assets/Scenes/Sky.mat");
        RenderSettings.skybox = skyMat;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Skybox;
        RenderSettings.ambientIntensity = 0.9f;
        RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Exponential;
        RenderSettings.fogColor = new Color(0.88f, 0.8f, 0.66f); RenderSettings.fogDensity = 0.0016f;
        DynamicGI.UpdateEnvironment();

        var camGo = new GameObject("Main Camera"); camGo.tag = "MainCamera";
        var cam = camGo.AddComponent<Camera>(); cam.fieldOfView = 60; cam.nearClipPlane = 0.25f; cam.farClipPlane = 220; cam.clearFlags = CameraClearFlags.Skybox; cam.cullingMask = ~(1 << 5);
        cam.allowHDR = false; cam.allowMSAA = true;

        // one reflection probe over the street so the cars and the glass pick up the sky;
        // rendered once at start, not every frame
        var rpGo = new GameObject("Reflection");
        var rp = rpGo.AddComponent<ReflectionProbe>();
        rp.mode = UnityEngine.Rendering.ReflectionProbeMode.Realtime;
        rp.refreshMode = UnityEngine.Rendering.ReflectionProbeRefreshMode.ViaScripting;
        rp.timeSlicingMode = UnityEngine.Rendering.ReflectionProbeTimeSlicingMode.AllFacesAtOnce;
        rp.resolution = 128;
        rp.hdr = true;
        rp.nearClipPlane = 0.3f;
        rp.farClipPlane = 220f;
        rp.importance = 1;
        rp.size = new Vector3(420f, 120f, 520f);
        rp.center = new Vector3(40f, 40f, 60f);

        // the post chain: bloom, depth occlusion, ACES tonemap and the warm grade
        var pmat = new Material(Shader.Find("Game/PostFX"));
        if (pmat.shader != null && pmat.shader.name == "Game/PostFX") AssetDatabase.CreateAsset(pmat, "Assets/Scenes/PostFX.mat");
        else Debug.LogWarning("POSTFX shader not found");
        var pf = cam.gameObject.AddComponent<PostFX>();
        pf.mat = pmat;
        // The CI frames never ran this chain (an editor frame has no OnRenderImage), so the street
        // he approved is the street without it; on the phone it ran and turned the sky white and
        // the whole frame warm. Off until a frame that includes it has been seen and approved.
        // 1.1: the chain is fixed (no film curve without HDR, grade in gamma) and the frames now run
        // it too (RenderShot below), so it is on, pending his approval of those frames.
        pf.enabled = true;
        camGo.transform.position = P(new float[] { 0, 8, 45 });
        camGo.transform.LookAt(P(new float[] { 0, 2, -20 }));
        // ---- HUD ----
        FixAtlas();
        var uiTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Resources/UiAtlasTex.png");
        var uiMat = new Material(Shader.Find("Game/Ui"));
        uiMat.mainTexture = uiTex;
        AssetDatabase.CreateAsset(uiMat, "Assets/Scenes/UiMat.mat");

        var uiCamGo = new GameObject("UI Camera"); uiCamGo.layer = 5;
        var uiCam = uiCamGo.AddComponent<Camera>();
        uiCam.orthographic = true; uiCam.orthographicSize = 360f;
        uiCam.nearClipPlane = 0.1f; uiCam.farClipPlane = 100f;
        uiCam.clearFlags = CameraClearFlags.Depth; uiCam.cullingMask = 1 << 5; uiCam.depth = 10;
        uiCam.transform.position = new Vector3(0, 0, -10); uiCam.transform.rotation = Quaternion.identity;

        var hudGo = new GameObject("HUD"); hudGo.layer = 5;
        var hudMf = hudGo.AddComponent<MeshFilter>();
        var hudMr = hudGo.AddComponent<MeshRenderer>();
        hudMr.sharedMaterial = uiMat;
        hudMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        hudMr.receiveShadows = false;
        var hud = hudGo.AddComponent<Hud>();
        hud.mf = hudMf; hud.mr = hudMr;
        hud.st.cash = 250; hud.st.health = 78f; hud.st.stars = 2;

        // Every street mesh was its own draw call, 883 of them, and the shadow map drew 319 of them
        // again. Marking them BatchingStatic lets Unity merge them at build time: the cost is memory
        // (the combined buffers duplicate the vertex data) and there is no visual change at all.
        int batched = 0;
        foreach (var mr in root.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (mr == null) continue;
            var g = mr.gameObject;
            if (g.GetComponent<Rigidbody>() != null) continue;
            if (g.GetComponentInParent<NileBoat>() != null) continue;   // the boats sail
            GameObjectUtility.SetStaticEditorFlags(g, StaticEditorFlags.BatchingStatic);
            batched++;
        }
        Debug.Log("WORLD batching static renderers=" + batched);

        // Materials created at runtime must be saved with the scene
        EditorSceneManager.SaveScene(scene, "Assets/Scenes/Street.unity");
        RenderShot(cam, uiCam, hud, "/tmp/unity_street.png", 640, 360);
        RenderShot(cam, uiCam, hud, "/tmp/unity_hud.png", 1280, 720);
    }

    static void FixAtlas()
    {
        var ti = AssetImporter.GetAtPath("Assets/Resources/UiAtlasTex.png") as TextureImporter;
        if (ti == null) { Debug.LogWarning("atlas importer not found"); return; }
        bool changed = false;
        if (ti.textureCompression != TextureImporterCompression.Uncompressed) { ti.textureCompression = TextureImporterCompression.Uncompressed; changed = true; }
        if (!ti.mipmapEnabled) { ti.mipmapEnabled = true; changed = true; }
        if (ti.filterMode != FilterMode.Bilinear) { ti.filterMode = FilterMode.Bilinear; changed = true; }
        if (ti.wrapMode != TextureWrapMode.Clamp) { ti.wrapMode = TextureWrapMode.Clamp; changed = true; }
        if (ti.sRGBTexture) { ti.sRGBTexture = false; changed = true; }
        if (ti.alphaSource != TextureImporterAlphaSource.FromGrayScale) { ti.alphaSource = TextureImporterAlphaSource.FromGrayScale; changed = true; }
        if (changed) ti.SaveAndReimport();
    }

    static bool loggedRender;

    public static void RenderShot(Camera cam, Camera uiCam, Hud hud, string path, int w, int h)
    {
        if (!loggedRender)
        {
            loggedRender = true;
            Debug.Log("SETUP render qlevel=" + QualitySettings.names[QualitySettings.GetQualityLevel()]
                + " dist=" + QualitySettings.shadowDistance + " cascades=" + QualitySettings.shadowCascades
                + " shadows=" + QualitySettings.shadows + " path=" + cam.renderingPath
                + " actual=" + cam.actualRenderingPath + " far=" + cam.farClipPlane
                + " aa=" + QualitySettings.antiAliasing + " rt=" + w + "x" + h);
        }
        var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
        var post = cam.GetComponent<PostFX>();
        bool usePost = post != null && post.enabled && post.mat != null;
        if (usePost) cam.depthTextureMode |= DepthTextureMode.Depth;
        cam.targetTexture = rt; cam.Render();
        // an editor frame never calls OnRenderImage, so run the post chain here as the phone does
        if (usePost)
        {
            var rt2 = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
            post.Process(rt, rt2);
            Graphics.Blit(rt2, rt);
            RenderTexture.ReleaseTemporary(rt2);
        }
        if (uiCam != null && hud != null)
        {
            hud.Rebuild(w, h);
            uiCam.orthographicSize = h * 0.5f;
            uiCam.targetTexture = rt;
            uiCam.Render();
        }
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        RenderTexture.active = null; cam.targetTexture = null; if (uiCam != null) uiCam.targetTexture = null;
        Debug.Log("SHOT saved " + path);
    }
}
