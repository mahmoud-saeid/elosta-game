extends Node3D
var SKIN = Color(0.42,0.26,0.15)
const SKIN_D = Color(0.34,0.2,0.12)
func recolor(n):
	if n is MeshInstance3D and n.mesh:
		for i in n.mesh.get_surface_count():
			var m = n.mesh.surface_get_material(i)
			if m is BaseMaterial3D:
				var mm = m.duplicate()
				match m.resource_name:
					"Skin": mm.albedo_color = SKIN
					"Skin_Darker": mm.albedo_color = SKIN_D
					"Hair": mm.albedo_color = Color(0.03,0.025,0.025)
					"Eyebrows": mm.albedo_color = Color(0.04,0.03,0.03)
					"LightBrown": mm.albedo_color = Color(0.17,0.21,0.15)
					"LightBlue": mm.albedo_color = Color(0.12,0.19,0.32)
					"Red_Dark": mm.albedo_color = Color(0.25,0.18,0.12)
				mm.roughness = 0.85
				mm.metallic = 0.0
				n.set_surface_override_material(i, mm)
	for c in n.get_children(): recolor(c)
func _ready():
	var name_ := OS.get_environment("CHAR"); if name_=="": name_="casual_2"
	var anim := OS.get_environment("ANIM"); if anim=="": anim="Idle_Neutral"
	var t := float(OS.get_environment("T") if OS.get_environment("T")!="" else "0.3")
	var yaw := float(OS.get_environment("YAW") if OS.get_environment("YAW")!="" else "-25")
	get_viewport().msaa_3d = Viewport.MSAA_4X
	var e := Environment.new()
	e.background_mode = Environment.BG_SKY
	var sky := Sky.new(); var sm := ProceduralSkyMaterial.new()
	sm.sky_top_color = Color(0.35,0.58,0.85); sm.sky_horizon_color = Color(0.95,0.82,0.62); sm.ground_horizon_color = Color(0.85,0.72,0.55); sm.ground_bottom_color = Color(0.6,0.5,0.38)
	sky.sky_material = sm; e.sky = sky
	e.ambient_light_source = Environment.AMBIENT_SOURCE_SKY
	e.ambient_light_energy = 0.55
	e.tonemap_mode = Environment.TONE_MAPPER_FILMIC
	var we := WorldEnvironment.new(); we.environment = e; add_child(we)
	var sun := DirectionalLight3D.new(); sun.rotation_degrees = Vector3(-35,-35,0); sun.light_color = Color(1,0.93,0.8); sun.light_energy = 0.75; sun.shadow_enabled = true; sun.shadow_blur = 2.5; sun.directional_shadow_mode = DirectionalLight3D.SHADOW_ORTHOGONAL; add_child(sun)
	var fill := DirectionalLight3D.new(); fill.rotation_degrees = Vector3(-15,150,0); fill.light_energy = 0.25; fill.light_color = Color(0.7,0.8,1); add_child(fill)
	var ground := MeshInstance3D.new(); var pm := PlaneMesh.new(); pm.size = Vector2(30,30); ground.mesh = pm
	var gm := StandardMaterial3D.new(); gm.albedo_color = Color(0.33,0.29,0.24); gm.roughness = 1; ground.material_override = gm; add_child(ground)
	var m = load("res://assets/c/%s.glb" % name_).instantiate()
	m.rotation_degrees.y = yaw
	add_child(m)
	if OS.get_environment("FIT")=="1":
		var mx := -1e9; var mn := 1e9
		for n in m.find_children("*","MeshInstance3D",true,false):
			var bb : AABB = n.global_transform * n.get_aabb()
			mx = max(mx, bb.end.y); mn = min(mn, bb.position.y)
		var k : float = 1.8 / max(mx-mn,0.001)
		print("FIT height ", mx-mn, " scale ", k)
		m.scale = Vector3(k,k,k)
	else:
		recolor(m)
	var sk : Skeleton3D = m.find_child("Skeleton3D", true, false)
	var ba := BoneAttachment3D.new(); ba.bone_name = ("mixamorig9_Head" if name_=="James" else "Head"); sk.add_child(ba)
	var bm = load("res://assets/c/hair_beard.glb").instantiate().find_child("Hair_Beard", true, false)
	var bmi := MeshInstance3D.new(); bmi.mesh = bm.mesh
	var bmat := StandardMaterial3D.new(); bmat.albedo_color = Color(0.03,0.025,0.025); bmat.roughness = 0.9
	bmi.material_override = bmat
	var off := Vector3(float(OS.get_environment("BX") if OS.get_environment("BX")!="" else "0"), float(OS.get_environment("BY") if OS.get_environment("BY")!="" else "0.05"), float(OS.get_environment("BZ") if OS.get_environment("BZ")!="" else "0.12"))
	var sc := float(OS.get_environment("BS") if OS.get_environment("BS")!="" else "1.25")
	bmi.scale = Vector3(sc,sc,sc)
	bmi.position = off - sc*Vector3(0.0,1.60,0.045)
	if OS.get_environment("NOBEARD")=="1": bmi.visible = false
	ba.add_child(bmi)
	var ap : AnimationPlayer = m.find_child("AnimationPlayer", true, false)
	if name_=="James" or name_=="TheBoss":
		var lib := AnimationLibrary.new()
		for a in ["Idle","Walk","Run","Punch","Kick"]:
			var asc = load("res://assets/c/A_%s.glb" % a).instantiate()
			var an : Animation = asc.find_child("AnimationPlayer", true, false).get_animation("mixamo_com").duplicate()
			an.loop_mode = Animation.LOOP_LINEAR if a in ["Idle","Walk","Run"] else Animation.LOOP_NONE
			lib.add_animation(a, an)
		ap.add_animation_library("g", lib)
		anim = "g/" + anim
	if ap and ap.has_animation(anim):
		ap.play(anim); ap.seek(t, true); ap.pause()
	var cam := Camera3D.new(); cam.fov = 28; add_child(cam)
	if OS.get_environment("CLOSE")=="1":
		cam.fov = 16; cam.position = Vector3(1.2,1.65,3.6); cam.look_at(Vector3(0,1.65,0))
	else:
		cam.position = Vector3(0,1.1,5.2); cam.look_at(Vector3(0,0.95,0))
	await get_tree().create_timer(0.6).timeout
	await RenderingServer.frame_post_draw
	get_viewport().get_texture().get_image().save_png("/tmp/hero_%s_%s_%s.png" % [name_, anim.replace("/","_"), OS.get_environment("CLOSE")])
	get_tree().quit()
