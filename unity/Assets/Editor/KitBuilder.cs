using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// Places the modeller's street kit in place of the block boxes on the avenue.
//
// Metres, no scaling. A module's origin is the centre of its footprint with the base at 0, and
// the facade faces +Z (Blender -Y exports to +Z in glTF, and glTFast keeps +Z as forward). Every
// module node in the file carries a placement translation so the file can be opened and read in
// any viewer; instancing a module and setting its own position is what clears that translation.
//
// The ground module is 4.2 tall and each floor 3.0, so a block of height bh stacks
// ground at 0, floors at 4.2 + 3k, and the roof at 4.2 + 3n. Balconies reach 1 m past the
// facade line, which is why the module centre sits 6 m behind the facade, not 6 m from it.
public static class KitBuilder
{
    const string KitPath = "Assets/Game/kit/cairo_street_kit.gltf";
    const float GroundH = 4.2f;
    const float FloorH = 3.0f;
    const float HalfDepth = 6f;

    static readonly Dictionary<string, GameObject> modules = new Dictionary<string, GameObject>();
    static readonly Dictionary<string, Material> signMats = new Dictionary<string, Material>();
    static string[] signs;
    static Mesh quad;

    public static bool Load()
    {
        modules.Clear();
        var root = AssetDatabase.LoadAssetAtPath<GameObject>(KitPath);
        if (root == null) { Debug.LogWarning("KIT missing " + KitPath); return false; }
        foreach (Transform t in root.transform) modules[t.name] = t.gameObject;

        var list = new List<string>();
        foreach (string g in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Game/signs" }))
            list.Add(AssetDatabase.GUIDToAssetPath(g));
        list.Sort(System.StringComparer.Ordinal);
        signs = list.ToArray();
        quad = null;
        Debug.Log("KIT modules=" + modules.Count + " signs=" + signs.Length);
        return modules.Count > 0;
    }

    public static bool Ready { get { return modules.Count > 0; } }

    static Mesh Quad()
    {
        if (quad != null) return quad;
        var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad = go.GetComponent<MeshFilter>().sharedMesh;
        Object.DestroyImmediate(go);
        return quad;
    }

    static GameObject Spawn(string name, Transform parent, Vector3 pos, float yaw)
    {
        GameObject src;
        if (!modules.TryGetValue(name, out src)) { Debug.LogWarning("KIT no module " + name); return null; }
        var go = (GameObject)Object.Instantiate(src, parent);
        go.name = name;
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        go.transform.localScale = Vector3.one;
        return go;
    }

    static void Prop(Transform parent, string name, Vector3 centre, float yaw, float roofY, float dx, float dz)
    {
        var off = Quaternion.Euler(0f, yaw, 0f) * new Vector3(dx, 0f, dz);
        Spawn(name, parent, centre + new Vector3(off.x, roofY, off.z), yaw);
    }

    // The kit's shop boards are deliberately blank. His own Arabic sign art goes on them, at the
    // top of the 4.2 m ground floor, one board per shop bay.
    static void Signs(Transform parent, Vector3 centre, float yaw, int w, string ground, int index)
    {
        if (signs == null || signs.Length == 0) return;
        float bw = w * 0.40f;
        float bh = bw / 4.3f;
        float off = w * 0.25f;
        Place(signs[index % signs.Length], parent, centre, yaw, -off, 3.62f, bw, bh);
        if (ground != "B") Place(signs[(index + 5) % signs.Length], parent, centre, yaw, off, 3.62f, bw, bh);
    }

    static void Place(string texPath, Transform parent, Vector3 centre, float yaw, float dx, float y, float w, float h)
    {
        Material mat;
        if (!signMats.TryGetValue(texPath, out mat))
        {
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            if (tex == null) return;
            mat = new Material(Shader.Find("Standard"));
            mat.mainTexture = tex;
            mat.color = Color.white;
            mat.SetFloat("_Glossiness", 0.1f);
            mat.SetFloat("_Metallic", 0f);
            signMats[texPath] = mat;
        }
        var off = Quaternion.Euler(0f, yaw, 0f) * new Vector3(dx, 0f, HalfDepth + 0.07f);
        var go = new GameObject("shop_sign");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = centre + new Vector3(off.x, y, off.z);
        go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        go.transform.localScale = new Vector3(w, h, 1f);
        go.AddComponent<MeshFilter>().sharedMesh = Quad();
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    static string TypeFor(int block, int floor)
    {
        // his facades carry balconies on every floor; the kit's open-balcony module is the match,
        // with the occasional window bay or closed aluminium balcony for variety
        if ((block * 7 + floor * 3) % 5 == 0) return "E";
        if ((block + floor) % 4 == 0) return "W";
        return "B";
    }

    // side is -1 for the row at negative x and +1 for the row at positive x; facadeX is the
    // street-facing plane; czGodot is the z from the Godot dump, which the scene mirrors.
    public static int Block(Transform parent, int side, float facadeX, float czGodot, float frontage, float height, int index)
    {
        int w = Mathf.Clamp(Mathf.RoundToInt(frontage), 11, 14);
        int floors = Mathf.Max(2, Mathf.RoundToInt((height - GroundH) / FloorH));
        string[] styles = { "ochre", "cream", "grey" };
        string[] grounds = { "A", "B", "C" };
        string style = styles[((index % 3) + 3) % 3];
        string ground = grounds[((index % 3) + 3) % 3];
        float yaw = side < 0 ? 90f : -90f;
        var c = new Vector3(facadeX + side * HalfDepth, 0f, -czGodot);

        int placed = 0;
        if (Spawn("ground_" + ground + "_w" + w, parent, c, yaw) != null) placed++;
        for (int k = 0; k < floors; k++)
        {
            string type = TypeFor(index, k);
            if (Spawn("floor_" + style + "_" + type + "_w" + w, parent, c + new Vector3(0f, GroundH + FloorH * k, 0f), yaw) != null) placed++;
        }
        float roofY = GroundH + FloorH * floors;
        if (Spawn("roof_" + style + "_w" + w, parent, c + new Vector3(0f, roofY, 0f), yaw) != null) placed++;

        Prop(parent, "prop_stair_head", c, yaw, roofY, w * 0.26f, 0f);
        Prop(parent, "prop_water_tank", c, yaw, roofY, -w * 0.26f, 1.0f);
        if (index % 3 != 1) Prop(parent, "prop_dish", c, yaw, roofY, w * 0.08f, -2.2f);

        Signs(parent, c, yaw, w, ground, index);
        // The kit replaced the dump's block, and the block's collider went with it, so nothing
        // stopped the camera at a street building: it swung into the flats. One box per block.
        var colGo = new GameObject("colKit" + index);
        colGo.transform.SetParent(parent, false);
        colGo.transform.position = c + new Vector3(0f, (roofY + 1.2f) * 0.5f, 0f);
        var bc = colGo.AddComponent<BoxCollider>();
        bc.size = new Vector3(HalfDepth * 2f, roofY + 1.2f, w);
        return placed;
    }
}
