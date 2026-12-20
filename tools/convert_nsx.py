#!/usr/bin/env python3
"""Turn "Honda NSX 1990" by Lexyc16 (Sketchfab, CC BY 4.0, files in tools/models/honda_nsx_1990/)
into unity/Assets/Game/v2/nsx.gltf + .bin + textures, laid out the way the game's cars are:

- metres, Y up, +Z forward, the tyres standing on y = 0, real length (4.40 m, the 1990 NSX);
- one root "nsx" with no transform; every part's own transform is baked into its node, so no
  part carries a rotation the game does not expect;
- the four wheel pivots are nsx_wheel_fl/fr/rl/rr at the hub centres with no rotation (Car,
  RoadFollower and DriverSeat find them by "_wheel_" and spin them about local X); the meshes
  under them are named nsx_tyre_* so they are not spun twice;
- the white paint is named nsx_body_pbr so the game paints it like its other cars, the dark canopy
  (windows and roof in one) stays nearly opaque, the pop-up headlamp reflectors as a glow, the tyre rubber as rubber;
- the pop-up headlamp animation is left out.

Run from the repo root: python3 tools/convert_nsx.py
"""
import json, os, shutil, struct
import numpy as np

SRC = "tools/models/honda_nsx_1990"
OUT = "unity/Assets/Game/v2/nsx"
LENGTH = 4.40

import sys
sys.path.insert(0, os.path.dirname(__file__))
from convert_mike_alger import local_matrix, m2q  # noqa: E402

WHEELS = {"Circle.001_9": "fl", "Circle.004_21": "fr", "Circle.002_19": "rl", "Circle.003_20": "rr"}
DROP = set()   # Plane_11 and Plane.001_13 are the black roof shell and a grille, not ground planes
MATS = {"Material.003": "nsx_body_pbr", "Material.004": "nsx_canopy_tint",
        "Material.007": "nsx_headlamp_glass", "Material.014": "nsx_indicator_glass",
        "Material.008": "nsx_lamps_glow", "Material.011": "nsx_rubber"}


def main():
    g = json.load(open(os.path.join(SRC, "scene.gltf")))
    N = g["nodes"]
    W = {}
    def walk(i, pm):
        W[i] = pm @ local_matrix(N[i])
        for c in N[i].get("children", []):
            walk(c, W[i])
    for r in g["scenes"][g.get("scene", 0)]["nodes"]:
        walk(r, np.eye(4))

    group_of = {}   # mesh node -> top part name under GLTF_SceneRootNode
    top = next(i for i, n in enumerate(N) if n.get("name") == "GLTF_SceneRootNode")
    for c in N[top]["children"]:
        for k in [c] + N[c].get("children", []):
            group_of[k] = N[c]["name"]

    # bounds of everything that is kept, to set scale and ground
    def corners(i):
        out = []
        for p in g["meshes"][N[i]["mesh"]]["primitives"]:
            a = g["accessors"][p["attributes"]["POSITION"]]
            for x in (a["min"][0], a["max"][0]):
                for y in (a["min"][1], a["max"][1]):
                    for z in (a["min"][2], a["max"][2]):
                        out.append((W[i] @ np.array([x, y, z, 1.0]))[:3])
        return out
    keep = [i for i, n in enumerate(N) if "mesh" in n and group_of.get(i) not in DROP]
    pts = np.array([p for i in keep for p in corners(i)])
    lo, hi = pts.min(0), pts.max(0)
    s = LENGTH / (hi[2] - lo[2])
    S = np.diag([s, s, s, 1.0])
    S[1, 3] = -lo[1] * s           # tyres on the ground
    S[2, 3] = -(lo[2] + hi[2]) / 2 * s   # centred front to back
    S[0, 3] = -(lo[0] + hi[0]) / 2 * s

    nodes = [{"name": "nsx", "children": []}]
    def add(node, parent):
        nodes.append(node)
        nodes[parent].setdefault("children", []).append(len(nodes) - 1)
        return len(nodes) - 1

    wheel_pivot = {}
    for gname, tag in WHEELS.items():
        wi = [i for i in keep if group_of.get(i) == gname]
        wp = np.array([p for i in wi for p in corners(i)])
        c = (S @ np.r_[(wp.min(0) + wp.max(0)) / 2, 1.0])[:3]
        wheel_pivot[gname] = (add({"name": "nsx_wheel_" + tag, "translation": [float(v) for v in c]}, 0), c, tag)

    count = {}
    for i in keep:
        M = S @ W[i]
        gname = group_of.get(i)
        if gname in wheel_pivot:
            pk, c, tag = wheel_pivot[gname]
            T = np.eye(4); T[:3, 3] = c
            M = np.linalg.inv(T) @ M
            k = count.get(tag, 0); count[tag] = k + 1
            add({"name": "nsx_tyre_%s_%d" % (tag, k), "mesh": N[i]["mesh"],
                 "matrix": [float(v) for v in M.T.reshape(-1)]}, pk)
        else:
            nm = "nsx_body" if gname == "Cube.001_6" and "nsx_body" not in [n["name"] for n in nodes] else \
                "nsx_" + gname.split("_")[0].replace(".", "") + "_" + N[i]["name"].split("_")[-1]
            add({"name": nm, "mesh": N[i]["mesh"], "matrix": [float(v) for v in M.T.reshape(-1)]}, 0)

    for m in g["materials"]:
        if m.get("name") in MATS:
            m["name"] = MATS[m["name"]]
        # the windows and the roof over the seats are one dark canopy in this model, as on the real
        # car; named as glass the game made it clear and the roof vanished, so it stays nearly opaque
        if m["name"] == "nsx_canopy_tint":
            m["pbrMetallicRoughness"]["baseColorFactor"] = [0.01, 0.012, 0.015, 0.93]
            m["pbrMetallicRoughness"]["roughnessFactor"] = 0.05
    g["nodes"] = nodes
    g["scenes"] = [{"name": "nsx", "nodes": [0]}]
    g["scene"] = 0
    g.pop("animations", None)
    g["buffers"][0]["uri"] = "nsx.bin"
    for im in g.get("images", []):
        base = os.path.basename(im["uri"])
        im["uri"] = "nsx_" + base
        shutil.copy(os.path.join(SRC, "textures", base), os.path.join(os.path.dirname(OUT), "nsx_" + base))
    g["asset"]["extras"] = {"title": "Honda NSX 1990", "author": "Lexyc16", "license": "CC-BY-4.0",
                            "source": "https://sketchfab.com/3d-models/honda-nsx-1990-1cc15628a00a4739a6b6c01128927c8d"}
    shutil.copy(os.path.join(SRC, "scene.bin"), OUT + ".bin")
    json.dump(g, open(OUT + ".gltf", "w"), indent=1)
    print("wrote", OUT + ".gltf", "scale %.3f" % s, "size", np.round((hi - lo) * s, 2).tolist(),
          "wheels", {t: np.round(c, 3).tolist() for (_, c, t) in wheel_pivot.values()})


if __name__ == "__main__":
    main()
