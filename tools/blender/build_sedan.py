# Modern sedan for El Osta (GTA مصري), built entirely by script in Blender 5.
# Drop-in for unity/Assets/Game/v2/sedan.gltf: same size, wheel positions, node and material naming.
# Game frame: +Z forward, +Y up, y=0 at the tyre bottom. Blender frame: B(gx,gy,gz) = (gx, -gz, gy);
# the glTF exporter (Y-up) turns that back into the game frame.
import bpy, bmesh, math, os, sys
from mathutils import Vector
from mathutils.bvhtree import BVHTree

OUT = os.path.abspath(sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else "/mnt/project-files/games/elosta/blender/out")
os.makedirs(OUT, exist_ok=True)
P = "modern-sedan"

def B(gx, gy, gz):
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
M_RIM = mat(P + "_rim_alloy_x", (0.78, 0.79, 0.81), 0.22, 1.0)
MATS = [M_BODY, M_GLASS, M_BLACK, M_LIGHT, M_TIRE, M_RIM]
BODY, GLASS, BLACK, LIGHT, TIRE, RIM = range(6)

# lights atlas: left half head (cool white), right half tail (red)
img = bpy.data.images.new(P + "_lights", 64, 16, alpha=False)
px = []
for yy in range(16):
    for xx in range(64):
        px += [0.97, 0.98, 1.0, 1.0] if xx < 32 else [0.92, 0.04, 0.03, 1.0]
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

ST = [  # z, yb, hw, upper points 4..8
    (2.335, .30, .80, [(.78, .74), (.70, .765), (.46, .775), (.26, .78), (0, .782)]),
    (2.27, .27, .86, [(.85, .80), (.79, .818), (.50, .832), (.28, .838), (0, .84)]),
    (1.95, .22, .895, [(.885, .865), (.83, .882), (.53, .898), (.30, .903), (0, .905)]),
    (1.42, .20, .905, [(.895, .925), (.845, .94), (.55, .956), (.31, .961), (0, .963)]),
    (0.93, .20, .91, [(.90, .965), (.855, .985), (.79, 1.0), (.70, 1.005), (0, 1.0)]),
    (0.55, .20, .91, [(.905, .975), (.86, .99), (.75, 1.21), (.645, 1.225), (0, 1.232)]),
    (0.20, .20, .91, [(.905, .98), (.855, .995), (.69, 1.40), (.59, 1.43), (0, 1.445)]),
    (-0.07, .20, .91, [(.905, .99), (.855, 1.002), (.69, 1.425), (.59, 1.455), (0, 1.47)]),
    (-0.19, .20, .91, [(.905, .993), (.855, 1.005), (.69, 1.425), (.59, 1.455), (0, 1.472)]),
    (-0.78, .20, .91, [(.905, 1.0), (.86, 1.012), (.71, 1.37), (.60, 1.40), (0, 1.415)]),
    (-1.17, .20, .905, [(.905, 1.01), (.865, 1.022), (.80, 1.135), (.66, 1.21), (0, 1.225)]),
    (-1.56, .21, .90, [(.90, 1.02), (.865, 1.035), (.80, 1.055), (.65, 1.072), (0, 1.078)]),
    (-2.06, .24, .875, [(.87, 1.005), (.83, 1.022), (.71, 1.04), (.51, 1.048), (0, 1.052)]),
    (-2.27, .30, .82, [(.81, .97), (.755, .99), (.60, 1.0), (.44, 1.005), (0, 1.007)]),
    (-2.335, .34, .74, [(.72, .925), (.665, .942), (.52, .95), (.38, .954), (0, .956)]),
]
NI = len(ST) - 1

def seg_mat(i, s):
    if s == 0: return BLACK                         # underside
    if s == 1 and 2 <= i <= 11: return BLACK        # rocker cladding between the bumpers
    if i in (4, 5) and s in (5, 7): return GLASS     # front side glass, windscreen
    if i == 6 and s == 5: return GLASS
    if i == 7 and s == 5: return BLACK               # B pillar, gloss black
    if i == 8 and s == 5: return GLASS
    if i == 9 and s in (5, 7): return GLASS           # rear quarter, rear window
    if i == 10 and s == 7: return GLASS
    return BODY

bm = bmesh.new()
rings = []
for si, (z, yb, hw, up) in enumerate(ST):
    if 3 <= si <= 11:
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
        if s == 2 and 1 <= min(a[0], b[0]) <= 12: c = 0.45
        if s == 6 and 4 <= min(a[0], b[0]) <= 10: c = 0.55
    if a[0] == b[0] and a[0] == 0: c = max(c, 0.55)
    if a[0] == b[0] and a[0] == NI: c = max(c, 0.35)
    if a[0] == b[0] and a[0] in (1, 12, 13):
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

# ---------------------------------------------------------------- wheel arches (exact boolean)
WR, ZF, ZR, XW, YW = 0.33, 1.4162, -1.3638, 0.74, 0.33
for zc in (ZF, ZR):
    for sx in (1, -1):
        cut_me = bpy.data.meshes.new("cut"); cbm = bmesh.new()
        r = bmesh.ops.create_cone(cbm, cap_ends=True, segments=48, radius1=0.405, radius2=0.405, depth=0.9)
        for v in r["verts"]:
            co = v.co.copy()
            v.co = B(co.z + sx * 0.97, YW + co.y, zc + co.x)
        bmesh.ops.recalc_face_normals(cbm, faces=cbm.faces[:])
        cbm.to_mesh(cut_me); cbm.free()
        cut_me.materials.append(M_BLACK)
        cut = bpy.data.objects.new("cut", cut_me); scn.collection.objects.link(cut)
        bo = body.modifiers.new("arch", 'BOOLEAN'); bo.operation = 'DIFFERENCE'; bo.object = cut; bo.solver = 'FLOAT'
        bo.material_mode = 'TRANSFER'
        n0 = len(body.data.polygons)
        ys = [v.co.y for v in cut_me.vertices]; zs = [v.co.z for v in cut_me.vertices]; xs = [v.co.x for v in cut_me.vertices]
        print("CUTB", round(min(xs),2), round(max(xs),2), round(min(ys),2), round(max(ys),2), round(min(zs),2), round(max(zs),2))
        bpy.ops.object.modifier_apply(modifier="arch")
        print("ARCH", zc, sx, n0, "->", len(body.data.polygons))
        for yc in (-1.416, 1.364):
            print("   region", yc, sum(1 for v in body.data.vertices if abs(v.co.y-yc)<0.06 and 0.35<v.co.z<0.72 and abs(v.co.x)>0.6))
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
    d = (B(0, 0, -sign) if axis == 'z' else B(-sign, 0, 0)).normalized()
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
head = [(0.40, 0.752), (0.62, 0.745), (0.78, 0.728), (0.845, 0.703), (0.848, 0.668),
        (0.78, 0.664), (0.60, 0.684), (0.42, 0.705)]
tail = [(0.46, 0.955), (0.80, 0.948), (0.83, 0.905), (0.78, 0.875), (0.46, 0.898)]
for s in (1, -1):
    hp = head if s == 1 else mirror_x(head)
    tp = tail if s == 1 else mirror_x(tail)
    def grow(pts, k):
        cx = sum(p[0] for p in pts) / len(pts); cy = sum(p[1] for p in pts) / len(pts)
        return [(cx + (x - cx) * k[0], cy + (y - cy) * k[1]) for x, y in pts]
    decals.append(decal("hlh", grow(hp, (1.06, 1.55)), 'z', 1, M_BLACK, off=0.003))
    decals.append(decal("hl", hp, 'z', 1, M_LIGHT, u=0.25, off=0.006))
    decals.append(decal("tlh", grow(tp, (1.05, 1.35)), 'z', -1, M_BLACK, off=0.003))
    decals.append(decal("tl", tp, 'z', -1, M_LIGHT, u=0.75, off=0.006))
    # flush door handles, chrome
    for z0, z1 in ((0.20, 0.36), (-0.95, -0.79)):
        decals.append(decal("dh", [(z0, 0.948), (z1, 0.948), (z1, 0.925), (z0, 0.925)], 'x', s, M_RIM, cuts=1, off=0.003))
decals.append(decal("bar", [(-0.46, 0.93), (0.46, 0.93), (0.46, 0.912), (-0.46, 0.912)], 'z', -1, M_LIGHT, u=0.75, cuts=2))
decals.append(decal("grille", [(-0.40, 0.700), (0.40, 0.700), (0.45, 0.655), (0.40, 0.52), (-0.40, 0.52), (-0.45, 0.655)], 'z', 1, M_BLACK, off=0.003))
for yy in (0.565, 0.610, 0.655):
    decals.append(decal("slat", [(-0.40, yy + 0.007), (0.40, yy + 0.007), (0.40, yy - 0.007), (-0.40, yy - 0.007)], 'z', 1, M_RIM, cuts=2, off=0.006))
decals.append(decal("intake", [(-0.56, 0.44), (0.56, 0.44), (0.62, 0.37), (-0.62, 0.37)], 'z', 1, M_BLACK, off=0.003))
decals.append(decal("diffuser", [(-0.68, 0.43), (0.68, 0.43), (0.64, 0.37), (-0.64, 0.37)], 'z', -1, M_BLACK, off=0.003))
decals.append(decal("plate", [(-0.26, 0.74), (0.26, 0.74), (0.26, 0.62), (-0.26, 0.62)], 'z', -1, M_BLACK, off=0.003, cuts=1))

# side mirrors: a rounded shell on a black foot, one each side (symmetric on purpose)
def mirror_obj(s):
    mbm = bmesh.new()
    bmesh.ops.create_cube(mbm, size=1.0)
    for v in mbm.verts:
        x, y, z = v.co
        gx = s * (0.925 + x * 0.17 + (0.02 if x > 0 else 0))
        gy = 1.075 + y * 0.10
        gz = 0.66 + z * 0.17 - (0.03 * (y + 0.5) if True else 0)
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
        v.co = B(s * (0.86 + x * 0.10), 1.02 + y * 0.05, 0.68 + z * 0.08)
    bmesh.ops.recalc_face_normals(fb, faces=fb.faces[:])
    m4 = bpy.data.meshes.new("foot"); fb.to_mesh(m4); fb.free(); m4.materials.append(M_BLACK)
    o2 = bpy.data.objects.new("foot", m4); scn.collection.objects.link(o2)
    return [o, o2]
decals += mirror_obj(1) + mirror_obj(-1)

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
tub_rings = []
for si in range(4, 11):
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
others += tapered(0.75, 1.02, 0.80, 0.74, 0.88, 0.55)
for sx in (0.38, -0.38):
    r = bmesh.ops.create_cube(cbm, size=1.0)
    for v in r["verts"]: v.co = B(sx + v.co.x * 0.50, 0.58 + v.co.z * 0.14, 0.05 + v.co.y * 0.52)
    others += [f for f in cbm.faces if f not in tub and f not in others]
    r = bmesh.ops.create_cube(cbm, size=1.0)
    for v in r["verts"]: v.co = B(sx + v.co.x * 0.48, 0.92 + v.co.z * 0.62, -0.22 + v.co.y * 0.12)
    others += [f for f in cbm.faces if f not in tub and f not in others]
r = bmesh.ops.create_cube(cbm, size=1.0)
for v in r["verts"]: v.co = B(v.co.x * 1.40, 0.90 + v.co.z * 0.58, -1.15 + v.co.y * 0.14)
others = [f for f in cbm.faces if f not in tub]
bmesh.ops.recalc_face_normals(cbm, faces=others)
cme = bpy.data.meshes.new(P + "_cabin"); cbm.to_mesh(cme); cbm.free(); cme.materials.append(M_BLACK)
cabin = bpy.data.objects.new(P + "_cabin", cme); scn.collection.objects.link(cabin)

# ---------------------------------------------------------------- wheels
def wheel(name, sx, gz):
    wbm = bmesh.new()
    # tyre: lathe of a cross-section around the X axis, outward side = sign sx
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
            grid.append([wbm.verts.new((ax, r * math.cos(a), r * math.sin(a))) for (r, ax) in profile])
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
    disc = wbm.verts.new((-0.02, 0, 0))
    ring = [wbm.verts.new((-0.02, 0.200 * math.cos(2 * math.pi * k / N), 0.200 * math.sin(2 * math.pi * k / N))) for k in range(N)]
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
                        pts.append(wbm.verts.new((x + dx, r * math.cos(aa), r * math.sin(aa))))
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
    o.location = B(sx * XW, YW, gz)
    return o

wheels = [wheel(P + "_wheel_fl", 1, ZF), wheel(P + "_wheel_fr", -1, ZF),
          wheel(P + "_wheel_rl", 1, ZR), wheel(P + "_wheel_rr", -1, ZR)]

# ---------------------------------------------------------------- shading, UV, baked panel lines + AO
for p in body.data.polygons: p.use_smooth = True
body.data.set_sharp_from_angle(angle=math.radians(50))
bpy.ops.object.select_all(action='DESELECT')
body.select_set(True); bpy.context.view_layer.objects.active = body
bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='DESELECT')
bpy.ops.object.mode_set(mode='OBJECT')
for p_ in body.data.polygons: p_.select = (p_.material_index != LIGHT)
bpy.ops.object.mode_set(mode='EDIT')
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
