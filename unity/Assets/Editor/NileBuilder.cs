using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Elosta;

// 1.5: the Nile under the bridge. The dump's river was two flat slabs painted 6 cm above the
// street, so it read as another pavement. The ground is opened up now and the water lies 1.9 m
// down between stone banks, runs under the bridge (which gets arches and piers) and on west past
// the desert road, which crosses it on a bridge of its own, for 450 m between rows of the city.
// The old ground collider and the invisible walls stay where they were: nobody can fall in.
public static partial class WorldBuilder
{
    const float WaterY = -1.9f;
    const float NorthZ = 92f, SouthZ = 190f, EastX = 70f, FarWestX = -480f;

    // the junction pad at the foot of the avenue reached 6 m out over the water: it ends at the
    // corniche now; and the island's lawn is a deeper green, it glowed beside the river
    static void FitToRiver(World world)
    {
        int fitted = 0;
        foreach (var n in world.nodes)
        {
            if (n.kind != "mesh" || n.mesh != "plane" || n.size == null || n.size.Length < 2 || n.xf == null) continue;
            if (Mathf.Abs(n.size[0] - 48f) < 0.1f && Mathf.Abs(n.size[1] - 30f) < 0.1f && Mathf.Abs(n.xf.p[2] + 83f) < 0.1f)
            {
                n.size[1] = 23.8f; n.xf.p[2] = -79.9f; fitted++;
            }
            else if (Mathf.Abs(n.size[0] - 104f) < 0.1f && Mathf.Abs(n.size[1] - 54f) < 0.1f)
            {
                n.mat.color = new float[] { 0.25f, 0.33f, 0.17f, 1f }; fitted++;
            }
        }
        Debug.Log("NILE fitted planes=" + fitted);
    }

    // the district ground plane and the two painted slabs give way to the pieces built here
    static bool OldRiver(Node n)
    {
        // the old piers' square heads stood up through the deck
        if (n.kind == "mesh" && n.mesh == "box" && n.size != null && n.size.Length >= 3 && n.xf != null && Mathf.Abs(n.size[1] - 4f) < 0.01f
            && Mathf.Abs(n.size[0] - 1.8f) < 0.01f && Mathf.Abs(Mathf.Abs(n.xf.p[0]) - 5.5f) < 0.01f && n.xf.p[2] < -92f && n.xf.p[2] > -136f) return true;
        if (n.kind != "mesh" || n.mesh != "plane" || n.size == null || n.size.Length < 2 || n.xf == null) return false;
        if (Mathf.Abs(n.size[0] - 470f) < 1f && Mathf.Abs(n.size[1] - 226f) < 1f) return true;
        return Mathf.Abs(n.size[0] - 220f) < 1f && Mathf.Abs(n.xf.p[0] + 40f) < 1f && (Mathf.Abs(n.size[1] - 44f) < 1f || Mathf.Abs(n.size[1] - 54f) < 1f);
    }

    // true for the map-edge blocks that would stand in the river's way at the west edge
    static bool InRiverGap(float sx, float z0, float z1) { return sx < 0f && z1 > NorthZ - 8f && z0 < SouthZ + 8f; }

    static GameObject NilePiece(Transform parent, string name, Mesh mesh, Material mat, Vector3 at, Vector3 scale)
    {
        var g = new GameObject(name);
        g.transform.SetParent(parent, false);
        g.transform.position = at;
        g.transform.localScale = scale;
        g.AddComponent<MeshFilter>().sharedMesh = mesh;
        g.AddComponent<MeshRenderer>().sharedMaterial = mat;
        return g;
    }

    static void NileBox(Transform parent, string name, Material mat, float x0, float x1, float y0, float y1, float z0, float z1)
    {
        NilePiece(parent, name, Prim(PrimitiveType.Cube), mat, new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f), new Vector3(x1 - x0, y1 - y0, z1 - z0));
    }

    static void NileGround(Transform parent, Material mat, float y, float x0, float x1, float z0, float z1)
    {
        NilePiece(parent, "nileGround", Prim(PrimitiveType.Plane), mat, new Vector3((x0 + x1) * 0.5f, y, (z0 + z1) * 0.5f), new Vector3((x1 - x0) / 10f, 1f, (z1 - z0) / 10f));
    }

    static void NileWall(Transform parent, string name, Vector3 centre, Vector3 size)
    {
        var g = new GameObject(name);
        g.transform.SetParent(parent, false);
        g.transform.position = centre;
        g.AddComponent<BoxCollider>().size = size;
    }

    class NileMesh
    {
        public List<Vector3> v = new List<Vector3>();
        public List<int> a = new List<int>(), b = new List<int>();
        // flat shaded; both sides when asked
        public void Tri(List<int> t, Vector3 p, Vector3 q, Vector3 r, bool two = false)
        {
            int i = v.Count; v.Add(p); v.Add(q); v.Add(r); t.Add(i); t.Add(i + 1); t.Add(i + 2);
            if (two) { i = v.Count; v.Add(p); v.Add(r); v.Add(q); t.Add(i); t.Add(i + 1); t.Add(i + 2); }
        }
        public void Quad(List<int> t, Vector3 p, Vector3 q, Vector3 r, Vector3 s, bool two = false) { Tri(t, p, q, r, two); Tri(t, p, r, s, two); }
        public Mesh Make(string name, bool smooth = false)
        {
            var m = new Mesh(); m.name = name;
            m.SetVertices(v);
            m.subMeshCount = b.Count > 0 ? 2 : 1;
            m.SetTriangles(a, 0);
            if (b.Count > 0) m.SetTriangles(b, 1);
            m.RecalculateNormals(); m.RecalculateBounds();
            if (smooth)
            {
                // corners that share a place and face roughly the same way share a normal
                var ns = m.normals;
                var res = new Vector3[ns.Length];
                for (int i = 0; i < ns.Length; i++)
                {
                    Vector3 sum = Vector3.zero;
                    for (int j = 0; j < ns.Length; j++)
                        if ((v[i] - v[j]).sqrMagnitude < 1e-6f && Vector3.Dot(ns[i], ns[j]) > 0.6f) sum += ns[j];
                    res[i] = sum.normalized;
                }
                m.normals = res;
            }
            return m;
        }
    }

    static Material NileMat(string name, Color c, float gloss)
    {
        var m = new Material(Shader.Find("Standard"));
        m.name = name; m.color = c;
        m.SetFloat("_Glossiness", gloss); m.SetFloat("_Metallic", 0f);
        return m;
    }

    // a date palm, foot at the origin: a leaning trunk and a crown of feathered fronds
    static Mesh PalmMesh(int seed, float height)
    {
        var rnd = new System.Random(seed);
        System.Func<float, float, float> R = (lo, hi) => lo + (hi - lo) * (float)rnd.NextDouble();
        var m = new NileMesh();
        const int rings = 6, sides = 7;
        float leanX = R(-0.7f, 0.7f);
        float leanZ = R(-0.7f, 0.7f);
        System.Func<float, Vector3> spine = k => new Vector3(leanX * k * k, height * k, leanZ * k * k);
        for (int i = 0; i < rings; i++)
        {
            float k0 = i / (float)rings, k1 = (i + 1f) / rings;
            float r0 = Mathf.Lerp(0.24f, 0.15f, k0) + (i == 0 ? 0.08f : 0f), r1 = Mathf.Lerp(0.24f, 0.15f, k1);
            for (int s = 0; s < sides; s++)
            {
                float a0 = s * Mathf.PI * 2f / sides, a1 = (s + 1) * Mathf.PI * 2f / sides;
                Vector3 d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)), d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                m.Quad(m.a, spine(k0) + d0 * r0, spine(k1) + d0 * r1, spine(k1) + d1 * r1, spine(k0) + d1 * r0);
            }
        }
        Vector3 top = spine(1f);
        const int fronds = 15, seg = 7;
        for (int f = 0; f < fronds; f++)
        {
            float ang = f * 2.39996f + R(-0.2f, 0.2f);
            float up = Mathf.Lerp(1.15f, -0.15f, f / (fronds - 1f)) + R(-0.1f, 0.1f);
            float len = R(2.5f, 3.2f);
            Vector3 dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)), side = new Vector3(-dir.z, 0f, dir.x);
            System.Func<float, Vector3> rib = k => top + dir * (len * k * Mathf.Cos(up * 0.6f)) + Vector3.up * (Mathf.Sin(up) * len * k - 1.9f * k * k);
            for (int s = 0; s < seg; s++)
            {
                float k0 = 0.10f + 0.90f * s / seg, k1 = 0.10f + 0.90f * (s + 0.86f) / seg;
                float w = 0.62f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(0.18f + 0.80f * k0));
                Vector3 p0 = rib(k0), p1 = rib(k1), tip = rib(Mathf.Min(1.08f, k1 + 0.16f));
                m.Tri(m.b, p0, p1, tip + side * w + Vector3.down * (w * 0.45f), true);
                m.Tri(m.b, p0, tip - side * w + Vector3.down * (w * 0.45f), p1, true);
            }
        }
        return m.Make("palm" + seed);
    }

    // a felucca pointing along +z, waterline at y 0: hull and thwarts, then the mast, yard and sail
    static GameObject Boat(Transform parent, string name, float len, bool sail, Material hull, Material wood, Material cloth)
    {
        var g = new GameObject(name);
        g.transform.SetParent(parent, false);
        var m = new NileMesh();
        const int n = 12;
        float hw = len * 0.155f;
        System.Func<float, float> beam = k => hw * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Clamp(0.06f + 0.88f * k, 0f, 1f)), 0.7f) * (k > 0.96f ? 0.25f : 1f);
        System.Func<float, float> sheer = k => 0.55f + 0.75f * Mathf.Pow(Mathf.Abs(k - 0.42f) * 1.55f, 2.2f);
        for (int i = 0; i < n; i++)
        {
            float k0 = i / (float)n, k1 = (i + 1f) / n;
            float z0 = (k0 - 0.5f) * len, z1 = (k1 - 0.5f) * len;
            foreach (float s in new[] { -1f, 1f })
            {
                Vector3 t0 = new Vector3(s * beam(k0), sheer(k0), z0), t1 = new Vector3(s * beam(k1), sheer(k1), z1);
                Vector3 l0 = new Vector3(s * beam(k0) * 0.72f, -0.25f, z0), l1 = new Vector3(s * beam(k1) * 0.72f, -0.25f, z1);
                Vector3 i0 = t0 + new Vector3(-s * 0.10f, 0.02f, 0f), i1 = t1 + new Vector3(-s * 0.10f, 0.02f, 0f);
                Vector3 f0 = new Vector3(s * beam(k0) * 0.6f, 0.16f, z0), f1 = new Vector3(s * beam(k1) * 0.6f, 0.16f, z1);
                m.Quad(m.a, l0, t0, t1, l1, true);
                m.Quad(m.b, t0, i0, i1, t1, true);
                m.Quad(m.b, i0, f0, f1, i1, true);
                m.Quad(m.b, f0, new Vector3(0f, 0.16f, z0), new Vector3(0f, 0.16f, z1), f1, true);
            }
        }
        foreach (float k in new[] { 0f, 1f })
        {
            float z = (k - 0.5f) * len;
            m.Quad(m.a, new Vector3(-beam(k), sheer(k), z), new Vector3(beam(k), sheer(k), z), new Vector3(beam(k) * 0.72f, -0.25f, z), new Vector3(-beam(k) * 0.72f, -0.25f, z), true);
        }
        foreach (float k in new[] { 0.22f, 0.4f, 0.74f })
        {
            float z = (k - 0.5f) * len, w = beam(k) * 0.9f;
            m.Quad(m.b, new Vector3(-w, 0.5f, z - 0.16f), new Vector3(-w, 0.5f, z + 0.16f), new Vector3(w, 0.5f, z + 0.16f), new Vector3(w, 0.5f, z - 0.16f), true);
        }
        g.AddComponent<MeshFilter>().sharedMesh = m.Make(name + "Hull", true);
        g.AddComponent<MeshRenderer>().sharedMaterials = new[] { hull, wood };
        if (!sail) return g;

        var r = new NileMesh();
        float mz = len * 0.16f, mh = len * 0.62f;
        System.Action<Vector3, Vector3, float> pole = (p, q, rad) =>
        {
            Vector3 d = (q - p).normalized, u = Vector3.Cross(d, Vector3.right).normalized, w2 = Vector3.Cross(d, u);
            for (int s = 0; s < 6; s++)
            {
                float a0 = s * Mathf.PI / 3f, a1 = (s + 1) * Mathf.PI / 3f;
                Vector3 e0 = (u * Mathf.Cos(a0) + w2 * Mathf.Sin(a0)) * rad, e1 = (u * Mathf.Cos(a1) + w2 * Mathf.Sin(a1)) * rad;
                r.Quad(r.a, p + e0, q + e0, q + e1, p + e1, true);
            }
        };
        pole(new Vector3(0f, 0.1f, mz), new Vector3(0f, mh, mz), 0.07f);
        Vector3 tack = new Vector3(0.12f, 0.95f, len * 0.47f), peak = new Vector3(0.12f, len * 1.22f, -len * 0.20f), clew = new Vector3(0.5f, 0.95f, -len * 0.42f);
        pole(tack + new Vector3(0f, -0.2f, 0.1f), peak + (peak - tack) * 0.03f, 0.055f);
        // the lateen sail: a triangle with the wind in it
        const int g1 = 9;
        System.Func<int, int, Vector3> at = (i, j) =>
        {
            float u = i / (float)g1, v2 = j / (float)g1;
            Vector3 onYard = Vector3.Lerp(tack, peak, u);
            Vector3 onFoot = Vector3.Lerp(tack, clew, u);
            Vector3 p = Vector3.Lerp(onFoot, onYard, v2);
            float belly = Mathf.Sin(Mathf.PI * v2) * Mathf.Sin(Mathf.PI * Mathf.Min(1f, u * 1.02f)) * len * 0.085f;
            return p + new Vector3(belly, 0f, 0f);
        };
        for (int i = 0; i < g1; i++)
            for (int j = 0; j < g1; j++)
                r.Quad(r.b, at(i, j), at(i, j + 1), at(i + 1, j + 1), at(i + 1, j), true);
        var rig = new GameObject("rig");
        rig.transform.SetParent(g.transform, false);
        rig.AddComponent<MeshFilter>().sharedMesh = r.Make(name + "Rig", true);
        rig.AddComponent<MeshRenderer>().sharedMaterials = new[] { wood, cloth };
        return g;
    }

    static void BuildNile(Transform root)
    {
        var nile = new GameObject("Nile");
        nile.transform.SetParent(root, false);
        nile.AddComponent<NileLife>();
        Transform tr = nile.transform;

        var sand = GetMat(new Mat { color = new float[] { 0.62f, 0.57f, 0.47f, 1f }, rough = 0.9f });
        var stone = GetMat(new Mat { color = new float[] { 0.66f, 0.60f, 0.49f, 1f }, rough = 0.9f });
        var coping = GetMat(new Mat { color = new float[] { 0.74f, 0.70f, 0.61f, 1f }, rough = 0.85f });
        var conc = GetMat(new Mat { color = new float[] { 0.62f, 0.61f, 0.58f, 1f }, rough = 0.9f });

        // ---- the water ----
        var sh = Shader.Find("Game/Nile");
        var waves = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Game/tex/nile_waves_orm.png");
        if (sh == null || waves == null) Debug.LogError("NILE missing shader=" + (sh != null) + " waves=" + (waves != null));
        var water = new Material(sh != null ? sh : Shader.Find("Standard"));
        water.name = "nile_water";
        if (sh != null && waves != null) water.SetTexture("_Waves", waves);
        NilePiece(tr, "nileWater", Prim(PrimitiveType.Plane), water, new Vector3((FarWestX + EastX) * 0.5f, WaterY, 141f),
            new Vector3((EastX - FarWestX) / 10f, 1f, (SouthZ - NorthZ) / 10f));

        // ---- the ground round it: the district's, and the city edge's further out ----
        NileGround(tr, sand, -0.06f, -235f, 235f, 70f, NorthZ);
        NileGround(tr, sand, -0.06f, -235f, 235f, SouthZ, 296f);
        NileGround(tr, sand, -0.06f, EastX, 235f, NorthZ, SouthZ);
        NileGround(tr, sand, -0.14f, FarWestX, 400f, -70f, NorthZ);
        NileGround(tr, sand, -0.14f, FarWestX, 400f, SouthZ, 430f);
        NileGround(tr, sand, -0.14f, EastX, 400f, NorthZ, SouthZ);

        // ---- the banks: pitched stone down to the water, a coping along the top ----
        {
            var m = new NileMesh();
            float d = 2.8f, run = 2.6f;
            m.Quad(m.a, new Vector3(EastX, 0f, NorthZ), new Vector3(FarWestX, 0f, NorthZ), new Vector3(FarWestX, -d, NorthZ + run), new Vector3(EastX, -d, NorthZ + run), true);
            m.Quad(m.a, new Vector3(EastX, 0f, SouthZ), new Vector3(FarWestX, 0f, SouthZ), new Vector3(FarWestX, -d, SouthZ - run), new Vector3(EastX, -d, SouthZ - run), true);
            m.Quad(m.a, new Vector3(EastX, 0f, NorthZ), new Vector3(EastX, 0f, SouthZ), new Vector3(EastX - run, -d, SouthZ), new Vector3(EastX - run, -d, NorthZ), true);
            NilePiece(tr, "nileBanks", m.Make("nileBanks"), stone, Vector3.zero, Vector3.one);
        }
        NileBox(tr, "nileCoping", coping, FarWestX, -8f, -0.3f, 0.10f, 91.7f, 92.3f);
        NileBox(tr, "nileCoping", coping, 8f, EastX, -0.3f, 0.10f, 91.7f, 92.3f);
        NileBox(tr, "nileCoping", coping, FarWestX, EastX, -0.3f, 0.16f, 189.8f, 190.4f);
        NileBox(tr, "nileCoping", coping, 69.7f, 70.3f, -0.3f, 0.16f, NorthZ, SouthZ);
        // the island stands in the river on quay walls
        NileBox(tr, "islandQuay", stone, -52.2f, 52.2f, -4f, 0.02f, 135.8f, 136.6f);
        NileBox(tr, "islandQuay", stone, -52.2f, 52.2f, -4f, 0.02f, 189.4f, 190.2f);
        NileBox(tr, "islandQuay", stone, -52.2f, -51.4f, -4f, 0.02f, 136f, 190f);
        NileBox(tr, "islandQuay", stone, 51.4f, 52.2f, -4f, 0.02f, 136f, 190f);
        NileBox(tr, "islandCoping", coping, -52.4f, -8f, 0.0f, 0.22f, 135.7f, 136.2f);
        NileBox(tr, "islandCoping", coping, 8f, 52.4f, 0.0f, 0.22f, 135.7f, 136.2f);
        NileBox(tr, "islandCoping", coping, -52.4f, -51.9f, 0.0f, 0.22f, 136f, 190f);
        NileBox(tr, "islandCoping", coping, 51.9f, 52.4f, 0.0f, 0.22f, 136f, 190f);
        // the wall behind Bab Zuweila reaches 11 m over the river: it stands on a stone footing
        NileBox(tr, "babFooting", stone, -99.4f, -92.6f, -4f, 0.02f, 90f, 104.2f);

        // the corniche wall stopped 9 m short of the river's old west end; it goes on to the desert road
        for (int i = 0; i < 5; i++)
        {
            float x = -146.4f - i * 9.6f;
            if (x < -186f) break;
            NileBox(tr, "nileWall", coping, x - 4.6f, x + 4.6f, 0f, 1f, 90.35f, 90.85f);
            NileWall(tr, "colNileWall", new Vector3(x, 0.5f, 90.6f), new Vector3(9.2f, 1f, 0.5f));
        }
        NileBox(tr, "nileWall", coping, 55.4f, 64.6f, 0f, 1f, 90.35f, 90.85f);
        NileWall(tr, "colNileWall", new Vector3(60f, 0.5f, 90.6f), new Vector3(9.2f, 1f, 0.5f));

        // ---- the bridge: arches down both sides, piers with rounded cutwaters ----
        float[] pierZ = { 103f, 114f, 125f };
        {
            var m = new NileMesh();
            float[] ends = { 92f, 103f, 114f, 125f, 136f };
            foreach (float sx in new[] { -1f, 1f })
                for (int s = 0; s < 4; s++)
                {
                    const int seg = 14;
                    for (int i = 0; i < seg; i++)
                    {
                        float k0 = i / (float)seg, k1 = (i + 1f) / seg;
                        float z0 = Mathf.Lerp(ends[s] + 0.8f, ends[s + 1] - 0.8f, k0), z1 = Mathf.Lerp(ends[s] + 0.8f, ends[s + 1] - 0.8f, k1);
                        float y0 = -1.75f + 1.45f * Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow(2f * k0 - 1f, 2f)));
                        float y1 = -1.75f + 1.45f * Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow(2f * k1 - 1f, 2f)));
                        float xo = sx * 8.15f, xi = -sx * 8.15f;
                        m.Quad(m.a, new Vector3(xo, 0.30f, z0), new Vector3(xo, 0.30f, z1), new Vector3(xo, y1, z1), new Vector3(xo, y0, z0), true);
                        // the vault, drawn once
                        if (sx > 0f) m.Quad(m.a, new Vector3(xo, y0, z0), new Vector3(xo, y1, z1), new Vector3(xi, y1, z1), new Vector3(xi, y0, z0), true);
                    }
                }
            NilePiece(tr, "bridgeArches", m.Make("bridgeArches"), conc, Vector3.zero, Vector3.one);
        }
        foreach (float sx in new[] { -1f, 1f })
            NileBox(tr, "bridgeCornice", coping, sx * 8.2f - 0.25f, sx * 8.2f + 0.25f, 0.22f, 0.46f, 91f, 137f);
        foreach (float pz in pierZ)
        {
            NileBox(tr, "bridgePier", stone, -8.6f, 8.6f, -4f, 0.28f, pz - 0.85f, pz + 0.85f);
            foreach (float sx in new[] { -1f, 1f })
            {
                NilePiece(tr, "bridgeCutwater", Cylinder(1.05f, 1.2f, 3.6f), stone, new Vector3(sx * 8.7f, -2.0f, pz), Vector3.one);
                NilePiece(tr, "bridgeCap", Cylinder(0.25f, 1.15f, 0.4f), coping, new Vector3(sx * 8.7f, 0.0f, pz), Vector3.one);
            }
        }

        // ---- the desert road crosses the river on a low bridge of its own ----
        NileBox(tr, "desertBridge", conc, -206f, -186f, -0.9f, 0.0f, NorthZ, SouthZ);
        foreach (float ex in new[] { -205.8f, -186.2f })
            NileBox(tr, "desertBridgeKerb", coping, ex - 0.25f, ex + 0.25f, 0f, 0.9f, NorthZ, SouthZ);
        for (float pz = 104f; pz < 186f; pz += 13f)
            NileBox(tr, "desertPier", stone, -205.6f, -186.4f, -4f, -0.9f, pz - 0.7f, pz + 0.7f);
        // and nobody walks or drives onto the new stretches of water
        NileWall(tr, "colRiverW1", new Vector3(-168f, 2f, 141f), new Vector3(36f, 4f, 98f));
        NileWall(tr, "colRiverW2", new Vector3(-221f, 2f, 141f), new Vector3(30f, 4f, 98f));

        // ---- the city along both banks past the map's edge, and across the far end ----
        {
            var rnd = new System.Random(63);
            var cols = new[] { new float[] { 0.80f, 0.72f, 0.58f, 1f }, new float[] { 0.74f, 0.66f, 0.54f, 1f }, new float[] { 0.70f, 0.64f, 0.58f, 1f }, new float[] { 0.82f, 0.76f, 0.64f, 1f } };
            int n = 0;
            System.Action<float, float, float, float, float> block = (x, z, w, d, h) =>
            {
                NilePiece(tr, "nileCity" + n, Prim(PrimitiveType.Cube), GetMat(new Mat { color = cols[n % cols.Length], rough = 0.9f }, "facade"), new Vector3(x, h * 0.5f, z), new Vector3(w, h, d));
                n++;
            };
            foreach (float bz in new[] { 76f, 206f })
                for (float x = -238f; x > -470f; )
                {
                    float w = 14f + (float)rnd.NextDouble() * 11f;
                    block(x - w * 0.5f, bz + (float)rnd.NextDouble() * 3f, w, 16f, 13f + (float)rnd.NextDouble() * 26f);
                    x -= w + 2f;
                }
            for (float z = 84f; z < 204f; )
            {
                float d = 14f + (float)rnd.NextDouble() * 10f;
                block(FarWestX + 6f, z + d * 0.5f, 16f, d, 20f + (float)rnd.NextDouble() * 34f);
                z += d + 1.5f;
            }
            Debug.Log("NILE bank blocks=" + n);
        }

        // ---- palms ----
        var bark = NileMat("palm_bark", new Color(0.40f, 0.31f, 0.22f), 0.05f);
        var leaf = NileMat("palm_leaf", new Color(0.26f, 0.38f, 0.15f), 0.18f);
        var palms = new[] { PalmMesh(3, 6.4f), PalmMesh(8, 7.6f), PalmMesh(15, 5.6f) };
        int np = 0;
        System.Action<float, float> palm = (x, z) =>
        {
            var g = new GameObject("palm" + np);
            g.transform.SetParent(tr, false);
            g.transform.position = new Vector3(x, 0f, z);
            g.transform.rotation = Quaternion.Euler(0f, np * 77f, 0f);
            g.transform.localScale = Vector3.one * (0.9f + 0.07f * (np % 4));
            g.AddComponent<MeshFilter>().sharedMesh = palms[np % palms.Length];
            g.AddComponent<MeshRenderer>().sharedMaterials = new[] { bark, leaf };
            np++;
        };
        for (float z = 147f; z < 182f; z += 8.5f) { palm(-50.9f, z); palm(50.9f, z + 3f); }
        for (float x = -178f; x < 66f; x += 13.5f) if (Mathf.Abs(x) > 54f) palm(x, 192.6f);
        for (float z = 99f; z < 188f; z += 11f) palm(72.6f, z);

        // ---- boats: feluccas west of the bridge, one and a rowing boat east of it ----
        var hullW = NileMat("boat_white", new Color(0.88f, 0.87f, 0.82f), 0.35f);
        var hullB = NileMat("boat_blue", new Color(0.12f, 0.33f, 0.50f), 0.35f);
        var wood = NileMat("boat_wood", new Color(0.42f, 0.27f, 0.15f), 0.2f);
        var cloth = NileMat("boat_sail", new Color(0.95f, 0.92f, 0.84f), 0.05f);
        System.Action<string, float, bool, Material, Vector3, Vector3, float, float, float> boat = (nm, len, sail, hm, a, b, at0, speed, ph) =>
        {
            var g = Boat(tr, nm, len, sail, hm, wood, cloth);
            a.y = b.y = WaterY;
            g.transform.position = Vector3.Lerp(a, b, at0);
            Vector3 d = b - a;
            g.transform.rotation = d.sqrMagnitude > 0.01f ? Quaternion.LookRotation(d.normalized) : Quaternion.Euler(0f, 80f, 0f);
            var nb = g.AddComponent<NileBoat>();
            nb.a = a; nb.b = b; nb.speed = speed; nb.phase = ph;
        };
        boat("felucca0", 9f, true, hullW, new Vector3(-24f, 0f, 108f), new Vector3(-86f, 0f, 112f), 0.18f, 1.2f, 0f);
        boat("felucca1", 8f, true, hullB, new Vector3(-170f, 0f, 122f), new Vector3(-66f, 0f, 127f), 0.75f, 1.0f, 3f);
        boat("felucca2", 10f, true, hullW, new Vector3(-72f, 0f, 160f), new Vector3(-172f, 0f, 150f), 0.45f, 1.4f, 7f);
        boat("felucca3", 8.5f, true, hullB, new Vector3(20f, 0f, 124f), new Vector3(56f, 0f, 112f), 0.45f, 0.9f, 11f);
        boat("rowboat0", 4.6f, false, hullB, new Vector3(23f, 0f, 97.2f), new Vector3(23f, 0f, 97.2f), 0f, 0f, 2f);
        boat("rowboat1", 4.6f, false, hullW, new Vector3(-30f, 0f, 97.0f), new Vector3(-30f, 0f, 97.0f), 0f, 0f, 5f);
        Debug.Log("NILE built palms=" + np + " boats=6 shader=" + (sh != null && sh.isSupported));
    }
}
