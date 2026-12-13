# Bake the body's albedo: soft ambient occlusion and the panel gaps (doors, hood, trunk, bumpers,
# fuel flap) into one white texture that the game's CarPaint shader tints with the paint colour.
# CarPaint treats texels brighter than ~0.72 as paint and darker than ~0.42 as satin trim, so the
# panels stay >= 0.82 and the gaps go dark.
# Usage: python bake_body.py -- <raw.blend> <out.blend> <prefix> [size]
import bpy, sys, os, math
import numpy as np

a = sys.argv[sys.argv.index("--") + 1:]
bpy.ops.wm.open_mainfile(filepath=os.path.abspath(a[0]))
OUTB = os.path.abspath(a[1]); P = a[2]; S = int(a[3]) if len(a) > 3 else 2048
LINES = __import__("json").loads(os.environ.get("PANEL_LINES", "{}"))

scn = bpy.context.scene
scn.render.engine = 'CYCLES'
scn.cycles.device = 'CPU'
scn.cycles.samples = 48
body = bpy.data.objects[P + "_body"]

def new_img(name, flt):
    im = bpy.data.images.new(name, S, S, alpha=False, float_buffer=flt)
    im.generated_color = (0, 0, 0, 1)
    return im

# lamps and the taxi sign keep their own small UVs (a spot in the lights atlas, the sign's picture),
# so they bake into a throwaway image instead of on top of the body's atlas
SCRATCH = bpy.data.images.new("__scratch", 64, 64, alpha=False)
def own_uvs(m): return ("lights_glow" in m.name) or ("sign_glow" in m.name)
def set_targets(img):
    for m in body.data.materials:
        nt = m.node_tree
        n = nt.nodes.get("__bake") or nt.nodes.new("ShaderNodeTexImage")
        n.name = "__bake"; n.image = SCRATCH if own_uvs(m) else img
        nt.nodes.active = n

bpy.ops.object.select_all(action='DESELECT')
body.select_set(True); bpy.context.view_layer.objects.active = body

# 1) world position of every texel (emission of Geometry > Position)
pos = new_img("pos", True)
saved = {}
for m in body.data.materials:
    nt = m.node_tree
    out = next(n for n in nt.nodes if n.type == 'OUTPUT_MATERIAL')
    saved[m.name] = [l.from_socket for l in out.inputs["Surface"].links]
    g = nt.nodes.new("ShaderNodeNewGeometry"); g.name = "__geo"
    e = nt.nodes.new("ShaderNodeEmission"); e.name = "__emit"
    nt.links.new(g.outputs["Position"], e.inputs["Color"])
    nt.links.new(e.outputs["Emission"], out.inputs["Surface"])
set_targets(pos)
scn.render.bake.margin = 8
bpy.ops.object.bake(type='EMIT', margin=8)
P3 = np.array(pos.pixels[:], dtype=np.float32).reshape(S, S, 4)[:, :, :3]
for m in body.data.materials:
    nt = m.node_tree
    out = next(n for n in nt.nodes if n.type == 'OUTPUT_MATERIAL')
    for nm in ("__geo", "__emit"):
        nt.nodes.remove(nt.nodes[nm])
    for s in saved[m.name]: nt.links.new(s, out.inputs["Surface"])

# 2) ambient occlusion (wheels and cabin are in the scene, so the arches darken too)
ao = new_img("ao", True)
set_targets(ao)
if scn.world is None: scn.world = bpy.data.worlds.new("w")
scn.world.light_settings.distance = 0.6
bpy.ops.object.bake(type='AO', margin=8)
AO = np.array(ao.pixels[:], dtype=np.float32).reshape(S, S, 4)[:, :, 0]

# 3) panel gaps, in the game frame: gx = x, gy = z, gz = -y
gx, gy, gz = P3[:, :, 0], P3[:, :, 2], -P3[:, :, 1]
d = np.full((S, S), 9.0, dtype=np.float32)
def seg(mask, dist):
    global d
    d = np.where(mask, np.minimum(d, dist), d)
for L in LINES.get("side_z", []):          # vertical cuts on the flanks: [gz, gy0, gy1]
    c, y0, y1 = L
    seg((np.abs(gx) > LINES.get("side_x", 0.78)) & (gy > y0) & (gy < y1), np.abs(gz - c))
for L in LINES.get("top_x", []):           # lengthwise cuts on top: [|gx|, gz0, gz1, gy_min]
    c, z0, z1, ymin = L
    seg((gz > z0) & (gz < z1) & (gy > ymin), np.abs(np.abs(gx) - c))
for L in LINES.get("cross_z", []):         # cuts across the car: [gz, |gx|max, gy_min]
    c, xmax, ymin = L
    seg((np.abs(gx) < xmax) & (gy > ymin), np.abs(gz - c))
for L in LINES.get("face_y", []):          # horizontal cuts on the nose / tail face: [gy, |gx|max, gz_sign, gz_min_abs]
    c, xmax, sgn, zmin = L
    seg((np.abs(gx) < xmax) & (gz * sgn > zmin), np.abs(gy - c))
for L in LINES.get("flap", []):            # fuel flap ring: [gx_sign, gz, gy, r]
    sg, cz, cy, r = L
    seg((gx * sg > 0.7), np.abs(np.hypot(gz - cz, gy - cy) - r))
valid = np.abs(P3).sum(axis=2) > 1e-6
gap = np.clip((d - 0.0035) / 0.004, 0.0, 1.0)          # 3.5 mm dark core, 4 mm soft edge
shade = 0.82 + 0.18 * np.clip(AO, 0, 1)
alb = np.where(valid, shade * (0.2 + 0.8 * gap), 1.0)
col = np.ones((S, S, 3), dtype=np.float32)
# 4) livery: bands along the flanks, solid or checkered, painted in their own colour. Dark colours
#    stay as painted in the game (CarPaint tints only light texels with the paint colour).
for Bd in LINES.get("bands", []):        # {"y":[y0,y1], "z":[z0,z1], "xmin":x, "rgb":[r,g,b], "checker":size}
    y0, y1 = Bd["y"]; z0, z1 = Bd.get("z", [-9, 9])
    m = valid & (np.abs(gx) > Bd["xmin"]) & (gy > y0) & (gy < y1) & (gz > z0) & (gz < z1)
    c = Bd.get("checker", 0)
    if c:
        m &= ((np.floor(gz / c) + np.floor((gy - y0) / c)) % 2) == 0
    col[m] = Bd["rgb"]
for Tx in LINES.get("texts", []):        # {"img":png mask, "y":[y0,y1], "z":[z0,z1], "xmin":x, "rgb":[r,g,b]}
    ti = bpy.data.images.load(Tx["img"])
    tw, th = ti.size
    T_ = np.array(ti.pixels[:], dtype=np.float32).reshape(th, tw, ti.channels)[:, :, 0]
    y0, y1 = Tx["y"]; z0, z1 = Tx["z"]
    m = valid & (np.abs(gx) > Tx["xmin"]) & (gy > y0) & (gy < y1) & (gz > z0) & (gz < z1)
    # seen from the right (+x) the car's nose is on the left of the picture; from the left, on the right
    u = np.where(gx > 0, (z1 - gz) / (z1 - z0), (gz - z0) / (z1 - z0))
    v = (gy - y0) / (y1 - y0)
    ui = np.clip((u * (tw - 1)).astype(int), 0, tw - 1); vi = np.clip((v * (th - 1)).astype(int), 0, th - 1)
    a = np.where(m, T_[vi, ui], 0.0)[:, :, None]
    col = col * (1 - a) + np.array(Tx["rgb"], dtype=np.float32) * a
    bpy.data.images.remove(ti)
rgba = np.dstack([alb[:, :, None] * col, np.ones_like(alb)]).astype(np.float32)

img = bpy.data.images.new(P + "_body_pbr_albedo", S, S, alpha=False)
img.pixels.foreach_set(rgba.ravel())
img.filepath_raw = os.path.join(os.path.dirname(OUTB), P + "_body_pbr_albedo.jpg")
img.file_format = 'JPEG'
scn.render.image_settings.quality = 92
img.save(); img.pack()

# 5) wire it into the paint material and drop the bake helpers
for m in body.data.materials:
    nt = m.node_tree
    n = nt.nodes.get("__bake")
    if n: nt.nodes.remove(n)
mb = next(m for m in body.data.materials if "body_pbr" in m.name)
nt = mb.node_tree
tx = nt.nodes.new("ShaderNodeTexImage"); tx.image = img
bsdf = nt.nodes["Principled BSDF"]
bsdf.inputs["Base Color"].default_value = (1, 1, 1, 1)
nt.links.new(tx.outputs["Color"], bsdf.inputs["Base Color"])
for im in (pos, ao, SCRATCH): bpy.data.images.remove(im)
bpy.ops.wm.save_as_mainfile(filepath=OUTB)
print("BAKED", OUTB, "gap texels", int((gap < 0.5).sum()), "valid", int(valid.sum()))
