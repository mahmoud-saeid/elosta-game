extends Node3D
func _ready():
	var name_ := OS.get_environment("CHAR")
	if name_=="": name_="Rogue"
	var env := WorldEnvironment.new()
	var e := Environment.new()
	e.background_mode = Environment.BG_COLOR
	e.background_color = Color(0.93,0.78,0.55)
	e.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
	e.ambient_light_color = Color(1,0.95,0.85)
	e.ambient_light_energy = 0.7
	env.environment = e
	add_child(env)
	var l := DirectionalLight3D.new()
	l.rotation_degrees = Vector3(-40,-30,0)
	add_child(l)
	var m = load("res://assets/c/%s.glb" % name_).instantiate()
	add_child(m)
	var cam := Camera3D.new()
	add_child(cam)
	cam.position = Vector3(0,1.0,3.6)
	cam.look_at(Vector3(0,1.0,0))
	await get_tree().create_timer(0.5).timeout
	await RenderingServer.frame_post_draw
	get_viewport().get_texture().get_image().save_png("/tmp/r_%s.png" % name_)
	get_tree().quit()
