extends SceneTree
func _init():
	var b = load("res://assets/c/hair_beard.glb").instantiate()
	var mi : MeshInstance3D = b.find_child("Hair_Beard", true, false)
	print("beard aabb ", mi.mesh.get_aabb(), " surfaces ", mi.mesh.get_surface_count())
	var h = load("res://assets/c/casual_2.glb").instantiate()
	var sk : Skeleton3D = h.find_child("Skeleton3D", true, false)
	for i in sk.get_bone_count():
		if sk.get_bone_name(i) in ["Head","Neck","Hips"]: print(sk.get_bone_name(i), " ", sk.get_bone_global_rest(i).origin)
	var hm : MeshInstance3D = h.find_child("Casual2_Head", true, false)
	print("head aabb ", hm.mesh.get_aabb())
	quit()
