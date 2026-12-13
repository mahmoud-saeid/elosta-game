# Preview renders of the modern sedan. Usage:
#   python render_sedan.py -- <blend> <outdir> <samples> <paint r,g,b> <views comma list> [w h]
import bpy, math, os, sys
from mathutils import Vector

a = sys.argv[sys.argv.index("--") + 1:]
blend, out, samples = a[0], a[1], int(a[2])
paint = tuple(float(c) for c in a[3].split(","))
views = a[4].split(",")
W, H = (int(a[5]), int(a[6])) if len(a) > 6 else (1600, 900)
os.makedirs(out, exist_ok=True)
bpy.ops.wm.open_mainfile(filepath=blend)
scn = bpy.context.scene
P = next(o.name for o in bpy.data.objects if o.type == "EMPTY" and o.parent is None and o.name.startswith("modern-"))

# paint the body the way the game does: multiply the body texture by the paint colour
m = bpy.data.materials[P + "_body_pbr"]
bs = m.node_tree.nodes["Principled BSDF"]
tex = [n for n in m.node_tree.nodes if n.type == 'TEX_IMAGE']
if tex:
    mix = m.node_tree.nodes.new("ShaderNodeMix"); mix.data_type = 'RGBA'; mix.blend_type = 'MULTIPLY'
    mix.inputs["Factor"].default_value = 1.0
    mix.inputs["B"].default_value = (*paint, 1)
    m.node_tree.links.new(tex[0].outputs["Color"], mix.inputs["A"])
    m.node_tree.links.new(mix.outputs["Result"], bs.inputs["Base Color"])
else:
    bs.inputs["Base Color"].default_value = (*paint, 1)
bs.inputs["Coat Weight"].default_value = 0.6
bs.inputs["Coat Roughness"].default_value = 0.05

# world: Blender's bundled city HDRI, a touch dimmer
w = bpy.data.worlds.new("w"); scn.world = w; w.use_nodes = True
nt = w.node_tree
env = nt.nodes.new("ShaderNodeTexEnvironment")
env.image = bpy.data.images.load(os.path.join(bpy.utils.system_resource('DATAFILES', path='studiolights/world'), "city.exr"))
mp = nt.nodes.new("ShaderNodeMapping"); tc = nt.nodes.new("ShaderNodeTexCoord")
mp.inputs["Rotation"].default_value[2] = math.radians(110)
nt.links.new(tc.outputs["Generated"], mp.inputs["Vector"]); nt.links.new(mp.outputs["Vector"], env.inputs["Vector"])
nt.links.new(env.outputs["Color"], nt.nodes["Background"].inputs["Color"])
nt.nodes["Background"].inputs["Strength"].default_value = 1.0

# ground: warm grey asphalt-ish disc
bpy.ops.mesh.primitive_plane_add(size=60)
g = bpy.context.object
gm = bpy.data.materials.new("ground"); gm.use_nodes = True
gb = gm.node_tree.nodes["Principled BSDF"]
gb.inputs["Base Color"].default_value = (0.20, 0.20, 0.21, 1); gb.inputs["Roughness"].default_value = 0.6
g.data.materials.append(gm)

# sun for a clean contact shadow
sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", 'SUN'))
sun.data.energy = 2.2; sun.data.angle = math.radians(6)
sun.rotation_euler = (math.radians(38), 0, math.radians(35)); scn.collection.objects.link(sun)

cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); scn.collection.objects.link(cam); scn.camera = cam

def look(pos, tgt, lens):
    cam.location = Vector(pos); cam.data.lens = lens
    d = Vector(tgt) - Vector(pos)
    cam.rotation_euler = d.to_track_quat('-Z', 'Y').to_euler()

# blender frame: front of the car is -Y, right side of the car (game -X... ) we just pick nice angles
V = {
    "front34": ((-4.6, -5.6, 1.35), (0, -0.2, 0.62), 50),
    "rear34": ((4.4, 5.6, 1.6), (0, 0.1, 0.65), 50),
    "side": ((-8.5, 0.0, 0.95), (0, 0.0, 0.70), 50),
    "front": ((0, -8.0, 1.05), (0, 0, 0.68), 55),
    "rear": ((0, 8.0, 1.15), (0, 0, 0.72), 55),
    "top34": ((-5.0, -4.2, 4.2), (0, 0, 0.5), 45),
    "wheel": ((-2.2, -2.9, 0.55), (-0.75, -1.42, 0.36), 50),
}
scn.render.engine = 'CYCLES'
scn.cycles.device = 'CPU'
scn.cycles.samples = samples
scn.cycles.use_denoising = True
scn.render.resolution_x, scn.render.resolution_y = W, H
scn.render.image_settings.file_format = 'PNG'
scn.view_settings.view_transform = 'AgX'
scn.view_settings.look = 'AgX - Medium High Contrast'
for v in views:
    look(*V[v])
    scn.render.filepath = os.path.join(out, v + ".png")
    bpy.ops.render.render(write_still=True)
    print("RENDERED", v)
