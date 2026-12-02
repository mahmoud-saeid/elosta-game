extends SceneTree
func walk(n, d):
	var s = "  ".repeat(d) + n.name + " [" + n.get_class() + "]"
	if n is MeshInstance3D and n.mesh:
		for i in n.mesh.get_surface_count():
			var m = n.mesh.surface_get_material(i)
			s += " | " + (m.resource_name if m else "none") + (str(m.albedo_color) if m is BaseMaterial3D else "")
	print(s)
	for c in n.get_children(): walk(c, d+1)
func _init():
	var m = load("res://assets/c/" + OS.get_environment("CHAR") + ".glb").instantiate()
	walk(m, 0)
	var ap = m.find_child("AnimationPlayer", true, false)
	if ap: print("ANIMS: ", ap.get_animation_list())
	quit()
