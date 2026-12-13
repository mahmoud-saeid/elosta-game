# Export the built sedan to glTF in the game's naming. Usage: python export_sedan.py -- <raw.blend> <outdir>
import bpy, sys, os
a = sys.argv[sys.argv.index("--") + 1:]
bpy.ops.wm.open_mainfile(filepath=os.path.abspath(a[0]))
out = os.path.abspath(a[1]); os.makedirs(out, exist_ok=True)
for o in bpy.data.objects:
    print("OBJ", o.name, o.type, o.parent.name if o.parent else None, tuple(round(c, 4) for c in o.location))
bpy.ops.export_scene.gltf(filepath=os.path.join(out, [o.name for o in bpy.data.objects if o.type == "EMPTY" and o.parent is None][0] + ".gltf"), export_format='GLTF_SEPARATE',
                          export_yup=True, export_apply=True, export_texcoords=True, export_normals=True,
                          export_materials='EXPORT', use_selection=False, export_cameras=False, export_lights=False)
print("EXPORTED")
