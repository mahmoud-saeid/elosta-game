# The landmarks, rebuilt from scratch: the three Giza pyramids and the Cairo Tower.
# Usage: python build_landmarks.py -- <texdir> <outdir> <which: khufu|khafre|menkaure|tower|sphinx|all>
# Every mesh is made here from numbers; every texture comes from landmark_tex.py. Nothing is
# taken from anywhere else. Y is up in the game, so the scene is built Z-up and exported Y-up.
import bpy, sys, os, math, random

a = sys.argv[sys.argv.index("--") + 1:]
TEX, OUT, WHICH = os.path.abspath(a[0]), os.path.abspath(a[1]), a[2]
os.makedirs(OUT, exist_ok=True)


class MB:
    """verts, faces, a material index and UVs per face corner"""
    def __init__(self):
        self.v, self.f, self.m, self.uv = [], [], [], []

    def vert(self, p):
        self.v.append(tuple(p)); return len(self.v) - 1

    def face(self, idx, mi, uvs):
        self.f.append(tuple(idx)); self.m.append(mi); self.uv.append(list(uvs))

    def quad(self, p, mi, uvs):
        self.face([self.vert(q) for q in p], mi, uvs)

    def obj(self, name, mats, smooth=False):
        me = bpy.data.meshes.new(name)
        me.from_pydata(self.v, [], self.f)
        me.update()
        uvl = me.uv_layers.new(name="UVMap")
        li = 0
        for pi, poly in enumerate(me.polygons):
            poly.material_index = self.m[pi]
            poly.use_smooth = smooth
            for k, l in enumerate(poly.loop_indices):
                uvl.data[l].uv = self.uv[pi][k]
        for m in mats: me.materials.append(m)
        o = bpy.data.objects.new(name, me)
        bpy.context.scene.collection.objects.link(o)
        print("MESH", name, len(self.v), "verts", len(self.f), "faces")
        return o


def tex_mat(name, img, tint=(1, 1, 1), rough=0.9, metal=0.0, alpha_clip=False, emit=None):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    bs = nt.nodes["Principled BSDF"]
    bs.inputs["Roughness"].default_value = rough
    bs.inputs["Metallic"].default_value = metal
    if img:
        tx = nt.nodes.new("ShaderNodeTexImage")
        tx.image = bpy.data.images.load(os.path.join(TEX, img))
        if tint != (1, 1, 1):
            mix = nt.nodes.new("ShaderNodeMix")
            mix.data_type = 'RGBA'; mix.blend_type = 'MULTIPLY'
            mix.inputs["Factor"].default_value = 1.0
            nt.links.new(tx.outputs["Color"], mix.inputs[6])
            mix.inputs[7].default_value = (*tint, 1)
            nt.links.new(mix.outputs[2], bs.inputs["Base Color"])
        else:
            nt.links.new(tx.outputs["Color"], bs.inputs["Base Color"])
    else:
        bs.inputs["Base Color"].default_value = (*tint, 1)
    if emit:
        bs.inputs["Emission Color"].default_value = (*emit, 1)
        bs.inputs["Emission Strength"].default_value = 1.0
    return m


def clear():
    for o in list(bpy.data.objects): bpy.data.objects.remove(o)
    for me in list(bpy.data.meshes): bpy.data.meshes.remove(me)
    for m in list(bpy.data.materials): bpy.data.materials.remove(m)


def export(name):
    root = bpy.data.objects.new(name, None)
    bpy.context.scene.collection.objects.link(root)
    for o in list(bpy.data.objects):
        if o is not root and o.parent is None: o.parent = root
    bpy.ops.export_scene.gltf(filepath=os.path.join(OUT, name + ".gltf"), export_format='GLTF_SEPARATE',
                              export_yup=True, export_apply=True, export_texcoords=True, export_normals=True,
                              export_materials='EXPORT', use_selection=False, export_cameras=False, export_lights=False)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, name + ".blend"))
    print("EXPORTED", name)


# ============================================================ pyramids
def ring(a, c, z):
    """a square of half-size a, its corners cut back by c, as 8 points counter-clockwise"""
    c = min(c, a * 0.45)
    return [(a, -(a - c), z), (a, a - c, z), (a - c, a, z), (-(a - c), a, z),
            (-a, a - c, z), (-a, -(a - c), z), (-(a - c), -a, z), (a - c, -a, z)]


def pyramid(name, side, height, course, seed, casing_from=None, top_keep=1.0, granite_courses=0, mast=False):
    rnd = random.Random(seed)
    clear()
    M = [tex_mat(name + "_blocks", "lm_blocks.png", rough=0.95),
         tex_mat(name + "_tread", "lm_tread.png", rough=1.0),
         tex_mat(name + "_casing", "lm_casing.png", rough=0.8),
         tex_mat(name + "_sand", "lm_sand.png", rough=1.0),
         tex_mat(name + "_granite", "lm_granite.png", rough=0.85)]
    BLOCKS, TREAD, CASING, SAND, GRANITE = range(5)
    mb = MB()
    half = side / 2.0
    kfull = height / course
    inset = half / kfull
    ytop_steps = height * (casing_from if casing_from else top_keep)
    K = int(ytop_steps / course)
    chamfer = []
    for k in range(K + 1):
        # the corners are the most broken, worst at the foot and the very top
        base = 0.25 + 1.4 * rnd.random() ** 2.2
        if k < 4: base += 0.8 * rnd.random()
        chamfer.append(base)
    # the face of each course
    uoff = [rnd.random() * 16 for _ in range(K + 1)]
    for k in range(K):
        z0, z1 = k * course, (k + 1) * course
        a_k = half - k * inset + rnd.uniform(-0.05, 0.05)
        r0 = ring(a_k, chamfer[k], z0)
        r1 = ring(a_k, chamfer[k], z1)
        row = k % 10
        v0, v1 = 1 - (row + 1) / 10.0, 1 - row / 10.0
        per = 0.0
        mi = GRANITE if k < granite_courses else BLOCKS
        for i in range(8):
            j = (i + 1) % 8
            ln = math.dist(r0[i][:2], r0[j][:2])
            u0, u1 = (per + uoff[k]) / 16.0, (per + ln + uoff[k]) / 16.0
            mb.quad([r0[i], r0[j], r1[j], r1[i]], mi, [(u0, v0), (u1, v0), (u1, v1), (u0, v1)])
            per += ln
        # the tread: from this course's top edge in to the next course's foot
        a_n = half - (k + 1) * inset
        if k == K - 1 and casing_from is None:
            # the flat top where the last stones are gone
            rt = ring(a_k, chamfer[k], z1)
            mb.face([mb.vert(p) for p in rt], TREAD, [(p[0] / 8, p[1] / 8) for p in rt])
            continue
        rn = ring(a_n, chamfer[k + 1], z1)
        for i in range(8):
            j = (i + 1) % 8
            q = [r1[i], r1[j], rn[j], rn[i]]
            mb.quad(q, TREAD, [(p[0] / 6, p[1] / 6) for p in q])
    if casing_from:
        # Khafre keeps its smooth casing on the top fifth: four faces to the apex, standing a
        # hand's width proud of the steps so the edge where it ends shows
        y0 = K * course
        a0 = half * (1 - y0 / height) + 0.25
        apex = (0, 0, height)
        sq = [(a0, -a0, y0), (a0, a0, y0), (-a0, a0, y0), (-a0, -a0, y0)]
        for i in range(4):
            j = (i + 1) % 4
            L = math.dist(sq[i][:2], sq[j][:2])
            sl = math.hypot(a0, height - y0)
            mb.face([mb.vert(sq[i]), mb.vert(sq[j]), mb.vert(apex)], CASING,
                    [(0, 0), (L / 12, 0), (L / 24, sl / 12)])
        # the casing's broken lower edge: a thin ledge under it
        lin = ring(half - K * inset, chamfer[K], y0)
        out = [(a0, -a0 + 0.01, y0), (a0, a0 - 0.01, y0), (a0 - 0.01, a0, y0), (-a0 + 0.01, a0, y0),
               (-a0, a0 - 0.01, y0), (-a0, -a0 + 0.01, y0), (-a0 + 0.01, -a0, y0), (a0 - 0.01, -a0, y0)]
        for i in range(8):
            j = (i + 1) % 8
            q = [out[i], out[j], lin[j], lin[i]]
            mb.quad(q, TREAD, [(p[0] / 6, p[1] / 6) for p in q])
    # sand drifted against the foot: a skirt from the second course out onto the desert
    n = 48
    inner, outer = [], []
    for i in range(n):
        t = i / n * 2 * math.pi
        # a square-ish ring: superellipse round the base
        cx, cy = math.cos(t), math.sin(t)
        e = 6.0
        rr = 1.0 / ((abs(cx) ** e + abs(cy) ** e) ** (1 / e))
        drift = 0.6 + 0.9 * rnd.random()
        inner.append((cx * rr * (half - 0.4), cy * rr * (half - 0.4), course * (0.6 + 0.8 * rnd.random())))
        outer.append((cx * rr * (half + 3.5 + 2.5 * drift), cy * rr * (half + 3.5 + 2.5 * drift), -0.05))
    for i in range(n):
        j = (i + 1) % n
        q = [outer[i], outer[j], inner[j], inner[i]]
        mb.quad(q, SAND, [(p[0] / 10, p[1] / 10) for p in q])
    mb.obj(name + "_stone", M)
    if mast:
        # the surveyors' mast that stands on Khufu's flat top
        zt = K * course
        mm = MB()
        r, h = 0.06, 3.6
        pts = [(r * math.cos(i / 8 * 2 * math.pi), r * math.sin(i / 8 * 2 * math.pi)) for i in range(8)]
        for i in range(8):
            j = (i + 1) % 8
            mm.quad([(*pts[i], zt), (*pts[j], zt), (*pts[j], zt + h), (*pts[i], zt + h)], 0, [(0, 0), (1, 0), (1, 1), (0, 1)])
        mm.obj(name + "_mast", [tex_mat(name + "_mastmetal", None, tint=(0.55, 0.55, 0.56), rough=0.5, metal=0.3)])
    export(name)


# ============================================================ Cairo Tower
def lathe(mb, prof, n, mi, uscale=1.0, vscale=1.0, cap=False):
    """a surface of revolution from (r, z) points; u round, v up"""
    rings = []
    for (r, z) in prof:
        rings.append([(r * math.cos(i / n * 2 * math.pi), r * math.sin(i / n * 2 * math.pi), z) for i in range(n + 1)])
    vacc = [0.0]
    for k in range(1, len(prof)):
        vacc.append(vacc[-1] + math.hypot(prof[k][0] - prof[k - 1][0], prof[k][1] - prof[k - 1][1]))
    for k in range(len(prof) - 1):
        for i in range(n):
            q = [rings[k][i], rings[k][i + 1], rings[k + 1][i + 1], rings[k + 1][i]]
            mb.quad(q, mi, [(i / n * uscale, vacc[k] * vscale), ((i + 1) / n * uscale, vacc[k] * vscale),
                            ((i + 1) / n * uscale, vacc[k + 1] * vscale), (i / n * uscale, vacc[k + 1] * vscale)])
    if cap:
        r, z = prof[-1]
        c = mb.vert((0, 0, z))
        for i in range(n):
            mb.face([mb.vert(rings[-1][i]), mb.vert(rings[-1][i + 1]), c], mi, [(0.5, 0.5), (0.5, 0.5), (0.5, 0.5)])


def box(mb, c, s, mi, uvs=1.0):
    x, y, z = c; sx, sy, sz = s[0] / 2, s[1] / 2, s[2] / 2
    P = [(x - sx, y - sy, z - sz), (x + sx, y - sy, z - sz), (x + sx, y + sy, z - sz), (x - sx, y + sy, z - sz),
         (x - sx, y - sy, z + sz), (x + sx, y - sy, z + sz), (x + sx, y + sy, z + sz), (x - sx, y + sy, z + sz)]
    F = [(0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7), (4, 5, 6, 7), (3, 2, 1, 0)]
    for f in F:
        q = [P[i] for i in f]
        L = math.dist(q[0], q[1]); Hh = math.dist(q[1], q[2])
        mb.quad(q, mi, [(0, 0), (L / uvs, 0), (L / uvs, Hh / uvs), (0, Hh / uvs)])


def tower():
    clear()
    M = [tex_mat("tower_concrete", "lm_concrete.png", rough=0.85),
         tex_mat("tower_core", None, tint=(0.20, 0.21, 0.23), rough=0.6),
         tex_mat("tower_glass", "lm_glass.png", rough=0.15, metal=0.1),
         tex_mat("tower_granite", "lm_granite_smooth.png", rough=0.45),
         tex_mat("tower_metal", None, tint=(0.62, 0.63, 0.65), rough=0.45, metal=0.3),
         tex_mat("tower_sign", "lm_sign.png", rough=0.6),
         tex_mat("tower_red", None, tint=(0.75, 0.08, 0.06), rough=0.5, emit=(1.0, 0.12, 0.08)),
         tex_mat("tower_white", None, tint=(0.92, 0.92, 0.90), rough=0.5)]
    CON, CORE, GLASS, GRAN, METAL, SIGN, RED, WHITE = range(8)
    mb = MB()
    # ---- the base: a granite plinth, the entrance hall, its fins and the sign over the door
    box(mb, (0, 0, 0.3), (15, 15, 0.6), GRAN, 3)
    box(mb, (0, 0, 2.9), (11.5, 11.5, 4.6), CON, 4)
    box(mb, (0, 0, 5.35), (12.4, 12.4, 0.35), CON, 4)
    for side in range(4):
        for k in range(7):
            t = -4.8 + k * 1.6
            ang = side * math.pi / 2
            if side == 3 and abs(t) < 4.4:
                continue          # the front stays open for the door and the sign
            ca, sa = math.cos(ang), math.sin(ang)
            px, py = 5.9 * ca - t * sa, 5.9 * sa + t * ca
            sx, sy = (0.5, 0.35) if side % 2 == 0 else (0.35, 0.5)
            box(mb, (px, py, 2.9), (sx, sy, 4.6), GRAN, 2)
    # the door and its canopy face -Y here, which the game turns toward the bridge
    box(mb, (0, -6.0, 1.6), (3.2, 0.2, 3.0), CORE, 2)
    box(mb, (0, -7.6, 3.4), (6.0, 3.4, 0.25), CON, 3)
    # the sign: a dark plate with the name, on the hall's face over the canopy
    box(mb, (0, -5.98, 4.45), (7.6, 0.16, 1.6), CORE, 2)
    sp = [(-3.6, -6.07, 3.75), (3.6, -6.07, 3.75), (3.6, -6.07, 5.15), (-3.6, -6.07, 5.15)]
    mb.quad(sp, SIGN, [(0, 0), (1, 0), (1, 1), (0, 1)])
    # ---- the shaft: a dark core behind a diamond lattice of concrete ribs
    z0, z1 = 5.5, 60.0
    def R(z): return 3.0 - 0.3 * (z - z0) / (z1 - z0)
    lathe(mb, [(R(z0) - 0.32, z0), (R(z1) - 0.32, z1)], 32, CORE)
    NB = 16                    # bands each way round
    dh = 2.6                   # height of half a diamond
    seg = 70
    for d in (1, -1):
        for b in range(NB):
            th0 = b / NB * 2 * math.pi
            pts = []
            for s in range(seg + 1):
                z = z0 + (z1 - z0) * s / seg
                th = th0 + d * (z - z0) / dh * (math.pi / NB)
                pts.append((th, z))
            w = 0.17 / 3.0      # half width, as an angle at radius 3
            for s in range(seg):
                (ta, za), (tb, zb) = pts[s], pts[s + 1]
                ro_a, ro_b = R(za), R(zb)
                ri_a, ri_b = ro_a - 0.26, ro_b - 0.26
                def P(r, t, z): return (r * math.cos(t), r * math.sin(t), z)
                oL_a, oR_a = P(ro_a, ta - w, za), P(ro_a, ta + w, za)
                oL_b, oR_b = P(ro_b, tb - w, zb), P(ro_b, tb + w, zb)
                iL_a, iR_a = P(ri_a, ta - w, za), P(ri_a, ta + w, za)
                iL_b, iR_b = P(ri_b, tb - w, zb), P(ri_b, tb + w, zb)
                v0, v1 = s / 8.0, (s + 1) / 8.0
                mb.quad([oL_a, oR_a, oR_b, oL_b], CON, [(0, v0), (0.12, v0), (0.12, v1), (0, v1)])
                mb.quad([iL_a, oL_a, oL_b, iL_b], CON, [(0, v0), (0.06, v0), (0.06, v1), (0, v1)])
                mb.quad([oR_a, iR_a, iR_b, oR_b], CON, [(0, v0), (0.06, v0), (0.06, v1), (0, v1)])
    # collars where the lattice starts and ends
    lathe(mb, [(R(z0) + 0.06, z0 - 0.3), (R(z0) + 0.06, z0 + 0.5), (R(z0) - 0.3, z0 + 0.5)], 48, CON, 6, 0.3)
    lathe(mb, [(R(z1) - 0.3, z1 - 0.4), (R(z1) + 0.05, z1 - 0.4), (R(z1) + 0.05, z1 + 0.2)], 48, CON, 6, 0.3)
    # ---- the crown: the shaft flares out like an opening lotus to carry the decks
    zc0, zc1 = 60.2, 66.0
    prof = []
    for i in range(13):
        t = i / 12
        prof.append((R(z1) - 0.3 + (5.2 - R(z1) + 0.3) * t ** 2.2, zc0 + (zc1 - zc0) * t))
    lathe(mb, prof, 48, CORE)
    NP = 24
    for p in range(NP):          # the petal ribs up the flare, ending in points at the rim
        th = p / NP * 2 * math.pi
        w = 0.14
        for i in range(12):
            (ra, za), (rb, zb) = prof[i], prof[i + 1]
            ra += 0.08; rb += 0.08
            ca, sa = math.cos(th), math.sin(th)
            tx, ty = -sa, ca
            def Q(r, z, s): return (r * ca + s * w * tx, r * sa + s * w * ty, z)
            mb.quad([Q(ra, za, -1), Q(ra, za, 1), Q(rb, zb, 1), Q(rb, zb, -1)], CON, [(0, i / 6), (0.1, i / 6), (0.1, (i + 1) / 6), (0, (i + 1) / 6)])
            mb.quad([Q(ra - 0.12, za, -1), Q(ra, za, -1), Q(rb, zb, -1), Q(rb - 0.12, zb, -1)], CON, [(0, 0), (0.05, 0), (0.05, 0.1), (0, 0.1)])
            mb.quad([Q(ra, za, 1), Q(ra - 0.12, za, 1), Q(rb - 0.12, zb, 1), Q(rb, zb, 1)], CON, [(0, 0), (0.05, 0), (0.05, 0.1), (0, 0.1)])
        # the petal tip above the rim
        r, z = prof[-1][0] + 0.08, prof[-1][1]
        ca, sa = math.cos(th), math.sin(th)
        mb.face([mb.vert((r * ca - sa * 0.55, r * sa + ca * 0.55, z)), mb.vert((r * ca + sa * 0.55, r * sa - ca * 0.55, z)),
                 mb.vert(((r + 0.15) * ca, (r + 0.15) * sa, z + 1.1))], CON, [(0, 0), (1, 0), (0.5, 1)])
    # ---- the decks: an open viewing deck with its rail, the glass restaurant, the upper drum
    lathe(mb, [(0.5, 66.0), (5.6, 66.0), (5.6, 66.35), (4.4, 66.35)], 48, CON, 8, 0.5)
    lathe(mb, [(4.4, 66.35), (4.4, 68.6)], 48, GLASS, 6, 1 / 2.25)
    for i in range(48):          # rail posts
        th = i / 48 * 2 * math.pi
        box(mb, (5.45 * math.cos(th), 5.45 * math.sin(th), 66.9), (0.06, 0.06, 1.1), METAL, 1)
    lathe(mb, [(5.40, 67.42), (5.52, 67.42), (5.52, 67.5), (5.40, 67.5)], 48, METAL)
    lathe(mb, [(4.4, 68.6), (5.0, 68.6), (5.0, 69.0), (4.7, 69.0)], 48, CON, 8, 0.5)
    lathe(mb, [(4.7, 69.0), (4.7, 71.6)], 48, GLASS, 6, 1 / 2.6)
    lathe(mb, [(4.7, 71.6), (5.1, 71.6), (5.1, 72.1), (2.4, 72.1)], 48, CON, 8, 0.5)
    lathe(mb, [(2.4, 72.1), (2.4, 74.4)], 32, GLASS, 4, 1 / 2.3)
    lathe(mb, [(2.4, 74.4), (2.6, 74.4), (2.6, 74.8), (1.2, 75.6), (0.5, 75.9)], 32, CON, 4, 0.5, cap=True)
    # ---- the mast, banded red and white, with its warning light
    zm, H = 75.9, 10.0
    for k in range(8):
        za, zb = zm + H * k / 8, zm + H * (k + 1) / 8
        ra, rb = 0.42 - 0.3 * k / 8, 0.42 - 0.3 * (k + 1) / 8
        lathe(mb, [(ra, za), (rb, zb)], 12, RED if k % 2 == 0 else WHITE)
    lathe(mb, [(0.0, zm + H), (0.22, zm + H + 0.1), (0.22, zm + H + 0.35), (0.0, zm + H + 0.45)], 12, RED)
    mb.obj("cairo_tower_body", M)
    export("lm-cairo-tower")


# ============================================================ the Sphinx
def sphinx():
    """A lion lying with its forepaws stretched out and a king's head in the striped headcloth.
    Modelled at full size (73 m long, 20 m high) from bevelled blocks and rounded masses, as the
    real one was carved from the bedrock, merged into one skin by a voxel remesh, then scaled to a
    third for the game. Head toward +X here; it is turned in the game to face the rising sun."""
    clear()
    import mathutils, bmesh
    parts = []

    def blk(c, size, bev, rot=(0, 0, 0)):
        bpy.ops.mesh.primitive_cube_add(size=1, location=c, rotation=[math.radians(r) for r in rot])
        o = bpy.context.object
        o.scale = size
        bpy.ops.object.transform_apply(scale=True)
        m = o.modifiers.new("b", 'BEVEL'); m.width = bev; m.segments = 4; m.limit_method = 'NONE'
        parts.append(o)

    def egg(c, sc, rot=(0, 0, 0)):
        bpy.ops.mesh.primitive_uv_sphere_add(segments=32, ring_count=16, radius=1, location=c, rotation=[math.radians(r) for r in rot])
        o = bpy.context.object
        o.scale = sc
        parts.append(o)

    # the body: a long carved block, the deep chest and shoulders, the rump
    blk((-6, 0, 6.6), (34, 15, 11.8), 4.0)
    blk((7.5, 0, 7.8), (12, 15.6, 15.2), 4.5)
    blk((-21, 0, 5.8), (14, 16.2, 11.4), 5.0)
    for sy in (-1, 1):
        egg((-17, sy * 7.6, 3.6), (9.5, 3.1, 4.2))          # the hind legs folded along the flanks
        blk((-7, sy * 8.4, 1.25), (11, 2.6, 2.5), 1.0)       # the hind paw lying forward
        blk((10.5, sy * 5.5, 4.0), (6.5, 4.3, 8.0), 1.8)     # the upper foreleg
        blk((20, sy * 5.5, 1.9), (17, 4.1, 3.8), 1.5)        # the forearm along the ground
        blk((30, sy * 5.5, 1.6), (5.4, 4.7, 3.2), 1.2)       # the paw
        for t in (-1.2, 0, 1.2):                              # its toes
            egg((32.6, sy * 5.5 + t, 1.0), (0.9, 0.55, 0.9))
    for k in range(6):                                        # the tail curled round the right haunch
        egg((-27 + k * 2.9, 9.7, 0.9), (1.6, 0.85, 0.85))
    # the neck and head
    blk((10.6, 0, 13.4), (6.0, 8.2, 6.5), 2.0)
    blk((12.6, 0, 17.0), (5.4, 5.3, 6.2), 2.0)               # the face block
    egg((10.7, 0, 18.4), (4.1, 4.4, 2.9))                    # the headcloth over the crown
    blk((8.9, 0, 15.2), (4.2, 8.6, 6.4), 1.6)                # the cloth behind the head
    for sy in (-1, 1):
        blk((12.2, sy * 3.7, 14.4), (2.3, 1.5, 7.0), 0.5, rot=(sy * 9, 0, 0))   # its lappets, flaring down
        blk((12.5, sy * 3.05, 17.5), (1.0, 0.7, 1.9), 0.3)                    # the ears
    blk((15.4, 0, 16.7), (1.3, 1.25, 1.9), 0.45)             # the nose, worn back
    blk((14.2, 0, 14.0), (2.6, 3.1, 1.6), 0.6)               # the chin
    blk((15.0, 0, 18.7), (0.8, 4.4, 0.55), 0.2)              # the brow ridge under the cloth's band

    # one skin: join, remesh by voxels, soften the seams a little
    bpy.ops.object.select_all(action='DESELECT')
    for o in parts:
        o.select_set(True)
        bpy.context.view_layer.objects.active = o
        for m in list(o.modifiers): bpy.ops.object.modifier_apply(modifier=m.name)
    bpy.ops.object.join()
    ob = bpy.context.object
    ob.name = "sphinx_body"
    rm = ob.modifiers.new("r", 'REMESH'); rm.mode = 'VOXEL'; rm.voxel_size = 0.28; rm.adaptivity = 0.0
    bpy.ops.object.modifier_apply(modifier="r")
    sm = ob.modifiers.new("s", 'SMOOTH'); sm.factor = 0.6; sm.iterations = 6
    bpy.ops.object.modifier_apply(modifier="s")
    # the eyes and the mouth, cut in
    for (c, sc) in [((15.6, -1.2, 17.75), (0.7, 0.62, 0.42)), ((15.6, 1.2, 17.75), (0.7, 0.62, 0.42)), ((16.1, 0, 15.25), (0.6, 1.25, 0.16))]:
        bpy.ops.mesh.primitive_uv_sphere_add(segments=24, ring_count=12, radius=1, location=c)
        cut = bpy.context.object; cut.scale = sc
        bpy.context.view_layer.objects.active = ob
        bo = ob.modifiers.new("cut", 'BOOLEAN'); bo.operation = 'DIFFERENCE'; bo.object = cut; bo.solver = 'EXACT'
        bpy.ops.object.modifier_apply(modifier="cut")
        bpy.data.objects.remove(cut)
    dm = ob.modifiers.new("d", 'DECIMATE'); dm.ratio = min(1.0, 36000 / max(1, len(ob.data.polygons)))
    bpy.ops.object.modifier_apply(modifier="d")
    me = ob.data
    S = 0.32
    me.transform(mathutils.Matrix.Scale(S, 4))
    bm = bmesh.new(); bm.from_mesh(me)
    bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=(0, 0, 0.02), plane_no=(0, 0, 1), clear_inner=True)
    bm.to_mesh(me); bm.free()
    me.materials.clear()
    M = [tex_mat("sphinx_body", "lm_sphinx.png", rough=0.95), tex_mat("sphinx_head", "lm_sphinx_head.png", rough=0.9)]
    for m in M: me.materials.append(m)
    while len(me.uv_layers): me.uv_layers.remove(me.uv_layers[0])
    uvl = me.uv_layers.new(name="UVMap")
    TILE = 3.0     # metres of rock a texture tile covers
    for poly in me.polygons:
        n = poly.normal
        c = poly.center
        head = c.x > 9.6 * S and c.z > 12.6 * S
        poly.material_index = 1 if head else 0
        poly.use_smooth = True
        for li in poly.loop_indices:
            p = me.vertices[me.loops[li].vertex_index].co
            if abs(n.z) > 0.8: u, v = p.x / TILE, p.y / TILE
            elif abs(n.x) > abs(n.y): u, v = p.y / TILE, p.z / TILE
            else: u, v = p.x / TILE, p.z / TILE
            uvl.data[li].uv = (u, v)
    print("MESH sphinx_body", len(me.vertices), "verts", len(me.polygons), "faces")

    # the stela between the paws, and the paved floor of the hollow it lies in
    mb = MB()
    STONE, FLOOR = 0, 1
    box(mb, (5.2, 0, 0.62), (0.35, 2.2, 1.24), STONE, 1.0)
    mb.quad([(5.2 - 0.18, -1.1, 1.24), (5.2 + 0.18, -1.1, 1.24), (5.2 + 0.18, 0, 1.55), (5.2 - 0.18, 0, 1.55)], STONE, [(0, 0), (0.4, 0), (0.4, 0.4), (0, 0.4)])
    mb.quad([(5.2 - 0.18, 0, 1.55), (5.2 + 0.18, 0, 1.55), (5.2 + 0.18, 1.1, 1.24), (5.2 - 0.18, 1.1, 1.24)], STONE, [(0, 0), (0.4, 0), (0.4, 0.4), (0, 0.4)])
    fx0, fx1, fy = -12.5, 13.5, 5.6
    mb.quad([(fx0, -fy, 0.03), (fx1, -fy, 0.03), (fx1, fy, 0.03), (fx0, fy, 0.03)], FLOOR,
            [(0, 0), ((fx1 - fx0) / 4, 0), ((fx1 - fx0) / 4, 2 * fy / 4), (0, 2 * fy / 4)])
    mb.obj("sphinx_ground", [tex_mat("sphinx_stela", "lm_casing.png", rough=0.8), tex_mat("sphinx_floor", "lm_tread.png", rough=0.95)])
    export("lm-sphinx")


if WHICH in ("khufu", "all"):
    pyramid("lm-pyramid-khufu", 52.0, 33.0, 0.70, 11, top_keep=0.93, mast=True)
if WHICH in ("khafre", "all"):
    pyramid("lm-pyramid-khafre", 46.0, 30.5, 0.68, 12, casing_from=0.80)
if WHICH in ("menkaure", "all"):
    pyramid("lm-pyramid-menkaure", 28.0, 17.5, 0.62, 13, top_keep=0.97, granite_courses=5)
if WHICH in ("tower", "all"):
    tower()
if WHICH in ("sphinx", "all"):
    sphinx()
