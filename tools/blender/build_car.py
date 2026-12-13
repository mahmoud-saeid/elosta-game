# Modern cars for El Osta (GTA مصري), built entirely by script in Blender 5.
# Usage: python build_car.py -- <outdir> <kind>      kinds: see cars.py
# Each kind is a base body (a cage of stations, see cars.py) stretched so that its wheels land exactly
# where the old Grab3D car of that kind had them; node and material naming follow the game's rules.
# Game frame: +Z forward, +Y up, y=0 at the tyre bottom. Blender frame: B(gx,gy,gz) = (gx, -gz, gy);
# the glTF exporter (Y-up) turns that back into the game frame.
import bpy, bmesh, math, os, sys
from mathutils import Vector
from mathutils.bvhtree import BVHTree

_a = sys.argv[sys.argv.index("--") + 1:]
OUT = os.path.abspath(_a[0]); os.makedirs(OUT, exist_ok=True)
KIND = _a[1] if len(_a) > 1 else "sedan"
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import cars
K = cars.KINDS[KIND]; BASE = cars.BASES[K["base"]]
P = "modern-" + KIND

# the base body is drawn at its own size; Z stretches it piecewise so the base's ends and wheel
# centres land on the target's, X scales the width with the track
_zs = [BASE["zback"], BASE["zr"], BASE["zf"], BASE["zfront"]]
_zt = [K["zback"], K["zr"], K["zf"], K["zfront"]]
XS = K["xw"] / BASE["xw"]
def Z(gz):
    if gz <= _zs[0]: return _zt[0] + (gz - _zs[0])
    if gz >= _zs[3]: return _zt[3] + (gz - _zs[3])
    for i in range(3):
        if gz <= _zs[i + 1]:
            t = (gz - _zs[i]) / (_zs[i + 1] - _zs[i])
            return _zt[i] + t * (_zt[i + 1] - _zt[i])
def B(gx, gy, gz):
    return Vector((gx * XS, -Z(gz), gy))
def T(gx, gy, gz):            # already in the target car's frame
    return Vector((gx, -gz, gy))

# ---------------------------------------------------------------- scene
bpy.ops.wm.read_factory_settings(use_empty=True)
scn = bpy.context.scene

# ---------------------------------------------------------------- materials
def mat(name, color, rough, metal, alpha=1.0):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    bs = m.node_tree.nodes["Principled BSDF"]
    bs.inputs["Base Color"].default_value = (*color, 1)
    bs.inputs["Roughness"].default_value = rough
    bs.inputs["Metallic"].default_value = metal
    if alpha < 1.0:
        bs.inputs["Alpha"].default_value = alpha
        m.blend_method = 'BLEND' if hasattr(m, "blend_method") else None
    return m

M_BODY = mat(P + "_body_pbr", (1, 1, 1), 0.28, 0.25)
M_GLASS = mat(P + "_window_glass_x", (0.03, 0.04, 0.05), 0.03, 0.0, alpha=0.72)
M_BLACK = mat(P + "_trim_black_x", (0.025, 0.025, 0.028), 0.55, 0.0)
M_LIGHT = mat(P + "_lights_glow_x", (1, 1, 1), 0.08, 0.0)
M_TIRE = mat(P + "_tire_x", (0.035, 0.035, 0.037), 0.85, 0.0)
M_RIM = mat(P + "_rim_alloy_x", (0.80, 0.81, 0.83), 0.32, 0.45)   # half metal: full metal turns black in the game, which has little to reflect
MATS = [M_BODY, M_GLASS, M_BLACK, M_LIGHT, M_TIRE, M_RIM]
BODY, GLASS, BLACK, LIGHT, TIRE, RIM = range(6)

# lights atlas, four columns: head (cool white), tail (red), police blue, amber
HEAD_U, TAIL_U, BLUE_U, AMBER_U = 0.125, 0.375, 0.625, 0.875
_cols = [[0.97, 0.98, 1.0, 1.0], [0.92, 0.04, 0.03, 1.0], [0.05, 0.25, 1.0, 1.0], [1.0, 0.62, 0.08, 1.0]]
img = bpy.data.images.new(P + "_lights", 64, 16, alpha=False)
px = []
for yy in range(16):
    for xx in range(64):
        px += _cols[xx // 16]
img.pixels = px
img.filepath_raw = os.path.join(OUT, P + "_lights.png"); img.file_format = 'PNG'; img.save(); img.pack()
nt = M_LIGHT.node_tree
tx = nt.nodes.new("ShaderNodeTexImage"); tx.image = img; tx.interpolation = 'Closest'
nt.links.new(tx.outputs["Color"], nt.nodes["Principled BSDF"].inputs["Base Color"])
nt.links.new(tx.outputs["Color"], nt.nodes["Principled BSDF"].inputs["Emission Color"])
nt.nodes["Principled BSDF"].inputs["Emission Strength"].default_value = 1.2

# tyre: a flat dark rubber map. The game swaps the tyre material for its own and keeps only the
# texture (tinted 0.55), so the rubber colour has to live in a texture, not in the colour factor.
timg = bpy.data.images.new(P + "_tire_x_albedo", 16, 16, alpha=False)
timg.pixels = [0.075, 0.075, 0.08, 1.0] * 256
timg.filepath_raw = os.path.join(OUT, P + "_tire_x_albedo.png"); timg.file_format = 'PNG'; timg.save(); timg.pack()
tnt = M_TIRE.node_tree
ttx = tnt.nodes.new("ShaderNodeTexImage"); ttx.image = timg
tnt.links.new(ttx.outputs["Color"], tnt.nodes["Principled BSDF"].inputs["Base Color"])

# ---------------------------------------------------------------- body cage
# half ring points 0..8: 0 bottom centre, 1 underside edge, 2 rocker, 3 side max, 4 shoulder,
# 5 glass bottom / belt, 6 roof edge (glass top), 7 roof rail inner, 8 roof centre
def lower(yb, hw):
    return [(0.0, yb), (hw - 0.13, yb), (hw - 0.01, yb + 0.12), (hw + 0.004, yb + 0.33)]

ST = BASE["stations"]
NI = len(ST) - 1

def seg_mat(i, s):
    if s == 0: return BLACK                         # underside
    r0, r1 = BASE["rocker"]
    if s == 1 and r0 <= i <= r1: return BLACK        # rocker cladding between the bumpers
    return {"glass": GLASS, "black": BLACK}.get(BASE["seg"].get((i, s)), BODY)

bm = bmesh.new()
rings = []
for si, (z, yb, hw, up) in enumerate(ST):
    if BASE["belt_drop"][0] <= si <= BASE["belt_drop"][1]:
        up = [(x, y - 0.035) if k < 2 else (x, y) for k, (x, y) in enumerate(up)]
    half = lower(yb, hw) + up
    ring = [bm.verts.new(B(*half[0], z))]
    ring += [bm.verts.new(B(x, y, z)) for (x, y) in half[1:8]]
    ring.append(bm.verts.new(B(*half[8], z)))
    ring += [bm.verts.new(B(-x, y, z)) for (x, y) in reversed(half[1:8])]
    rings.append(ring)
crease_pairs = {}
for i in range(NI):
    a, b = rings[i], rings[i + 1]
    for j in range(16):
        s = j if j < 8 else 15 - j
        f = bm.faces.new((a[j], a[(j + 1) % 16], b[(j + 1) % 16], b[j]))
        f.material_index = seg_mat(i, s)
f0 = bm.faces.new(rings[0]); f0.material_index = BODY
f1 = bm.faces.new(list(reversed(rings[-1]))); f1.material_index = BODY
bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
bm.edges.ensure_lookup_table()

# creases: the shoulder line, the belt, the roof edge, and every edge between two materials
cr = bm.edges.layers.float.new("crease_edge")
def ring_idx(v):
    for k, r in enumerate(rings):
        if v in r: return k, r.index(v)
    return None
for e in bm.edges:
    a, b = ring_idx(e.verts[0]), ring_idx(e.verts[1])
    c = 0.0
    if a[0] != b[0] and a[1] == b[1]:                  # longitudinal edge
        j = a[1]; s = j if j <= 8 else 16 - j
        if s == 4: c = 0.75
        if s == 2 and BASE["rocker_crease"][0] <= min(a[0], b[0]) <= BASE["rocker_crease"][1]: c = 0.45
        if s == 6 and BASE["roof_crease"][0] <= min(a[0], b[0]) <= BASE["roof_crease"][1]: c = 0.55
    if a[0] == b[0] and a[0] == 0: c = max(c, 0.55)
    if a[0] == b[0] and a[0] == NI: c = max(c, 0.35)
    if a[0] == b[0] and a[0] in BASE["lips"]:
        s1 = min(a[1] if a[1] <= 8 else 16 - a[1], b[1] if b[1] <= 8 else 16 - b[1])
        if s1 >= 4: c = max(c, 0.6)
    mats = {f.material_index for f in e.link_faces}
    if len(mats) > 1: c = max(c, 0.85)
    e[cr] = c

me = bpy.data.meshes.new(P + "_body")
bm.to_mesh(me); bm.free()
for m in MATS: me.materials.append(m)
body = bpy.data.objects.new(P + "_body", me)
scn.collection.objects.link(body)
sub = body.modifiers.new("sub", 'SUBSURF'); sub.levels = 2; sub.render_levels = 2; sub.use_creases = True
bpy.context.view_layer.objects.active = body
bpy.ops.object.modifier_apply(modifier="sub")

# ---------------------------------------------------------------- wheel arches
# (the FLOAT solver: EXACT and MANIFOLD leave the rear arches uncut on this body)
WR, YW, XW = K["r"], K["r"], K["xw"]
for (zc, sx) in K["wheels"]:
    for sx2 in ((1, -1) if sx is None else (sx,)):
        cut_me = bpy.data.meshes.new("cut"); cbm = bmesh.new()
        ra = WR + 0.075
        r = bmesh.ops.create_cone(cbm, cap_ends=True, segments=48, radius1=ra, radius2=ra, depth=0.9)
        for v in r["verts"]:
            co = v.co.copy()
            v.co = T(co.z + sx2 * (XW + 0.23), YW + co.y, zc + co.x)
        bmesh.ops.recalc_face_normals(cbm, faces=cbm.faces[:])
        cbm.to_mesh(cut_me); cbm.free()
        cut_me.materials.append(M_BLACK)
        cut = bpy.data.objects.new("cut", cut_me); scn.collection.objects.link(cut)
        bo = body.modifiers.new("arch", 'BOOLEAN'); bo.operation = 'DIFFERENCE'; bo.object = cut; bo.solver = 'FLOAT'
        bo.material_mode = 'TRANSFER'
        bpy.context.view_layer.objects.active = body
        bpy.ops.object.modifier_apply(modifier="arch")
        bpy.data.objects.remove(cut)

# ---------------------------------------------------------------- decals: lamps, grille, chrome
dg = bpy.context.evaluated_depsgraph_get()
bvh = BVHTree.FromObject(body, dg)

def decal(name, outline, axis, sign, material, u=None, off=0.004, cuts=3):
    """outline: 2D points in the projection plane. axis 'z': (x,y) seen from front(+1)/rear(-1);
    axis 'x': (z,y) seen from the right(+1)/left(-1). Projected onto the body along the axis."""
    dbm = bmesh.new()
    vs = []
    for p in outline:
        if axis == 'z': vs.append(dbm.verts.new(B(p[0], p[1], sign * 4.0)))
        else: vs.append(dbm.verts.new(B(sign * 4.0, p[1], p[0])))
    dbm.faces.new(vs)
    bmesh.ops.triangulate(dbm, faces=dbm.faces[:], ngon_method='BEAUTY')
    bmesh.ops.subdivide_edges(dbm, edges=dbm.edges[:], cuts=cuts, use_grid_fill=True)
    bmesh.ops.triangulate(dbm, faces=dbm.faces[:])
    d = (T(0, 0, -sign) if axis == 'z' else T(-sign, 0, 0)).normalized()
    for v in dbm.verts:
        hit = bvh.ray_cast(v.co, d)
        if hit[0] is None:
            loc = bvh.find_nearest(v.co + d * 3.9)[0]
            v.co = loc - d * off
        else:
            v.co = hit[0] - d * off
    for f in dbm.faces: f.material_index = 0
    dbm.normal_update()
    for f in dbm.faces:
        if f.normal.dot(d) > 0: f.normal_flip()
    m2 = bpy.data.meshes.new(name); dbm.to_mesh(m2); dbm.free()
    m2.materials.append(material)
    if u is not None:
        uvl = m2.uv_layers.new(name="UVMap")
        for lp in uvl.data: lp.uv = (u, 0.5)
    o = bpy.data.objects.new(name, m2); scn.collection.objects.link(o)
    return o

def mirror_x(pts): return [(-x, y) for (x, y) in reversed(pts)]

decals = []
head = BASE["head"]
tail = BASE["tail"]
for s in (1, -1):
    hp = head if s == 1 else mirror_x(head)
    tp = tail if s == 1 else mirror_x(tail)
    def grow(pts, k):
        cx = sum(p[0] for p in pts) / len(pts); cy = sum(p[1] for p in pts) / len(pts)
        return [(cx + (x - cx) * k[0], cy + (y - cy) * k[1]) for x, y in pts]
    decals.append(decal("hlh", grow(hp, (1.06, 1.55)), 'z', 1, M_BLACK, off=0.003))
    decals.append(decal("hl", hp, 'z', 1, M_LIGHT, u=HEAD_U, off=0.006))
    decals.append(decal("tlh", grow(tp, (1.05, 1.35)), 'z', -1, M_BLACK, off=0.003))
    decals.append(decal("tl", tp, 'z', -1, M_LIGHT, u=TAIL_U, off=0.006))
    # flush door handles, chrome
    hy = BASE["handle_y"]
    for z0, z1 in K.get("handles", BASE["handles"]):
        decals.append(decal("dh", [(z0, hy + 0.012), (z1, hy + 0.012), (z1, hy - 0.011), (z0, hy - 0.011)], 'x', s, M_RIM, cuts=1, off=0.003))
for nm, pts, sign, mname, u, off, cuts in BASE["face_decals"]:
    decals.append(decal(nm, pts, 'z', sign, {"black": M_BLACK, "rim": M_RIM, "light": M_LIGHT, "glass": M_GLASS}[mname],
                        u={"tail": TAIL_U, "head": HEAD_U, None: None}[u], off=off, cuts=cuts))

# side mirrors: a rounded shell on a black foot, one each side (symmetric on purpose)
def mirror_obj(s):
    mbm = bmesh.new()
    bmesh.ops.create_cube(mbm, size=1.0)
    for v in mbm.verts:
        x, y, z = v.co
        mx, my, mz = BASE["mirror"]
        gx = s * (mx + x * 0.17 + (0.02 if x > 0 else 0))
        gy = my + y * 0.10
        gz = mz + z * 0.17 - 0.03 * (y + 0.5)
        v.co = B(gx, gy, gz)
    bmesh.ops.recalc_face_normals(mbm, faces=mbm.faces[:])
    m3 = bpy.data.meshes.new("mir"); mbm.to_mesh(m3); mbm.free()
    m3.materials.append(M_BODY)
    o = bpy.data.objects.new("mir", m3); scn.collection.objects.link(o)
    sm = o.modifiers.new("s", 'SUBSURF'); sm.levels = 2
    bpy.context.view_layer.objects.active = o; bpy.ops.object.modifier_apply(modifier="s")
    fb = bmesh.new()
    bmesh.ops.create_cube(fb, size=1.0)
    for v in fb.verts:
        x, y, z = v.co
        v.co = B(s * (mx - 0.065 + x * 0.10), my - 0.055 + y * 0.05, mz + 0.02 + z * 0.08)
    bmesh.ops.recalc_face_normals(fb, faces=fb.faces[:])
    m4 = bpy.data.meshes.new("foot"); fb.to_mesh(m4); fb.free(); m4.materials.append(M_BLACK)
    o2 = bpy.data.objects.new("foot", m4); scn.collection.objects.link(o2)
    return [o, o2]
if BASE.get("mirror"): decals += mirror_obj(1) + mirror_obj(-1)

body.data.uv_layers.new(name="UVMap")
for o in decals:
    if not o.data.uv_layers: o.data.uv_layers.new(name="UVMap")
# join decals and mirrors into the body (one mesh, material slots shared)
bpy.ops.object.select_all(action='DESELECT')
for o in decals: o.select_set(True)
body.select_set(True); bpy.context.view_layer.objects.active = body
bpy.ops.object.join()

# ---------------------------------------------------------------- cabin: a dark tub so the glass shows an interior
cbm = bmesh.new()
def box(c, s):
    r = bmesh.ops.create_cube(cbm, size=1.0)
    for v in r["verts"]:
        v.co = B(c[0] + v.co.x * s[0], c[1] + v.co.z * s[1], c[2] + v.co.y * s[2])
    return r
# tub: a tapered box that fits inside the glasshouse, faces turned inward; dash, two seats, a bench
def tapered(yb, yt, hb, ht, z0, z1):
    vs = [cbm.verts.new(B(sx * (hb if y == yb else ht), y, z)) for z in (z0, z1) for y in (yb, yt) for sx in (-1, 1)]
    q = [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)]
    return [cbm.faces.new([vs[i] for i in f]) for f in q]
if BASE.get("tub"):
    tub_rings = []
    for si in range(BASE["tub"][0], BASE["tub"][1] + 1):
        z, yb, hw, up = ST[si]
        pts = [(0.80, 0.30), (0.84, 0.75)] + [(x * 0.90, y - 0.045) for (x, y) in up[1:4]] + [(0.0, up[4][1] - 0.05)]
        ring = [cbm.verts.new(B(x, y, z)) for (x, y) in pts[:-1]] + [cbm.verts.new(B(*pts[-1], z))]
        ring += [cbm.verts.new(B(-x, y, z)) for (x, y) in reversed(pts[:-1])]
        tub_rings.append(ring)
    tub = []
    for i in range(len(tub_rings) - 1):
        a_, b_ = tub_rings[i], tub_rings[i + 1]
        for j in range(len(a_) - 1):
            tub.append(cbm.faces.new((a_[j], a_[j + 1], b_[j + 1], b_[j])))
        tub.append(cbm.faces.new((a_[-1], a_[0], b_[0], b_[-1])))
    tub.append(cbm.faces.new(tub_rings[0])); tub.append(cbm.faces.new(list(reversed(tub_rings[-1]))))
    bmesh.ops.recalc_face_normals(cbm, faces=tub)
    bmesh.ops.reverse_faces(cbm, faces=tub)
    others = []
    dz0, dz1 = BASE["dash"]
    others += tapered(0.75, 1.02, 0.80, 0.74, dz0, dz1)
    for sx in (0.38, -0.38):
        r = bmesh.ops.create_cube(cbm, size=1.0)
        for v in r["verts"]: v.co = B(sx + v.co.x * 0.50, 0.58 + v.co.z * 0.14, BASE["seat"] + v.co.y * 0.52)
        others += [f for f in cbm.faces if f not in tub and f not in others]
        r = bmesh.ops.create_cube(cbm, size=1.0)
        for v in r["verts"]: v.co = B(sx + v.co.x * 0.48, 0.92 + v.co.z * 0.62, BASE["seat"] - 0.27 + v.co.y * 0.12)
        others += [f for f in cbm.faces if f not in tub and f not in others]
    r = bmesh.ops.create_cube(cbm, size=1.0)
    for v in r["verts"]: v.co = B(v.co.x * 1.40, 0.90 + v.co.z * 0.58, BASE["bench"] + v.co.y * 0.14)
    others = [f for f in cbm.faces if f not in tub]
else:
    # open cabins (the tuk-tuk): only seats, given as boxes
    for c_, s_ in BASE["seat_boxes"]: box(c_, s_)
    others = list(cbm.faces)
bmesh.ops.recalc_face_normals(cbm, faces=others)
cme = bpy.data.meshes.new(P + "_cabin"); cbm.to_mesh(cme); cbm.free(); cme.materials.append(M_BLACK)
cabin = bpy.data.objects.new(P + "_cabin", cme); scn.collection.objects.link(cabin)

# ---------------------------------------------------------------- wheels
def wheel(name, sx, gz):
    wbm = bmesh.new()
    # tyre: lathe of a cross-section around the X axis, outward side = sign sx
    kk = K["r"] / 0.33
    R, Ri, W = 0.33, 0.218, 0.215
    prof = [  # (radius, axial from centre)
        (Ri, -W / 2 + 0.01), (0.262, -W / 2 - 0.004), (0.305, -W / 2 + 0.004), (0.324, -W / 2 + 0.024),
        (R, -W / 2 + 0.05), (R, 0.0),
        (R, W / 2 - 0.05), (0.324, W / 2 - 0.024), (0.305, W / 2 - 0.004), (0.262, W / 2 + 0.004), (Ri, W / 2 - 0.01)]
    N = 36
    def lathe(profile, n, closed_tube=False):
        grid = []
        for k in range(n):
            a = 2 * math.pi * k / n
            grid.append([wbm.verts.new((ax * kk, r * kk * math.cos(a), r * kk * math.sin(a))) for (r, ax) in profile])
        fs = []
        for k in range(n):
            g0, g1 = grid[k], grid[(k + 1) % n]
            for i in range(len(profile) - 1):
                fs.append(wbm.faces.new((g0[i], g0[i + 1], g1[i + 1], g1[i])))
        return fs
    for f in lathe(prof, N): f.material_index = 0
    # rim: lip, a dished face of 10 split spokes, hub; barrel and brake disc dark
    rimprof = [(0.20, 0.098), (0.218, 0.097), (0.221, 0.088), (0.214, 0.080), (0.205, 0.060)]
    for f in lathe(rimprof, N): f.material_index = 1
    barrel = [(0.205, 0.060), (0.200, -0.095)]
    for f in lathe(barrel, N): f.material_index = 2
    disc = wbm.verts.new((-0.02 * kk, 0, 0))
    ring = [wbm.verts.new((-0.02 * kk, 0.200 * kk * math.cos(2 * math.pi * k / N), 0.200 * kk * math.sin(2 * math.pi * k / N))) for k in range(N)]
    for k in range(N):
        f = wbm.faces.new((disc, ring[(k + 1) % N], ring[k])); f.material_index = 2
    hub = [(0.0, 0.092), (0.045, 0.090), (0.062, 0.078), (0.066, 0.05)]
    for f in lathe(hub, 18): f.material_index = 1
    for k in range(5):
        for off in (-0.13, 0.13):
            a = 2 * math.pi * k / 5 + off
            # a spoke from the hub out to the lip, dished inward toward the hub
            r0, r1, w0, w1 = 0.058, 0.205, 0.022, 0.030
            pts = []
            for (r, w, x) in ((r0, w0, 0.080), (r1, w1, 0.064)):
                for side in (-1, 1):
                    aa = a + side * math.atan2(w / 2, r)
                    for dx in (0.0, -0.018):
                        pts.append(wbm.verts.new(((x + dx) * kk, r * kk * math.cos(aa), r * kk * math.sin(aa))))
            # pts: [r0 s- top, r0 s- back, r0 s+ top, r0 s+ back, r1 s- top, r1 s- back, r1 s+ top, r1 s+ back]
            q = [(0, 2, 6, 4), (1, 5, 7, 3), (0, 4, 5, 1), (2, 3, 7, 6)]
            for qq in q:
                f = wbm.faces.new([pts[i] for i in qq]); f.material_index = 1
    bmesh.ops.recalc_face_normals(wbm, faces=wbm.faces)
    # put the face of the wheel on the outside of the car
    if sx < 0:
        for v in wbm.verts: v.co.x = -v.co.x
        for f in wbm.faces: f.normal_flip()
    # local frame: game x -> blender x, game y -> blender z, game z -> blender -y (already: lathe uses (x, y, z) as (axle, cos, sin))
    wm = bpy.data.meshes.new(name); wbm.to_mesh(wm); wbm.free()
    for m in (M_TIRE, M_RIM, M_BLACK): wm.materials.append(m)
    for p in wm.polygons: p.use_smooth = True
    wm.uv_layers.new(name="UVMap")
    o = bpy.data.objects.new(name, wm); scn.collection.objects.link(o)
    o.location = T(sx * XW, YW, gz)
    return o

wheels = []
for nm, (zc, sx) in zip(K["wheel_names"], K["wheels"]):
    for sx2, suf in (((1, "l"), (-1, "r")) if sx is None else ((sx, ""),)):
        wheels.append(wheel(P + "_wheel_" + nm + suf, sx2, zc))

# ---------------------------------------------------------------- roof extras: taxi sign, police light bar
def rbox(ebm, c, s, mi, u=None, bev=0.012):
    """a box with softened edges, centre c and size s in the base frame, material slot mi"""
    prev = set(ebm.faces)
    r = bmesh.ops.create_cube(ebm, size=1.0)
    vs = r["verts"]
    for v in vs:
        v.co = B(c[0] + v.co.x * s[0], c[1] + v.co.z * s[1], c[2] + v.co.y * s[2])
    fs = list({f for v in vs for f in v.link_faces})
    bmesh.ops.bevel(ebm, geom=list({e for f in fs for e in f.edges}), offset=bev, segments=2, affect='EDGES')
    fs = [f for f in ebm.faces if f not in prev]      # (bmesh operators clear tags, so go by what is new)
    for f in fs: f.material_index = mi
    return fs

def roof_y(gz):
    """height of the roof's centre line at base z"""
    zs = [st[0] for st in ST]
    for i in range(len(ST) - 1):
        if zs[i + 1] <= gz <= zs[i]:
            t = (gz - zs[i]) / (zs[i + 1] - zs[i])
            return ST[i][3][4][1] * (1 - t) + ST[i + 1][3][4][1] * t
    return ST[0][3][4][1]

extra_objs = []
sign_mat = None
for ex in K.get("extras", []):
    ebm = bmesh.new()
    uvs = {}
    if ex == "taxi":
        zc = BASE["seat"] - 0.20; y0 = roof_y(zc) - 0.025
        rbox(ebm, (0, y0 + 0.03, zc), (0.66, 0.06, 0.20), BLACK)
        sign = rbox(ebm, (0, y0 + 0.155, zc), (0.58, 0.19, 0.15), 6, bev=0.02)   # slot 6: the sign's own material
        uvs["sign"] = sign
    if ex == "police":
        zc = BASE["seat"] - 0.20; y0 = roof_y(zc) - 0.025
        rbox(ebm, (0, y0 + 0.03, zc), (1.10, 0.06, 0.26), BLACK)
        for sx, u in ((-0.27, BLUE_U), (0.27, TAIL_U)):
            fs = rbox(ebm, (sx, y0 + 0.10, zc), (0.50, 0.085, 0.21), LIGHT, bev=0.02)
            uvs[u] = fs
        rbox(ebm, (0, y0 + 0.10, zc), (0.04, 0.085, 0.21), BLACK, bev=0.008)
    if ex == "tuktuk":
        # canopy on four posts, a back wall with a small window, a raked windscreen, handlebar, fork
        rbox(ebm, (0, 1.895, -0.36), (1.44, 0.07, 1.96), BODY, bev=0.03)
        for sx in (1, -1):
            rbox(ebm, (sx * 0.70, 1.80, -0.36), (0.035, 0.15, 1.96), BODY, bev=0.012)
            rbox(ebm, (sx * 0.43, 1.50, 0.55), (0.05, 0.76, 0.05), BLACK, bev=0.01)
            rbox(ebm, (sx * 0.68, 1.33, -0.45), (0.04, 1.08, 0.04), BLACK, bev=0.01)
            rbox(ebm, (sx * 0.11, 0.55, 1.03), (0.035, 0.52, 0.05), BLACK, bev=0.008)
        rbox(ebm, (0, 1.33, -1.33), (1.38, 1.10, 0.045), BODY, bev=0.015)
        rbox(ebm, (0, 1.52, -1.358), (0.78, 0.30, 0.012), GLASS, bev=0.004)
        rbox(ebm, (0, 1.50, 0.56), (0.82, 0.74, 0.025), GLASS, bev=0.006)
        rbox(ebm, (0, 0.62, 1.03), (0.24, 0.035, 0.46), BODY, bev=0.012)          # mudguard over the front wheel
        rbox(ebm, (0, 1.02, -0.12), (0.64, 0.035, 0.035), BLACK, bev=0.008)       # handlebar
        rbox(ebm, (0, 0.95, -0.02), (0.05, 0.16, 0.20), BLACK, bev=0.008)         # its column
    me_ = bpy.data.meshes.new(P + "_" + ex)
    uvl = ebm.loops.layers.uv.new("UVMap")
    bmesh.ops.recalc_face_normals(ebm, faces=ebm.faces[:])   # B() mirrors z, which turns the boxes inside out
    ebm.normal_update()
    for key, fs in uvs.items():
        for f in fs:
            if key == "sign":
                # the sign's picture on its front and back faces, plain light colour elsewhere
                n = f.normal
                for lp in f.loops:
                    co = lp.vert.co
                    if abs(n.y) > 0.7:   # Blender -y is game +z (front)
                        lo, hi = Vector((-0.29 * XS, 0, 0)), Vector((0.29 * XS, 0, 0))
                        u_ = (co.x - lo.x) / (hi.x - lo.x)
                        if n.y < 0: u_ = 1 - u_   # read the right way round from in front and from behind
                        lp[uvl].uv = (u_, (co.z - (y0 + 0.06)) / 0.19)
                    else:
                        lp[uvl].uv = (0.5, 0.97)
            else:
                for lp in f.loops: lp[uvl].uv = (key, 0.5)
    ebm.to_mesh(me_); ebm.free()
    for m_ in MATS: me_.materials.append(m_)
    if ex == "taxi":
        sign_mat = mat(P + "_sign_glow_x", (1, 1, 1), 0.2, 0.0)
        import shutil
        sp = os.path.join(OUT, P + "_sign_glow_x_albedo.png")
        shutil.copyfile(os.path.join(OUT, KIND + "_sign.png"), sp)
        simg = bpy.data.images.load(sp); simg.name = P + "_sign_glow_x_albedo"; simg.pack()
        nt = sign_mat.node_tree; tx = nt.nodes.new("ShaderNodeTexImage"); tx.image = simg
        nt.links.new(tx.outputs["Color"], nt.nodes["Principled BSDF"].inputs["Base Color"])
        me_.materials.append(sign_mat)
    eo = bpy.data.objects.new(P + "_" + ex, me_); scn.collection.objects.link(eo)
    extra_objs.append(eo)
if extra_objs:
    bpy.ops.object.select_all(action='DESELECT')
    for eo in extra_objs: eo.select_set(True)
    body.select_set(True); bpy.context.view_layer.objects.active = body
    bpy.ops.object.join()
    # the sign and the lamps keep their own UVs: the smart project below skips light faces, and the sign too
    SIGN = next((i for i, m_ in enumerate(body.data.materials) if "sign_glow" in m_.name), -1)
else:
    SIGN = -1

# ---------------------------------------------------------------- shading, UV, baked panel lines + AO
for p in body.data.polygons: p.use_smooth = True
body.data.set_sharp_from_angle(angle=math.radians(50))
bpy.ops.object.select_all(action='DESELECT')
body.select_set(True); bpy.context.view_layer.objects.active = body
bpy.ops.object.mode_set(mode='EDIT')
bpy.ops.mesh.select_mode(type='FACE')
ebm_ = bmesh.from_edit_mesh(body.data)
for v in ebm_.verts: v.select = False
for e in ebm_.edges: e.select = False
for f in ebm_.faces: f.select = False
for f in ebm_.faces:            # lamps and the roof sign keep the UVs they were made with
    if f.material_index not in (LIGHT, SIGN): f.select_set(True)
bmesh.update_edit_mesh(body.data)
bpy.ops.uv.smart_project(angle_limit=math.radians(60), island_margin=0.004)
bpy.ops.object.mode_set(mode='OBJECT')

root = bpy.data.objects.new(P, None); scn.collection.objects.link(root)
for o in [body, cabin] + wheels:
    mw = o.matrix_world.copy(); o.parent = root; o.matrix_world = mw

def tri_count(o):
    return sum(len(p.vertices) - 2 for p in o.data.polygons)
total = sum(tri_count(o) for o in [body, cabin] + wheels)
print("TRIS body", tri_count(body), "cabin", tri_count(cabin), "wheel", tri_count(wheels[0]), "total", total)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, P + "_raw.blend"))
