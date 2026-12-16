#!/usr/bin/env python3
"""Turn Mahmoud's own Egyptian police car (tools/models/Egyptian_Police_Car.glb, made by him in
Blender) into unity/Assets/Game/v2/egy-police.gltf + .bin, laid out the way the game's cars are:

- the root carries no rotation (his export turns the whole car 90 degrees about Y; that turn is
  pushed down into the children), so a wheel's local X is the axle the game spins it about;
- the four wheel pivots are named egy-police_wheel_fl/fr/rl/rr (Car, RoadFollower, DriverSeat
  find them by "_wheel_"); the meshes under them get other names so they are not spun twice;
- the white paint is named ..._body_pbr so CarLook gives it the game's car paint, the windshield
  is named as glass, and the tyre materials lose the word "tire" so CarLook keeps them black.

Run from the repo root: python3 tools/convert_egy_police.py
"""
import json, math, struct, os

SRC = "tools/models/Egyptian_Police_Car.glb"
OUT = "unity/Assets/Game/v2/egy-police"

def qmul(a, b):
    ax, ay, az, aw = a; bx, by, bz, bw = b
    return [aw*bx + ax*bw + ay*bz - az*by,
            aw*by - ax*bz + ay*bw + az*bx,
            aw*bz + ax*by - ay*bx + az*bw,
            aw*bw - ax*bx - ay*by - az*bz]

def qrot(q, v):
    x, y, z, w = q
    p = [v[0], v[1], v[2], 0.0]
    r = qmul(qmul(q, p), [-x, -y, -z, w])
    return r[:3]

data = open(SRC, "rb").read()
assert data[:4] == b"glTF"
jl, = struct.unpack("<I", data[12:16])
j = json.loads(data[20:20 + jl])
o = 20 + jl
bl, = struct.unpack("<I", data[o:o + 4])
binchunk = data[o + 8:o + 8 + bl]

nodes = j["nodes"]
by = {n.get("name"): i for i, n in enumerate(nodes)}
root = by["Egyptian_Police_Sedan"]
R = nodes[root].pop("rotation", [0, 0, 0, 1])
nodes[root]["name"] = "egy-police"

wheel = {"Wheel_Front_L": "fl", "Wheel_Front_R": "fr", "Wheel_Rear_L": "rl", "Wheel_Rear_R": "rr"}
for c in nodes[root]["children"]:
    n = nodes[c]
    nm = n.get("name", "")
    if nm in wheel:
        n["translation"] = [round(v, 6) for v in qrot(R, n.get("translation", [0, 0, 0]))]
        assert "rotation" not in n
        n["name"] = "egy-police_wheel_" + wheel[nm]
        for m in n.get("children", []):
            nodes[m]["rotation"] = qmul(R, nodes[m].get("rotation", [0, 0, 0, 1]))
            nodes[m]["name"] = "egy-police_tyre_" + wheel[nm]
    else:
        if "translation" in n:
            n["translation"] = qrot(R, n["translation"])
        n["rotation"] = qmul(R, n.get("rotation", [0, 0, 0, 1]))
        if nm == "Car_Body":
            n["name"] = "egy-police_body"

rename = {"Pearl white paint": "egy-police_body_pbr", "Windshield": "Windshield glass",
          "Tire rubber": "Rubber", "Tire grooves": "Rubber grooves"}
for m in j["materials"]:
    if m.get("name") in rename:
        m["name"] = rename[m["name"]]

j["buffers"] = [{"byteLength": len(binchunk), "uri": os.path.basename(OUT) + ".bin"}]
j["asset"]["extras"] = {"author": "Mahmoud Saeid", "source": SRC}
open(OUT + ".bin", "wb").write(binchunk)
json.dump(j, open(OUT + ".gltf", "w"), indent=1, ensure_ascii=False)
print("wrote", OUT + ".gltf", len(binchunk), "bytes of buffer")
