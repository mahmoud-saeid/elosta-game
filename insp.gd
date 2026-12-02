extends SceneTree
func dump(n, d):
	var s = "  ".repeat(d) + n.name + " " + n.get_class()
	if n is MeshInstance3D and n.mesh:
		s += " surfs=" + str(n.mesh.get_surface_count())
		for i in n.mesh.get_surface_count():
			var m = n.mesh.surface_get_material(i); s += " [" + (m.resource_name if m else "") + "]"
	print(s)
	if d<4:
		for c in n.get_children(): dump(c, d+1)
func _init():
	for f in ["James","A_Walk"]:
		var p = f
		var path = "res://assets/c/%s.glb" % p
		if f=="A_Walk": path="/tmp/mx/A_Walk.glb"
		var doc = GLTFDocument.new(); var st = GLTFState.new()
		doc.append_from_file(path, st)
		var n = doc.generate_scene(st)
		print("== ", f); dump(n,0)
		var ap = n.find_child("AnimationPlayer", true, false)
		if ap:
			for a in ap.get_animation_list():
				var an = ap.get_animation(a); print("anim ", a, " len ", an.length, " tracks ", an.get_track_count(), " first ", an.track_get_path(0))
	quit()
