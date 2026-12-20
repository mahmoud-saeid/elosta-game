#!/usr/bin/env python3
"""Turn the scanned character "Rigged T-Pose Human Male w 50 Face Blendshapes" by Mike Alger
(Sketchfab, CC BY 4.0, files in tools/models/mike_alger/) into unity/Assets/Game/mike/Mike.glb,
laid out like the hero James (unity/Assets/Game/james/Jg.glb) so the game's Mixamo takes
(Assets/Game/c/c/A_*.glb) drive it as they are:

- one root "RootNode" in metres, Y up, no rotation; the bones hang straight under it as
  "mixamorig9:Hips/mixamorig9:Spine/..." with James's names, so a clip's curve paths resolve;
- every bone is turned in its rest pose to the same world orientation as James's bone of the same
  name. His rig and this one have different local axes (the arms differ by about 90 degrees),
  and the takes only carry rotations, so without this the arms would twist. The mesh does not
  move: each inverse bind matrix is rebuilt so the bind pose skins exactly as before;
- the helper joints of this export (Head_06_0 and the like, no transform of their own) stay,
  renamed x_<bone>_<n>, and the eyes keep their own orientation;
- the texture is packed into the .glb.

Run from the repo root: python3 tools/convert_mike_alger.py
"""
import json, os, re, struct
import numpy as np

SRC = "tools/models/mike_alger"
JAMES = "unity/Assets/Game/james/Jg.glb"
OUT = "unity/Assets/Game/mike/Mike.glb"


def read_glb(p):
    b = open(p, "rb").read()
    n, = struct.unpack("<I", b[12:16])
    j = json.loads(b[20:20 + n])
    o = 20 + n
    bl, = struct.unpack("<I", b[o:o + 4])
    return j, b[o + 8:o + 8 + bl]


def q2m(q):
    x, y, z, w = q
    return np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
                     [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                     [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])


def m2q(m):
    t = m[0, 0] + m[1, 1] + m[2, 2]
    if t > 0:
        s = np.sqrt(t + 1.0) * 2
        q = [(m[2, 1] - m[1, 2]) / s, (m[0, 2] - m[2, 0]) / s, (m[1, 0] - m[0, 1]) / s, 0.25 * s]
    elif m[0, 0] > m[1, 1] and m[0, 0] > m[2, 2]:
        s = np.sqrt(1.0 + m[0, 0] - m[1, 1] - m[2, 2]) * 2
        q = [0.25 * s, (m[0, 1] + m[1, 0]) / s, (m[0, 2] + m[2, 0]) / s, (m[2, 1] - m[1, 2]) / s]
    elif m[1, 1] > m[2, 2]:
        s = np.sqrt(1.0 + m[1, 1] - m[0, 0] - m[2, 2]) * 2
        q = [(m[0, 1] + m[1, 0]) / s, 0.25 * s, (m[1, 2] + m[2, 1]) / s, (m[0, 2] - m[2, 0]) / s]
    else:
        s = np.sqrt(1.0 + m[2, 2] - m[0, 0] - m[1, 1]) * 2
        q = [(m[0, 2] + m[2, 0]) / s, (m[1, 2] + m[2, 1]) / s, 0.25 * s, (m[1, 0] - m[0, 1]) / s]
    q = np.array(q)
    return q / np.linalg.norm(q)


def local_matrix(n):
    if "matrix" in n:
        return np.array(n["matrix"], dtype=float).reshape(4, 4).T
    m = np.eye(4)
    s = n.get("scale", [1, 1, 1])
    m[:3, :3] = q2m(n.get("rotation", [0, 0, 0, 1])) * np.array(s)
    m[:3, 3] = n.get("translation", [0, 0, 0])
    return m


def world_matrices(nodes, roots):
    w = {}
    def walk(i, pm):
        w[i] = pm @ local_matrix(nodes[i])
        for c in nodes[i].get("children", []):
            walk(c, w[i])
    for r in roots:
        walk(r, np.eye(4))
    return w


def rot_only(m):
    r = m[:3, :3].copy()
    for k in range(3):
        r[:, k] /= np.linalg.norm(r[:, k])
    return r


def main():
    # James: world rest orientation of every mixamorig9 bone
    jj, _ = read_glb(JAMES)
    jw = world_matrices(jj["nodes"], jj["scenes"][0]["nodes"])
    james_rot = {}
    for i, n in enumerate(jj["nodes"]):
        nm = n.get("name", "")
        if nm.startswith("mixamorig9:"):
            james_rot[nm.split(":", 1)[1]] = rot_only(jw[i])

    g = json.load(open(os.path.join(SRC, "scene.gltf")))
    binb = open(os.path.join(SRC, "scene.bin"), "rb").read()
    nodes = g["nodes"]
    W = world_matrices(nodes, g["scenes"][g.get("scene", 0)]["nodes"])
    skin = g["skins"][0]
    joints = skin["joints"]

    def acc_array(ai):
        a = g["accessors"][ai]
        bv = g["bufferViews"][a["bufferView"]]
        off = bv.get("byteOffset", 0) + a.get("byteOffset", 0)
        comp = {5126: ("f", 4), 5123: ("H", 2), 5125: ("I", 4), 5121: ("B", 1)}[a["componentType"]]
        ncomp = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4, "MAT4": 16}[a["type"]]
        stride = bv.get("byteStride", comp[1] * ncomp)
        out = np.zeros((a["count"], ncomp))
        for k in range(a["count"]):
            out[k] = struct.unpack_from("<" + comp[0] * ncomp, binb, off + k * stride)
        return out

    ibm = acc_array(skin["inverseBindMatrices"]).reshape(-1, 4, 4).transpose(0, 2, 1)

    # new names
    main_re = re.compile(r"^mixamorig_(.+?)_(\d{2,3})$")
    extra_re = re.compile(r"^mixamorig_(.+?)_(\d{2,3})_(\d+)$")
    newname = {}
    for i in joints:
        nm = nodes[i].get("name", "")
        m2 = extra_re.match(nm)
        m1 = main_re.match(nm)
        if m2:
            newname[i] = "x_%s_%s" % (m2.group(1), m2.group(3))
        elif m1:
            newname[i] = "mixamorig9:" + m1.group(1)
        else:
            newname[i] = nm

    # new world transform of each joint: original position (metres), James's orientation where he
    # has that bone, otherwise the parent's new orientation for a helper, or its own for the rest
    parent = {}
    for i, n in enumerate(nodes):
        for c in n.get("children", []):
            parent[c] = i
    Wn = {}
    matched = 0
    def new_world(i):
        if i in Wn:
            return Wn[i]
        m = np.eye(4)
        m[:3, 3] = W[i][:3, 3]
        bare = newname[i].split(":", 1)[1] if newname[i].startswith("mixamorig9:") else None
        if bare in james_rot:
            m[:3, :3] = james_rot[bare]
        elif newname[i].startswith("x_") and parent.get(i) in joints:
            m[:3, :3] = new_world(parent[i])[:3, :3]
        else:
            m[:3, :3] = rot_only(W[i])
        Wn[i] = m
        return m
    for i in joints:
        new_world(i)
        if newname[i].startswith("mixamorig9:") and newname[i].split(":", 1)[1] in james_rot:
            matched += 1

    # rebuilt inverse bind matrices: W_new * IBM_new == W_orig * IBM_orig
    ibm_new = []
    for k, i in enumerate(joints):
        ibm_new.append(np.linalg.inv(Wn[i]) @ W[i] @ ibm[k])

    # new node list: RootNode, the mesh nodes, Hips chain, _rootJoint as a loose leaf
    out_nodes = [{"name": "RootNode", "children": []}]
    idx = {}
    hips = next(i for i in joints if newname[i] == "mixamorig9:Hips")
    def add_joint(i, pnew):
        k = len(out_nodes)
        idx[i] = k
        pw = np.eye(4) if pnew is None else Wn[pnew]
        loc = np.linalg.inv(pw) @ Wn[i]
        out_nodes.append({"name": newname[i],
                          "translation": [float(v) for v in loc[:3, 3]],
                          "rotation": [float(v) for v in m2q(loc[:3, :3])]})
        kids = [c for c in nodes[i].get("children", []) if c in joints]
        if kids:
            out_nodes[k]["children"] = []
        for c in kids:
            out_nodes[k]["children"].append(add_joint(c, i))
        return k
    out_nodes[0]["children"].append(add_joint(hips, None))
    for i in joints:
        if i not in idx:
            k = len(out_nodes)
            idx[i] = k
            out_nodes.append({"name": newname[i] if newname[i] != "_rootJoint" else "x_rootJoint",
                              "translation": [float(v) for v in Wn[i][:3, 3]],
                              "rotation": [float(v) for v in m2q(Wn[i][:3, :3])]})
            out_nodes[0]["children"].append(k)
    for i, n in enumerate(nodes):
        if "mesh" in n:
            k = len(out_nodes)
            mname = g["meshes"][n["mesh"]].get("name", "") or "Body"
            mname = mname.split("_MikeAlger")[0] or "Body"
            out_nodes.append({"name": "Mike_" + mname, "mesh": n["mesh"], "skin": 0})
            out_nodes[0]["children"].append(k)

    # buffer: the old bin, then the new inverse bind matrices, then the texture
    blob = bytearray(binb)
    def pad():
        while len(blob) % 4:
            blob.append(0)
    pad()
    ibm_off = len(blob)
    for m in ibm_new:
        blob += struct.pack("<16f", *[float(v) for v in m.T.reshape(-1)])
    tex = open(os.path.join(SRC, g["images"][0]["uri"]), "rb").read()
    pad()
    tex_off = len(blob)
    blob += tex
    pad()

    bvs = g["bufferViews"]
    bvs.append({"buffer": 0, "byteOffset": ibm_off, "byteLength": 64 * len(joints)})
    g["accessors"].append({"bufferView": len(bvs) - 1, "componentType": 5126, "count": len(joints), "type": "MAT4"})
    skin_new = {"joints": [idx[i] for i in joints], "inverseBindMatrices": len(g["accessors"]) - 1,
                "skeleton": 0, "name": "MikeAlger"}
    bvs.append({"buffer": 0, "byteOffset": tex_off, "byteLength": len(tex)})
    g["images"] = [{"bufferView": len(bvs) - 1, "mimeType": "image/jpeg", "name": "MikeAlger_baseColor"}]
    for m in g["materials"]:
        m["name"] = m["name"].replace(".", "_")

    out = {"asset": {"version": "2.0", "generator": "tools/convert_mike_alger.py",
                     "extras": {"title": "Rigged T-Pose Human Male w 50 Face Blendshapes", "author": "Mike Alger",
                                "license": "CC-BY-4.0",
                                "source": "https://sketchfab.com/3d-models/rigged-t-pose-human-male-w-50-face-blendshapes-cc7e4596bcd145208a6992c757854c07"}},
           "scene": 0, "scenes": [{"name": "Root Scene", "nodes": [0]}],
           "nodes": out_nodes, "meshes": g["meshes"], "materials": g["materials"],
           "textures": g["textures"], "images": g["images"], "samplers": g.get("samplers", [{}]),
           "accessors": g["accessors"], "bufferViews": bvs, "skins": [skin_new],
           "buffers": [{"byteLength": len(blob)}]}
    js = json.dumps(out, separators=(",", ":")).encode()
    while len(js) % 4:
        js += b" "
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    total = 12 + 8 + len(js) + 8 + len(blob)
    with open(OUT, "wb") as f:
        f.write(struct.pack("<4sII", b"glTF", 2, total))
        f.write(struct.pack("<I4s", len(js), b"JSON"))
        f.write(js)
        f.write(struct.pack("<I4s", len(blob), b"BIN\0"))
        f.write(blob)
    hy = Wn[hips][1, 3]
    print("wrote", OUT, total, "bytes; joints", len(joints), "matched to James", matched, "hips y %.3f" % hy)


if __name__ == "__main__":
    main()
