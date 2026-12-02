extends Node3D
# الأسطى - Hayy El Bashawat prototype

const HALF_LEN := 72.0
const MissionsScript = preload("res://missions.gd")
var boot_stage := ""
var boot_prev := ""
var font: Font
var font_b: Font
var player: CharacterBody3D
var pmodel: Node3D
var pap: AnimationPlayer
var cam: Camera3D
var hud: Control
var cam_yaw := 0.0
var cam_pitch := 0.30
var stick_id := -1
var stick_origin := Vector2.ZERO
var stick_pos := Vector2.ZERO
var stick_vec := Vector2.ZERO
var look_id := -1
var run_toggle := false
var attack_t := 0.0
var hit_t := -1.0
var health := 100.0
var heat := 0.0
var stars := 0
var heat_decay := 0.0
var busted_t := 0.0
var npcs: Array = []
var traffic: Array = []
var cops: Array = []
var rng := RandomNumberGenerator.new()
var shot := ""
var shot_t := 0.0
var cur_anim := ""
var walk_ticks := 0

func _ready() -> void:
	set_process(false)
	set_physics_process(false)
	_boot_read_prev()
	_boot("render-%s-%s" % [RenderingServer.get_current_rendering_method(), RenderingServer.get_current_rendering_driver_name()])
	_boot("start")
	await get_tree().process_frame
	rng.seed = 7
	font = load("res://assets/f/kufi.ttf")
	font_b = load("res://assets/f/kufi_b.ttf")
	if font == null:
		font = ThemeDB.fallback_font
	if font_b == null:
		font_b = font
	_boot("fonts")
	await get_tree().process_frame
	_env()
	_street()
	await get_tree().process_frame
	await _landmarks()
	_boot("lm-done")
	await get_tree().process_frame
	RenderingServer.force_draw()
	_boot("world")
	await get_tree().process_frame
	_player()
	await get_tree().process_frame
	_npcs()
	await get_tree().process_frame
	_boss()
	await get_tree().process_frame
	await _traffic()
	_venues()
	_map_pins()
	_lionshot()
	await get_tree().process_frame
	_boot("actors")
	_audio()
	load_game()
	_boot("save")
	await get_tree().process_frame
	job_test = OS.get_environment("JOBTEST") != ""
	if OS.get_environment("WORKSHOT") != "":
		if player != null:
			player.position = Vector3(-4.6, 0.16, -33.0)
	if OS.get_environment("JOBSHOT") != "" or job_test:
		job_start()
		if player != null:
			player.position = Vector3(3.0, 0.16, -16.0)
	_hud()
	_boot("hud")
	await get_tree().process_frame
	missions = MissionsScript.new()
	missions.set("m", self)
	add_child(missions)
	missions.call("setup")
	_boot("missions")
	await get_tree().process_frame
	_vignette()
	_boot("ready-done")
	set_process(true)
	set_physics_process(true)
	if OS.get_environment("MEMDUMP") != "":
		_memdump()
	perf_on = OS.get_environment("PERF") != ""
	if OS.get_environment("DRVDBG") != "":
		_drv_probe()
	if OS.get_environment("SHOTADHAN") != "":
		play_adhan()
	if OS.get_environment("TOD") != "":
		tod = clampf(float(OS.get_environment("TOD")), 0.0, 1.0)
		tod_fixed = true
		_tod_apply()
	if OS.get_environment("SHOT") != "":
		title_on = OS.get_environment("SHOTTITLE") != ""
	shot = OS.get_environment("SHOT")
	if OS.get_environment("MAPSHOT") != "":
		cam.far = 4000.0
		envr.fog_density = 0.0
		if hud != null:
			hud.visible = false
	if shot != "":
		var p := shot.split(",")
		cam.position = Vector3(float(p[0]), float(p[1]), float(p[2]))
		cam.look_at(Vector3(float(p[3]), float(p[4]), float(p[5])))
		if OS.get_environment("SHOTFOV") != "":
			cam.fov = float(OS.get_environment("SHOTFOV"))
			var ol := OmniLight3D.new()
			ol.position = cam.position + Vector3(0.3, 0.3, 0.5)
			ol.omni_range = 6.0
			ol.light_energy = 2.2
			add_child(ol)
		var act := OS.get_environment("SHOTACT")
		if act == "sit":
			for v2 in venues:
				if v2["kind"] == "cafe":
					sit_down(v2["seats"][1])
		if act == "drvcheck":
			pmodel.visible = false
			player.position = Vector3(0, 0, 40)
			var kinds2 := ["taxi", "microbus", "tuktuk", "sedan", "hatch", "compact", "police"]
			if OS.get_environment("DRVSLICE") == "b":
				kinds2 = ["hatch", "compact", "police"]
			elif OS.get_environment("DRVSLICE") == "a":
				kinds2 = ["taxi", "microbus", "tuktuk", "sedan"]
			var cc: Array = []
			for kk2 in kinds2.size():
				var v2: Node3D = make_car(kinds2[kk2], _paint_for(kinds2[kk2], kk2))
				v2.position = Vector3(0, 0, 300 + kk2 * 14)
				v2.rotation.y = PI
				add_child(v2)
				_fit_driver(v2)
				cc.append(v2)
			await get_tree().process_frame
			await get_tree().process_frame
			for kk3 in cc.size():
				var v3: Node3D = cc[kk3]
				var bp: Vector3 = v3.position
				var ang := [[Vector3(-4.0, 1.15, 0.3), "left"], [Vector3(4.0, 1.15, 0.3), "right"], [Vector3(0.2, 1.25, -5.2), "front"]]
				for a in ang:
					cam.position = bp + a[0]
					cam.look_at(bp + Vector3(0, 1.0, 0.2))
					await RenderingServer.frame_post_draw
					var img := get_viewport().get_texture().get_image()
					img.save_png("/tmp/drv_%s_%s.png" % [kinds2[kk3], a[1]])
			get_tree().quit()
		if act == "hands":
			pmodel.visible = false
			player.position = Vector3(0, 0, 40)
			var hk := OS.get_environment("HANDSKIND")
			if hk == "":
				hk = "compact"
			var hv := make_car(hk, _paint_for(hk, 0))
			hv.position = Vector3(0, 0, 300)
			hv.rotation.y = PI
			add_child(hv)
			_fit_driver(hv)
			await get_tree().process_frame
			await get_tree().process_frame
			var dvh: Node3D = hv.get_meta("driver", null)
			var skh: Skeleton3D = dvh.find_child("Skeleton3D", true, false)
			var hbi := _head_bone(skh)
			var H: Vector3 = skh.to_global(skh.get_bone_global_pose(hbi).origin)
			var b := hv.global_transform.basis
			for hb3 in skh.get_bone_count():
				var bn3 := skh.get_bone_name(hb3)
				if bn3.ends_with("RightHand") or bn3.ends_with("RightForeArm"):
					var hp3: Vector3 = hv.to_local(skh.to_global(skh.get_bone_global_pose(hb3).origin))
					print("HAND ", bn3, " x=%.2f y=%.2f z=%.2f" % [hp3.x, hp3.y, hp3.z])
			print("HEADY ", hv.to_local(H).y, " headz=", hv.to_local(H).z)
			var mode := OS.get_environment("HANDSMODE")
			if mode == "inside":
				cam.position = H + b * Vector3(-0.42, 0.20, 0.05)
				cam.look_at(H + b * Vector3(0.04, -0.30, 0.46), Vector3.UP)
				cam.fov = 72
			else:
				var msum := Vector3.ZERO
				var mn := 0
				for hb4 in skh.get_bone_count():
					if String(skh.get_bone_name(hb4)).ends_with("Hand"):
						msum += skh.to_global(skh.get_bone_global_pose(hb4).origin)
						mn += 1
				var M: Vector3 = msum / float(max(1, mn))
				var fwd := M - H
				fwd.y = 0.0
				fwd = fwd.normalized()
				var rgt := fwd.cross(Vector3.UP).normalized()
				cam.position = M + fwd * 1.55 + Vector3.UP * 0.11 + rgt * 0.12
				cam.look_at(M, Vector3.UP)
				cam.fov = 62
				print("CAM loc x=%.2f y=%.2f z=%.2f  M x=%.2f y=%.2f z=%.2f" % [hv.to_local(cam.position).x, hv.to_local(cam.position).y, hv.to_local(cam.position).z, hv.to_local(M).x, hv.to_local(M).y, hv.to_local(M).z])
			await RenderingServer.frame_post_draw
			var himg := get_viewport().get_texture().get_image()
			himg.save_png("/tmp/shot_hands.png")
			get_tree().quit()
		if act == "cars":
			pmodel.visible = false
			player.position = Vector3(0, 0, 40)
			var lineup := ["taxi", "microbus", "tuktuk", "sedan", "police"]
			for kk in lineup.size():
				var v: Node3D = make_car(lineup[kk], _paint_for(lineup[kk], kk))
				v.position = Vector3(4.8 - kk * 2.4, 0, 64.0)
				v.rotation.y = PI
				add_child(v)
				_fit_driver(v)
		if act == "phone":
			phone_open = true
			if OS.get_environment("SHOTPAGE") != "":
				phone_page = OS.get_environment("SHOTPAGE")
		if act == "snap":
			phone_open = true
			phone_page = "camera"
			await take_photo()
		if act == "taxi":
			call_taxi(0)
			if OS.get_environment("SHOTTAXIZ") != "" and taxi_car != null:
				taxi_car.position = Vector3(-3.2, 0, float(OS.get_environment("SHOTTAXIZ")))
		if act == "punch": start_attack("Punch")
		if act == "kick": start_attack("Kick")
		if act == "fight":
			fight_t = 999.0
			player.position = Vector3(2, 0.05, 55)
			var k := 0
			for n in npcs:
				if k < 9:
					n.position = Vector3(2 + sin(k * 0.7) * 3.5, 0.16, 55 + cos(k * 0.7) * 3.5)
					n.set_meta("st", "watch")
					n.set_meta("ring", k * 0.7)
					n.set_meta("rad", 3.5)
					n.set_meta("wt", 99.0)
					n.rotation.y = atan2(2 - n.position.x, 55 - n.position.z)
					n.get_meta("ap").speed_scale = 0.0
				k += 1
			start_attack("Punch")
		if act == "lineup":
			player.position = Vector3(0.6, 0.05, 55)
			parked[0].position = Vector3(4.2, 0, 52.5)
			var k2 := 0
			for n in npcs:
				if k2 < 4:
					n.position = Vector3(-1.5 + k2 * 1.0, 0.16, 55)
					n.set_meta("st", "stand")
					n.rotation.y = PI
					n.get_meta("ap").speed_scale = 0.0
				k2 += 1
		if act == "wanted":
			stars = 3; heat = 3.0
		if act == "arrest":
			stars = 3
			heat = 3.0
			player.position = Vector3(0.3, 0.05, 46.4)
			player.rotation.y = 0.0
			pmodel.rotation.y = 0.0
			var pc: Node3D = make_car("police", Color(0.96, 0.96, 0.95))
			pc.position = Vector3(0.4, 0.0, 42.6)
			pc.rotation.y = deg_to_rad(-15.0)
			add_child(pc)
			parked.append(pc)
			await get_tree().process_frame
			await get_tree().process_frame
			begin_arrest()
			arrest_t = 9999.0

var perf_on := false
var sun: DirectionalLight3D
var envr: Environment
var sky_day: Sky
var sky_night: Sky
var tod := 0.33
var tod_fixed := false
var night_lights: Array = []
var adhan_p: AudioStreamPlayer
var adhan_done := false
var tod_clock: Label
var title_on := true
var phone_open := false
var phone_page := ""
var photo_n := 0
var photo_tex: Texture2D
var taxi_car: Node3D
var taxi_state := ""
var map_pins: Array = []
var perf_f := 0
var cartest_done := false
var music_test_on := false
var signdump_done := false
var pursuit_test_on := false
var pursuit_test_t := 0
var pursuit_clear_t := 0
var expl_shot_a := false
var expl_shot_c := false
var perf_acc := 0.0

func _process(delta: float) -> void:
	if OS.get_environment("WORKBUY") != "" and not workbuy_done and Time.get_ticks_msec() > 1500:
		workbuy_done = true
		if player != null:
			player.position = Vector3(-4.6, 0.16, -33.0)
		update_prompt()
		print("WORKBUY prompt=[", prompt, "] kind=[", prompt_kind, "] cash=", cash)
		do_action()
		print("WORKBUY after cash=", cash, " engine=", up_engine)
		update_prompt()
		print("WORKBUY next=[", prompt, "] kind=[", prompt_kind, "]")
	if mus_calm != null and mus_chase != null:
		var calm_t: float = -26.0
		var chase_t: float = -80.0
		if title_on:
			calm_t = -22.0
		if stars > 0:
			calm_t = -80.0
			chase_t = -21.0 if mode == "car" else -23.0
		if dead_t > 0.0 or arrested:
			calm_t = -34.0
			chase_t = -80.0
		mus_calm.volume_db = move_toward(mus_calm.volume_db, calm_t, delta * 18.0)
		mus_chase.volume_db = move_toward(mus_chase.volume_db, chase_t, delta * 18.0)
		if OS.get_environment("MUSICTEST") != "":
			mus_log_t += delta
			if mus_log_t > 1.0:
				mus_log_t = 0.0
				print("MUSIC stars=", stars, " calm_db=", snappedf(mus_calm.volume_db, 0.1), " chase_db=", snappedf(mus_chase.volume_db, 0.1), " calm_playing=", mus_calm.playing, " chase_playing=", mus_chase.playing)
	if hitstop_until > 0 and Time.get_ticks_msec() > hitstop_until:
		hitstop_until = 0
		Engine.time_scale = 1.0
	if stars_flash_t > 0.0:
		stars_flash_t = maxf(0.0, stars_flash_t - delta)
	if OS.get_environment("SIGNDUMP") != "" and not signdump_done and Time.get_ticks_msec() > 1200:
		signdump_done = true
		var found := 0
		for nd in get_children():
			_dump_signs(nd, found)
		print("SIGNDUMP done")
	if OS.get_environment("MUSICTEST") != "":
		title_on = false
		if Time.get_ticks_msec() > 6000 and stars == 0 and not music_test_on:
			music_test_on = true
			stars = 2
			heat = 2.0
			print("MUSICTEST stars up")
		if Time.get_ticks_msec() > 14000 and music_test_on and stars > 0:
			stars = 0
			heat = 0.0
			print("MUSICTEST stars cleared")
	if OS.get_environment("PURSUITTEST") != "" and Time.get_ticks_msec() > 1200:
		if not pursuit_test_on:
			pursuit_test_on = true
			stars = 3
			heat = 3.0
			pursuit_test_t = Time.get_ticks_msec() + 200
			pursuit_clear_t = Time.get_ticks_msec() + 11000
			print("PURSUITTEST set stars=3 clear_at=", pursuit_clear_t)
		elif Time.get_ticks_msec() > pursuit_clear_t and stars > 0:
			heat = 0.0
			stars = 0
			print("PURSUITTEST cleared stars")
		elif Time.get_ticks_msec() > pursuit_test_t:
			pursuit_test_t = Time.get_ticks_msec() + 800
			var nearest := 999.0
			var roles := ""
			for c3 in cops:
				if is_instance_valid(c3):
					var dd3: float = c3.position.distance_to(player.position)
					nearest = minf(nearest, dd3)
					roles += "%s:%s:%.1f " % [c3.name, c3.get_meta("role", "?"), dd3]
			print("PURSUITTEST t=%d stars=%d cops=%d nearest=%.1f  %s" % [Time.get_ticks_msec(), stars, cops.size(), nearest, roles])
	if OS.get_environment("CARTEST") != "" and not cartest_done and Time.get_ticks_msec() > 1600:
		cartest_done = true
		var pc3 = null
		for pcc in parked:
			if is_instance_valid(pcc) and not bool(pcc.get_meta("blown", false)):
				pc3 = pcc
				break
		if pc3 != null:
			enter_car(pc3)
			await get_tree().process_frame
			print("CARTEST entered mode=", mode, " car=", pc3.name)
			pc3.set_meta("hp", 0.0)
			_car_hp_fx(pc3)
			await get_tree().process_frame
			print("CARTEST after blast mode=", mode, " hp=", health, " car_visible=", pc3.visible, " blown=", pc3.get_meta("blown", false))
	if OS.get_environment("VOICETEST") != "" and not voice_test_done and Time.get_ticks_msec() > 2000:
		voice_test_done = true
		if npcs.size() > 0:
			var vn = npcs[0]
			player.position = vn.position + Vector3(0, 0.16, 1.2)
			pmodel.rotation.y = atan2(vn.position.x - player.position.x, vn.position.z - player.position.z)
			do_hit()
			print("VOICETEST punch fired")
		stars = 2
		heat = 3.0
		print("VOICETEST stars=", stars)
	if OS.get_environment("VENDTEST") != "" and Time.get_ticks_msec() > 1500:
		if player != null:
			player.position = Vector3(3.0, 0.16, -14.0)
	if OS.get_environment("TAXITEST") != "" and not taxi_ride and Time.get_ticks_msec() > 2500:
		if taxi_car == null or not is_instance_valid(taxi_car):
			call_taxi(0)
		elif taxi_state == "arrived" and mode == "foot":
			enter_car(taxi_car)
	if job_test:
		if job_stage == 0 and job_i == 0 and job_next_t == 0:
			job_start()
			job_next_t = Time.get_ticks_msec() + 400
		elif job_stage == 1 and Time.get_ticks_msec() > job_next_t:
			print("JOBTEST arrive i=%d target=%s cash=%d" % [job_i, job_label, cash])
			player.position = Vector3(job_target.x, 0.16, job_target.z)
			job_next_t = Time.get_ticks_msec() + 900
	_tod_update(delta)
	_update_clock()
	siren_t += delta
	var ph: float = fmod(siren_t, 0.5) / 0.5
	for pc2 in police_cars:
		if not is_instance_valid(pc2):
			continue
		var rl2 = pc2.get_meta("rl", null)
		var bl3 = pc2.get_meta("bl", null)
		if rl2 != null and bl3 != null:
			var kk: float = 4.5 * (0.45 + 0.55 * float(tod > 0.6))
			rl2.light_energy = kk * (0.15 + 0.85 * (1.0 - ph))
			bl3.light_energy = kk * (0.15 + 0.85 * ph)
	if not perf_on:
		return
	perf_f += 1
	if perf_f > 8 and perf_f <= 48:
		perf_acc += delta
	if perf_f == 48:
		var draws := int(Performance.get_monitor(Performance.RENDER_TOTAL_DRAW_CALLS_IN_FRAME))
		var objs := int(Performance.get_monitor(Performance.RENDER_TOTAL_OBJECTS_IN_FRAME))
		var prims := int(Performance.get_monitor(Performance.RENDER_TOTAL_PRIMITIVES_IN_FRAME))
		print("PERF avg_ms=", snappedf(perf_acc / 40.0 * 1000.0, 0.1), " draws=", draws, " objs=", objs, " prims=", prims, " fps=", snappedf(40.0 / perf_acc, 0.1))
		get_tree().quit()

func _lionshot() -> void:
	if OS.get_environment("LIONSHOT") == "":
		return
	var ps := load("res://assets/models/lion_statue.glb")
	if ps == null:
		print("LIONSHOT load failed")
		return
	var n = ps.instantiate()
	n.position = Vector3(126.0, 0.2, -78.0)
	n.scale = Vector3(2.5, 2.5, 2.5)
	n.rotation_degrees = Vector3(0, 145, 0)
	add_child(n)
	var bronze := StandardMaterial3D.new()
	bronze.albedo_color = Color(0.13, 0.15, 0.12)
	bronze.metallic = 0.55
	bronze.roughness = 0.58
	for mi in n.find_children("*", "MeshInstance3D", true, false):
		(mi as MeshInstance3D).material_override = bronze
	print("LIONSHOT placed")

func _env() -> void:
	var e := Environment.new()
	e.background_mode = Environment.BG_SKY
	var sky := Sky.new()
	var hdri := load("res://assets/sky/aristea_1k.hdr")
	if hdri != null:
		var sh: Shader = load("res://assets/sky/panorama_sky.gdshader")
		if sh != null:
			var sm2 := ShaderMaterial.new()
			sm2.shader = sh
			sm2.set_shader_parameter("panorama", hdri)
			sky.sky_material = sm2
		else:
			var pm := PanoramaSkyMaterial.new()
			pm.panorama = hdri
			sky.sky_material = pm
	else:
		var sm := ProceduralSkyMaterial.new()
		sm.sky_top_color = Color(0.55, 0.68, 0.82)
		sm.sky_horizon_color = Color(0.9, 0.82, 0.68)
		sm.ground_horizon_color = Color(0.85, 0.75, 0.6)
		sm.ground_bottom_color = Color(0.55, 0.47, 0.37)
		sm.sun_angle_max = 12.0
		sm.sun_curve = 0.12
		sky.sky_material = sm
	e.sky = sky
	e.ambient_light_source = Environment.AMBIENT_SOURCE_SKY
	e.ambient_light_energy = 0.66
	e.tonemap_mode = Environment.TONE_MAPPER_FILMIC
	e.fog_enabled = true
	e.fog_light_color = Color(0.88, 0.8, 0.66)
	e.fog_density = 0.0035
	e.fog_sky_affect = 0.0
	if OS.get_environment("FOGDENS") != "":
		e.fog_density = float(OS.get_environment("FOGDENS"))
	if OS.get_environment("AMBIENT") != "":
		e.ambient_light_energy = float(OS.get_environment("AMBIENT"))
	var we := WorldEnvironment.new()
	we.environment = e
	add_child(we)
	envr = e
	sky_day = sky
	var nsky := Sky.new()
	var nsm := ProceduralSkyMaterial.new()
	nsm.sky_top_color = Color(0.03, 0.05, 0.11)
	nsm.sky_horizon_color = Color(0.11, 0.13, 0.2)
	nsm.ground_horizon_color = Color(0.08, 0.09, 0.13)
	nsm.ground_bottom_color = Color(0.02, 0.02, 0.04)
	nsm.sun_angle_max = 0.0
	nsky.sky_material = nsm
	sky_night = nsky
	var sun := DirectionalLight3D.new()
	sun.rotation_degrees = Vector3(-48, -28, 0)
	sun.light_color = Color(1, 0.92, 0.78)
	sun.light_energy = 0.88
	sun.shadow_enabled = true
	sun.directional_shadow_max_distance = 40.0
	sun.shadow_blur = 1.6
	sun.shadow_bias = 0.03
	sun.shadow_opacity = 0.75
	add_child(sun)
	self.sun = sun
	_tod_apply()

func _tod_apply() -> void:
	if sun == null or envr == null:
		return
	var elev := sin((tod - 0.25) * TAU)
	var day := clampf(elev * 1.8 + 0.30, 0.0, 1.0)
	var dusk := clampf(1.0 - absf(elev) * 5.0, 0.0, 1.0)
	var night := clampf(-elev * 2.2, 0.0, 1.0)
	sun.rotation_degrees = Vector3(-lerpf(6.0, 66.0, clampf(elev, 0.0, 1.0)), -28.0 - 55.0 * (tod - 0.5), 0.0)
	var c_day := Color(1, 0.92, 0.78)
	var c_dusk := Color(1, 0.55, 0.26)
	var c_night := Color(0.55, 0.66, 0.92)
	var col := c_day.lerp(c_dusk, dusk).lerp(c_night, night)
	sun.light_color = col
	sun.light_energy = lerpf(0.26, 0.88, day)
	envr.ambient_light_energy = lerpf(0.50, 0.66, day)
	envr.fog_light_color = Color(0.88, 0.8, 0.66).lerp(Color(0.9, 0.5, 0.3), dusk).lerp(Color(0.09, 0.11, 0.17), night)
	envr.fog_density = lerpf(0.0035, 0.0050, night)
	envr.sky = sky_night if night > 0.45 else sky_day
	for l2 in night_lights:
		var ln: OmniLight3D = l2
		ln.light_energy = lerpf(0.0, ln.get_meta("e", 1.2), clampf(1.0 - day * 1.6, 0.0, 1.0))

func _tod_update(dt: float) -> void:
	if tod_fixed:
		return
	var before := tod
	tod = fmod(tod + dt / 900.0, 1.0)
	if absf(tod - before) > 0.0004:
		_tod_apply()
		if not adhan_done and before < 0.74 and tod >= 0.74:
			adhan_done = true
			play_adhan()
		elif tod < 0.5:
			adhan_done = false

func play_adhan() -> void:
	if adhan_p == null:
		adhan_p = AudioStreamPlayer.new()
		adhan_p.stream = _stream("adhan", false)
		adhan_p.volume_db = -6.0
		add_child(adhan_p)
	adhan_p.play()
	toast("الأذان — المغرب")

func add_night_light(pos: Vector3, col: Color, energy: float, rng := 7.0) -> void:
	var o := OmniLight3D.new()
	o.position = pos
	o.light_color = col
	o.omni_range = rng
	o.light_energy = 0.0
	o.set_meta("e", energy)
	add_child(o)
	night_lights.append(o)

func mat_color(c: Color, rough := 0.9) -> StandardMaterial3D:
	var m := StandardMaterial3D.new()
	m.albedo_color = c
	m.roughness = rough
	return m

func box(parent: Node, pos: Vector3, size: Vector3, c: Color, collide := false) -> MeshInstance3D:
	var mi := MeshInstance3D.new()
	var bm := BoxMesh.new()
	bm.size = size
	mi.mesh = bm
	mi.material_override = mat_color(c)
	mi.position = pos
	parent.add_child(mi)
	if collide:
		var sb := StaticBody3D.new()
		var cs := CollisionShape3D.new()
		var bs := BoxShape3D.new()
		bs.size = size
		cs.shape = bs
		sb.add_child(cs)
		mi.add_child(sb)
	return mi

func make_facade(wall: Color, trim: Color, shutter: Color, seed_: int) -> ImageTexture:
	var W := 256
	var H := 128
	var img := Image.create(W, H, false, Image.FORMAT_RGB8)
	img.fill(wall)
	var r := RandomNumberGenerator.new()
	r.seed = seed_
	for i in 500:
		var x := r.randi() % W
		var y := r.randi() % H
		img.fill_rect(Rect2i(x, y, r.randi_range(2, 16), r.randi_range(1, 5)), wall.darkened(r.randf_range(0.03, 0.12)))
	img.fill_rect(Rect2i(0, H - 14, W, 14), trim)
	img.fill_rect(Rect2i(0, H - 14, W, 3), trim.darkened(0.35))
	for k in 2:
		var wx := 28 + k * 128
		img.fill_rect(Rect2i(wx - 3, 10, 62, 88), trim.lightened(0.15))
		img.fill_rect(Rect2i(wx, 13, 56, 82), Color(0.06, 0.08, 0.09))
		var v := r.randi() % 4
		if v == 0:
			var yy := 13
			while yy < 93:
				img.fill_rect(Rect2i(wx, yy, 56, 4), shutter)
				yy += 7
		elif v == 1:
			img.fill_rect(Rect2i(wx, 13, 26, 82), shutter.darkened(0.1))
			img.fill_rect(Rect2i(wx + 30, 13, 24, 46), Color(0.86, 0.83, 0.76))
		elif v == 2:
			img.fill_rect(Rect2i(wx, 13, 56, 82), Color(0.28, 0.36, 0.44))
			img.fill_rect(Rect2i(wx, 13, 56, 20), Color(0.5, 0.6, 0.68))
		else:
			img.fill_rect(Rect2i(wx, 13, 56, 82), Color(0.12, 0.1, 0.08))
			img.fill_rect(Rect2i(wx + 8, 60, 22, 30), Color(0.55, 0.2, 0.15))
		var bx := wx - 8
		img.fill_rect(Rect2i(bx, H - 36, 72, 3), Color(0.1, 0.1, 0.1))
		for q in 9:
			img.fill_rect(Rect2i(bx + q * 8 + 2, H - 33, 2, 19), Color(0.1, 0.1, 0.1))
		if r.randi() % 3 == 0:
			img.fill_rect(Rect2i(wx + 62, 28, 22, 18), Color(0.8, 0.8, 0.78))
			img.fill_rect(Rect2i(wx + 64, 34, 18, 3), Color(0.4, 0.4, 0.4))
	img.generate_mipmaps()
	return ImageTexture.create_from_image(img)

func make_shop(open: bool, c: Color, seed_: int) -> ImageTexture:
	var W := 256
	var H := 128
	var img := Image.create(W, H, false, Image.FORMAT_RGB8)
	var r := RandomNumberGenerator.new()
	r.seed = seed_
	if open:
		img.fill(Color(0.06, 0.05, 0.04))
		img.fill_rect(Rect2i(10, 12, 236, 116), Color(0.19, 0.15, 0.11))
		for s in 5:
			img.fill_rect(Rect2i(14, 18 + s * 20, 228, 3), Color(0.10, 0.075, 0.055))
			for i in 18:
				img.fill_rect(Rect2i(18 + i * 12, 6 + s * 20 + 12, 8, 8), Color.from_hsv(r.randf(), 0.3, r.randf_range(0.22, 0.4)))
		# ceiling light strip + door void so it reads as an entrance
		img.fill_rect(Rect2i(96, 4, 64, 6), Color(0.85, 0.72, 0.5))
		img.fill_rect(Rect2i(24, 60, 40, 68), Color(0.03, 0.03, 0.03))
	else:
		# procedural louvred shutter: slats, a highlight per slat, rust streaks
		img.fill(Color(0.45, 0.46, 0.47))
		for yy in range(0, H, 6):
			img.fill_rect(Rect2i(0, yy, W, 2), Color(0.3, 0.31, 0.32))
			img.fill_rect(Rect2i(0, yy + 2, W, 1), Color(0.56, 0.57, 0.57))
		for i in 70:
			var rx := r.randi() % W
			var ry := r.randi() % H
			img.fill_rect(Rect2i(rx, ry, r.randi_range(1, 4), r.randi_range(3, 14)), Color(0.34, 0.26, 0.18).darkened(r.randf_range(0.0, 0.25)))
		img.fill_rect(Rect2i(0, 0, W, 8), c.darkened(0.5))
	img.generate_mipmaps()
	return ImageTexture.create_from_image(img)

func make_asphalt() -> ImageTexture:
	var oi := Image.create(256, 256, false, Image.FORMAT_RGB8)
	oi.fill(Color(0.19, 0.19, 0.20))
	var r2 := RandomNumberGenerator.new()
	r2.seed = 313
	# aggregate patches, wrapped so the tile repeats without a seam
	for i in 260:
		var cx := r2.randi() % 256
		var cy := r2.randi() % 256
		var cr := r2.randi_range(3, 11)
		var g := r2.randf_range(-0.05, 0.06)
		for yy in range(cy - cr, cy + cr):
			for xx in range(cx - cr, cx + cr):
				var dx := float(xx - cx)
				var dy := float(yy - cy)
				if dx * dx + dy * dy < float(cr * cr):
					var px := oi.get_pixel(posmod(xx, 256), posmod(yy, 256))
					oi.set_pixel(posmod(xx, 256), posmod(yy, 256), Color(clampf(px.r + g, 0, 1), clampf(px.g + g, 0, 1), clampf(px.b + g, 0, 1)))
	for i in 3200:
		var v := r2.randf_range(0.14, 0.34)
		oi.set_pixel(r2.randi() % 256, r2.randi() % 256, Color(v, v, v * 1.02))
	oi.fill_rect(Rect2i(124, 0, 8, 120), Color(0.85, 0.85, 0.8))
	oi.generate_mipmaps()
	return ImageTexture.create_from_image(oi)

var plaster_tex: Texture2D
var shutter_tex: Texture2D
var facade_tex: Texture2D

func quad_front(parent: Node, pos: Vector3, size: Vector2, tex: Texture2D, uv: Vector2, rot_y: float, detail := false, uv_off := 0.0) -> MeshInstance3D:
	var mi := MeshInstance3D.new()
	var qm := QuadMesh.new()
	qm.size = size
	mi.mesh = qm
	var m := StandardMaterial3D.new()
	m.albedo_texture = tex
	m.uv1_scale = Vector3(uv.x, uv.y, 1)
	m.uv1_offset = Vector3(uv_off, 0, 0)
	m.roughness = 0.95
	m.texture_filter = BaseMaterial3D.TEXTURE_FILTER_LINEAR_WITH_MIPMAPS
	if detail and OS.get_environment("NOTEX") == "":
		if plaster_tex == null:
			plaster_tex = make_plaster()
		m.detail_enabled = true
		m.detail_albedo = plaster_tex
		m.detail_blend_mode = BaseMaterial3D.BLEND_MODE_MUL
		m.detail_uv_layer = BaseMaterial3D.DETAIL_UV_1
	mi.material_override = m
	mi.position = pos
	mi.rotation.y = rot_y
	parent.add_child(mi)
	return mi

func _dump_signs(nd: Node, n: int) -> void:
	if nd is Label3D:
		var l2: Label3D = nd
		var tw2: float = l2.font.get_string_size(l2.text, HORIZONTAL_ALIGNMENT_LEFT, -1, l2.font_size).x * l2.pixel_size
		var th2: float = float(l2.font_size) * l2.pixel_size
		print("SIGN text=[", l2.text, "] w=%.2f h=%.2f m pos=" % [tw2, th2], l2.global_position, " px=", l2.pixel_size, " parent=", l2.get_parent().name)
	for ch in nd.get_children():
		_dump_signs(ch, n)

const SIGN_FILES := ["sign_bakala_amana", "sign_pharmacy_shifa", "sign_bakery_saada", "sign_koshary_tahrir", "sign_butcher_mahmoud", "sign_halwany_sham", "sign_barber_basha", "sign_mobiles_saqr", "sign_foul_tameya", "sign_sugarcane", "sign_bookshop_nour", "sign_clothes_basha"]
var sign_tex_cache := {}

func sign_tex(name: String) -> Texture2D:
	if not sign_tex_cache.has(name):
		sign_tex_cache[name] = load("res://assets/signs/%s.png" % name)
	return sign_tex_cache[name]

# A real signboard: art quad at the picture's own aspect ratio (never stretched) on a thin slab.
# If width would exceed max_w, height and width shrink together.
func make_sign_board(parent: Node, name: String, pos: Vector3, rot_y: float, height: float, max_w: float, edge: Color) -> Node3D:
	var tex: Texture2D = sign_tex(name)
	var ratio: float = float(tex.get_width()) / float(tex.get_height())
	var h: float = height
	var w: float = h * ratio
	if w > max_w:
		w = max_w
		h = w / ratio
	var root3 := Node3D.new()
	root3.position = pos
	root3.rotation.y = rot_y
	parent.add_child(root3)
	var slab := MeshInstance3D.new()
	var bm := BoxMesh.new()
	bm.size = Vector3(w + 0.08, h + 0.08, 0.14)
	slab.mesh = bm
	var sm := StandardMaterial3D.new()
	sm.albedo_color = edge
	sm.roughness = 0.9
	slab.material_override = sm
	slab.position = Vector3(0, 0, -0.06)
	root3.add_child(slab)
	var q := MeshInstance3D.new()
	var qm := QuadMesh.new()
	qm.size = Vector2(w, h)
	q.mesh = qm
	var m := StandardMaterial3D.new()
	m.albedo_texture = tex
	m.roughness = 0.85
	m.texture_filter = BaseMaterial3D.TEXTURE_FILTER_LINEAR_WITH_MIPMAPS_ANISOTROPIC
	q.material_override = m
	q.position = Vector3(0, 0, 0.012)
	root3.add_child(q)
	root3.set_meta("sign_w", w)
	root3.set_meta("sign_h", h)
	return root3

func cairo_bold() -> Font:
	var fv := FontVariation.new()
	fv.base_font = load("res://assets/f/cairo.ttf")
	fv.variation_opentype = {"wght": 700}
	return fv

func amiri_bold() -> Font:
	return load("res://assets/f/amiri_b.ttf")

func label3d(parent: Node, text: String, pos: Vector3, rot_y: float, px: float, col: Color, fnt: Font = null) -> Label3D:
	var l := Label3D.new()
	l.text = text
	l.font = fnt if fnt != null else font_b
	l.font_size = 96
	l.pixel_size = px
	l.modulate = col
	l.outline_size = 10
	l.outline_modulate = Color(0, 0, 0, 0.9)
	l.position = pos
	l.rotation.y = rot_y
	l.double_sided = false
	l.language = "ar"
	l.text_direction = TextServer.DIRECTION_RTL
	l.width = 5000.0
	parent.add_child(l)
	return l

func _vignette() -> void:
	var cl := CanvasLayer.new()
	cl.layer = 5
	add_child(cl)
	var tr := TextureRect.new()
	var g := Gradient.new()
	g.set_color(0, Color(0, 0, 0, 0.0))
	g.set_color(1, Color(0, 0, 0, 0.40))
	var gt := GradientTexture2D.new()
	gt.gradient = g
	gt.fill = GradientTexture2D.FILL_RADIAL
	gt.fill_from = Vector2(0.5, 0.5)
	gt.fill_to = Vector2(1.02, 0.78)
	gt.width = 256
	gt.height = 144
	tr.texture = gt
	tr.set_anchors_preset(Control.PRESET_FULL_RECT)
	tr.stretch_mode = TextureRect.STRETCH_SCALE
	tr.mouse_filter = Control.MOUSE_FILTER_IGNORE
	cl.add_child(tr)

var probe_cars: Array = []

func _drv_probe() -> void:
	var kinds := ["taxi", "microbus", "tuktuk", "sedan", "hatch", "compact", "police"]
	for k in kinds:
		var c: Node3D = make_car(k, Color(0.9, 0.9, 0.9))
		c.position = Vector3(0, 0, 200)
		add_child(c)
		_fit_driver(c)
		probe_cars.append(c)
	for f in 3:
		await get_tree().process_frame
	for c in probe_cars:
		var m: Node3D = c.get_child(0)
		var ab := _local_aabb(m)
		var roof := ab.size.y
		var line := "DRV %s roof=%.2f len=%.2f wid=%.2f" % [c.get_meta("kind"), roof, ab.size.z, ab.size.x]
		for dv in c.find_children("*", "Skeleton3D", true, false):
			var sk: Skeleton3D = dv
			var hb := -1
			for i in sk.get_bone_count():
				var bn := sk.get_bone_name(i)
				if bn == "Head" or bn.ends_with("_Head") or bn.ends_with(":Head"):
					hb = i
					break
			if hb < 0:
				continue
			var hp: Vector3 = c.to_local(sk.to_global(sk.get_bone_global_pose(hb).origin))
			line += " | %s head=(%.2f,%.2f,%.2f)" % [sk.get_parent().name, hp.x, hp.y, hp.z]
		print(line)
	get_tree().quit()

func _street() -> void:
	_boot("in-street")
	var root := Node3D.new()
	root.name = "Street"
	add_child(root)
	# ground
	var gb := StaticBody3D.new()
	var gcs := CollisionShape3D.new()
	var gbs := BoxShape3D.new()
	gbs.size = Vector3(80, 1, 200)
	gcs.shape = gbs
	gcs.position = Vector3(0, -0.5, 0)
	gb.add_child(gcs)
	root.add_child(gb)
	var road := MeshInstance3D.new()
	var pm := PlaneMesh.new()
	pm.size = Vector2(12, HALF_LEN * 2 + 10)
	road.mesh = pm
	var rm := StandardMaterial3D.new()
	rm.albedo_texture = make_asphalt()
	rm.uv1_scale = Vector3(2, 30, 1)
	rm.roughness = 1.0
	rm.albedo_color = Color(0.55, 0.55, 0.57)
	road.material_override = rm
	root.add_child(road)
	for s: int in [-1, 1]:
		box(root, Vector3(s * 7.5, 0.08, 0), Vector3(3.0, 0.16, HALF_LEN * 2 + 10), Color(0.66, 0.6, 0.5))
		box(root, Vector3(s * 6.05, 0.09, 0), Vector3(0.2, 0.18, HALF_LEN * 2 + 10), Color(0.7, 0.68, 0.62))
	# building palette: sha3bi ochre / beige / grey with brown trim
	var walls := [Color(0.82, 0.7, 0.5), Color(0.86, 0.78, 0.62), Color(0.72, 0.62, 0.5), Color(0.78, 0.66, 0.46), Color(0.7, 0.66, 0.6)]
	var trims := [Color(0.5, 0.34, 0.22), Color(0.42, 0.3, 0.2), Color(0.55, 0.4, 0.28)]
	var shut := [Color(0.18, 0.4, 0.32), Color(0.4, 0.26, 0.15), Color(0.2, 0.38, 0.5)]
	var names := ["بقالة الأمانة", "صيدلية الشفاء", "مخبز السعادة", "كشري التحرير", "جزارة الحاج محمود", "حلواني الشام", "حلاق الباشا", "موبايلات الصقر", "فول وطعمية", "عصير قصب", "مكتبة النور", "ملابس الباشا"]
	var scol := [Color(0.75, 0.12, 0.1), Color(0.12, 0.45, 0.25), Color(0.1, 0.3, 0.6), Color(0.85, 0.55, 0.05), Color(0.4, 0.15, 0.5)]
	var ni := 0
	for s: int in [-1, 1]:
		var z := -HALF_LEN
		var bi := 0
		while z < HALF_LEN:
			var w := rng.randf_range(11.0, 14.0)
			var floors := rng.randi_range(5, 9)
			var h := floors * 3.0 + 4.2
			var d := 12.0
			var cz := z + w / 2.0
			var wi := rng.randi() % walls.size()
			var ft: Texture2D = make_facade(walls[wi], trims[rng.randi() % trims.size()], shut[rng.randi() % shut.size()], rng.randi())
			var photo_fac := false
			var rot := PI / 2.0 if s < 0 else -PI / 2.0
			var fx := s * 9.0
			var body := box(root, Vector3(s * (9.0 + d / 2.0 + 0.02), h / 2.0, cz), Vector3(d, h, w), walls[wi].darkened(0.15), true)
			# upper facade
			quad_front(root, Vector3(fx - s * 0.0 + 0.0, 4.2 + (h - 4.2) / 2.0, cz), Vector2(w, h - 4.2), ft, (Vector2(w / 31.0, floors / 3.0) if photo_fac else Vector2(w / 6.0, floors)), rot, not photo_fac, (rng.randf() if photo_fac else 0.0))
			# shop front
			var open := rng.randf() < 0.65
			var st := make_shop(open, Color(0.4, 0.3, 0.2), rng.randi())
			quad_front(root, Vector3(fx - s * 0.02, 2.1, cz), Vector2(w, 4.2), st, (Vector2(w / 3.0, 1.0) if open else Vector2(w / 6.0, 1.4)), rot)
			if open:
				# doorway read: protruding frame, threshold step, warm shop light
				var dw := 2.1
				var dz := cz - w * 0.22
				for jz in [dz - dw / 2.0, dz + dw / 2.0]:
					box(root, Vector3(fx - s * 0.1, 1.15, jz), Vector3(0.22, 2.3, 0.16), Color(0.3, 0.24, 0.17))
				box(root, Vector3(fx - s * 0.1, 2.36, dz), Vector3(0.22, 0.18, dw + 0.16), Color(0.3, 0.24, 0.17))
				box(root, Vector3(fx - s * 0.22, 0.05, dz), Vector3(0.55, 0.1, dw + 0.2), Color(0.58, 0.56, 0.53))
				var shopl := OmniLight3D.new()
				shopl.light_color = Color(1.0, 0.84, 0.58)
				shopl.light_energy = 1.1
				shopl.omni_range = 3.6
				shopl.shadow_enabled = false
				shopl.position = Vector3(fx - s * 0.75, 2.9, cz)
				root.add_child(shopl)
			# sign
			var sc: Color = scol[rng.randi() % scol.size()]
			make_sign_board(root, SIGN_FILES[ni % SIGN_FILES.size()], Vector3(fx - s * 0.12, 4.95, cz), rot, 1.4, w * 0.92, sc.darkened(0.5))
			ni += 1
			# awning
			if open:
				var aw := box(root, Vector3(fx - s * 0.9, 3.6, cz), Vector3(1.8, 0.1, w * 0.9), Color.from_hsv(rng.randf(), 0.55, 0.75))
				aw.rotation.z = 0.3 * s
			# balconies slabs
			for fl in range(1, floors, 2):
				box(root, Vector3(fx - s * 0.5, 4.2 + fl * 3.0, cz), Vector3(1.0, 0.18, w * 0.85), trims[0].lightened(0.1))
			# roof clutter
			var roofy := h
			if rng.randf() < 0.5:
				box(root, Vector3(s * (9 + d / 2.0), roofy + 1.2, cz), Vector3(d - 1.0, 2.4, w - 1.0), Color(0.62, 0.3, 0.2))
				box(root, Vector3(s * (9 + d / 2.0), roofy + 2.5, cz), Vector3(d - 0.8, 0.2, w - 0.8), Color(0.5, 0.5, 0.48))
			for t in rng.randi_range(1, 3):
				var tank := MeshInstance3D.new()
				var cm := CylinderMesh.new()
				cm.top_radius = 0.7
				cm.bottom_radius = 0.7
				cm.height = 1.3
				tank.mesh = cm
				tank.material_override = mat_color(Color(0.92, 0.92, 0.9))
				tank.position = Vector3(s * (9 + rng.randf_range(2, 10)), roofy + 0.65 + (2.5 if false else 0.0), cz + rng.randf_range(-w / 2 + 1, w / 2 - 1))
				root.add_child(tank)
			for t in rng.randi_range(2, 5):
				var dish := MeshInstance3D.new()
				var sm := SphereMesh.new()
				sm.radius = 0.3
				sm.height = 0.18
				dish.mesh = sm
				dish.material_override = mat_color(Color(0.85, 0.85, 0.85))
				dish.position = Vector3(fx - s * rng.randf_range(0.3, 0.9), 4.2 + rng.randi_range(1, floors - 1) * 3.0 + 1.5, cz + rng.randf_range(-w / 2 + 1, w / 2 - 1))
				dish.rotation.z = 1.2 * s
				root.add_child(dish)
			z += w + rng.randf_range(0.2, 1.0)
			bi += 1
	# end walls: north closes the street, south opens onto the corniche
	box(root, Vector3(0, 12, HALF_LEN + 6), Vector3(60, 24, 4), Color(0.74, 0.64, 0.48), true)
	for e2: int in [-1, 1]:
		box(root, Vector3(e2 * 22.0, 12, -(HALF_LEN + 6)), Vector3(16, 24, 4), Color(0.74, 0.64, 0.48), true)
	# trees + lamps
	var zz := -HALF_LEN + 6
	var side := 1
	while zz < HALF_LEN:
		var tx := side * 6.6
		var tg := Node3D.new()
		tg.position = Vector3(tx, 0.0, zz)
		root.add_child(tg)
		var trunk := MeshInstance3D.new()
		var cm := CylinderMesh.new()
		cm.top_radius = 0.12
		cm.bottom_radius = 0.17
		cm.height = 2.6
		trunk.mesh = cm
		trunk.material_override = mat_color(Color(0.3, 0.22, 0.15))
		var bm2 := StandardMaterial3D.new()
		if bark_tex == null:
			bark_tex = make_bark()
		bm2.albedo_texture = bark_tex
		bm2.uv1_scale = Vector3(1, 2, 1)
		trunk.material_override = bm2
		trunk.position = Vector3(0, 1.3, 0)
		tg.add_child(trunk)
		var tbody := StaticBody3D.new()
		var tcs := CollisionShape3D.new()
		var tcy := CylinderShape3D.new()
		tcy.radius = 0.24
		tcy.height = 2.6
		tcs.shape = tcy
		tbody.position = Vector3(0, 1.3, 0)
		tbody.add_child(tcs)
		tg.add_child(tbody)
		for k in 3:
			var cr := MeshInstance3D.new()
			var sm2 := SphereMesh.new()
			sm2.radius = rng.randf_range(1.0, 1.5)
			sm2.height = sm2.radius * 1.7
			cr.mesh = sm2
			cr.material_override = mat_color(Color(0.2, 0.36 + rng.randf() * 0.1, 0.16))
			var fm := StandardMaterial3D.new()
			if foliage_tex == null:
				foliage_tex = make_foliage()
			fm.albedo_texture = foliage_tex
			fm.albedo_color = Color(0.9, 0.95, 0.8)
			fm.uv1_scale = Vector3(3, 2, 1)
			fm.roughness = 1.0
			cr.material_override = fm
			cr.position = Vector3(rng.randf_range(-0.6, 0.6), 3.0 + rng.randf_range(0.0, 0.9), rng.randf_range(-0.7, 0.7))
			tg.add_child(cr)
		trees.append({"node": tg, "body": tbody, "pos": Vector3(tx, 0.0, zz), "hits": 0, "fallen": false, "cool": 0.0})
		var lamp := box(root, Vector3(-tx * 0.97, 3.5, zz + 7.0), Vector3(0.14, 7.0, 0.14), Color(0.35, 0.36, 0.38))
		box(lamp, Vector3(sign(tx) * 0.5, 3.5, 0), Vector3(1.2, 0.12, 0.3), Color(0.35, 0.36, 0.38))
		side = -side
		zz += 11.0
	# parked cars
	var cars := ["taxi", "sedan", "microbus", "hatch", "compact", "tuktuk"]
	_boot("lm-parked")
	await get_tree().process_frame
	for i in 8:
		var cn: String = cars[i % cars.size()]
		var car: Node3D = make_car(cn, _paint_for(cn, i))
		var sd := 1 if i % 2 == 0 else -1
		car.position = Vector3(sd * 4.6, 0, -HALF_LEN + 12 + i * 15.0)
		car.rotation.y = 0.0 if sd > 0 else PI
		add_child(car)
		if cn in ["taxi", "microbus", "tuktuk"]:
			_fit_driver(car)
		parked.append(car)
	_boot("lm-parked-ok")
	await get_tree().process_frame
	RenderingServer.force_draw()

const CAR_PATH := {
	"taxi": "res://assets/v2/taxi.glb",
	"microbus": "res://assets/v2/microbus.glb",
	"tuktuk": "res://assets/v2/tuktuk.glb",
	"sedan": "res://assets/v2/sedan.glb",
	"hatch": "res://assets/v2/hatch.glb",
	"compact": "res://assets/v2/compact.glb",
	"police": "res://assets/v2/police.glb",
}
const CAR_PAL := [Color(0.95, 0.95, 0.93), Color(0.62, 0.64, 0.66), Color(0.85, 0.78, 0.6),
	Color(0.42, 0.09, 0.08), Color(0.13, 0.13, 0.14), Color(0.16, 0.2, 0.3)]

func _paint_for(kind: String, i: int) -> Color:
	if kind == "taxi":
		return Color(0.96, 0.96, 0.94)
	if kind == "microbus":
		return Color(0.93, 0.93, 0.9) if i % 2 == 0 else Color(0.9, 0.9, 0.88)
	if kind == "tuktuk":
		return Color(0.55, 0.1, 0.09) if i % 2 == 0 else Color(0.15, 0.3, 0.5)
	if kind == "police":
		return Color(0.96, 0.96, 0.95)
	return CAR_PAL[i % CAR_PAL.size()]

func _head_bone(sk: Skeleton3D) -> int:
	for i in sk.get_bone_count():
		var bn := sk.get_bone_name(i)
		if bn == "Head" or bn.ends_with("_Head") or bn.ends_with(":Head"):
			return i
	return -1

func _seat_in(car: Node3D, model: String, x: float, y: float, z: float, face: float, sc := 0.94) -> Node3D:
	var n: Node3D = _mk_npc(model, Vector3.ZERO, "stand")
	if n.get_parent() != null:
		n.get_parent().remove_child(n)
	car.add_child(n)
	n.position = Vector3(x, y, z)
	n.rotation.y = face
	n.scale = Vector3(sc, sc, sc)
	var m: Node3D = n.get_child(0)
	var ap: AnimationPlayer = n.get_meta("ap")
	if ap != null:
		var lib := AnimationLibrary.new()
		lib.add_animation("sit", _sit_anim_for(m, true))
		ap.add_animation_library("drv", lib)
		ap.play("drv/sit")
		ap.speed_scale = 0.0
		ap.seek(0.0, true)
		var sk: Skeleton3D = n.find_child("Skeleton3D", true, false)
		if sk != null:
			sk.force_update_all_bone_transforms()
			var hb := _head_bone(sk)
			if hb >= 0:
				var hp: Vector3 = car.to_local(sk.to_global(sk.get_bone_global_pose(hb).origin))
				var target: float = car.get_meta("head_y", 1.28)
				n.position.y += target - hp.y
				# centre the pelvis on the driver's side of the car, measured, not assumed
				var hb2 := -1
				for i2 in sk.get_bone_count():
					var bn2 := sk.get_bone_name(i2)
					if bn2 == "Hips" or bn2.ends_with("_Hips") or bn2.ends_with(":Hips"):
						hb2 = i2
						break
				if hb2 >= 0:
					var hip: Vector3 = car.to_local(sk.to_global(sk.get_bone_global_pose(hb2).origin))
					n.position.x += float(car.get_meta("hip_x", 0.33)) - hip.x
					if OS.get_environment("DRVDBG") != "":
						var abp: AABB = car.get_meta("ab", AABB())
						var sh := -1
						for i3 in sk.get_bone_count():
							if sk.get_bone_name(i3).ends_with("RightArm"):
								sh = i3
						var shz := 0.0
						var shy := 0.0
						if sh >= 0:
							var sp: Vector3 = car.to_local(sk.to_global(sk.get_bone_global_pose(sh).origin))
							shz = sp.z
							shy = sp.y
						print("SEAT ", String(car.get_meta("kind", "?")), " ", model, " head=%.2f hip_z=%.2f shy=%.2f shz=%.2f abz=%.2f..%.2f abx=%.2f..%.2f" % [hp.y, hip.z, shy, shz, abp.position.z, abp.position.z + abp.size.z, abp.position.x, abp.position.x + abp.size.x])
	car.set_meta("driver", n)
	return n

func _driver_models() -> Array:
	return ["Remy", "Alex", "Kate", "Megan"]

func _fit_driver(car: Node3D) -> void:
	var kind: String = car.get_meta("kind", "sedan")
	var ln: float = car.get_meta("len", 4.2)
	var dz := ln * 0.035
	# anchor the seat to the model's own front axle: deterministic per car
	var mcar: Node3D = car.get_child(0)
	for w in mcar.find_children("*wheel*", "Node3D", true, false):
		var wn := String(w.name).to_lower()
		if wn.contains("wheel_f") or wn.ends_with("wheel_f"):
			var wz: float = car.to_local(mcar.to_global(w.position)).z
			dz = wz - 1.33
			break
	if OS.get_environment("DRVDZ") != "":
		dz += float(OS.get_environment("DRVDZ"))
	if OS.get_environment("DRVZ") != "":
		dz = float(OS.get_environment("DRVZ"))
	var dy := 0.5
	if OS.get_environment("DRVY") != "":
		dy = float(OS.get_environment("DRVY"))
	var target := 1.13
	match kind:
		"taxi": target = 1.13
		"police": target = 1.15
		"sedan": target = 1.13
		"hatch": target = 1.11
		"compact": target = 1.10
		"microbus": target = 1.18
		"tuktuk": target = 1.24
	car.set_meta("head_y", target)
	var abm: AABB = car.get_meta("ab", AABB())
	car.set_meta("hip_x", abm.position.x + abm.size.x * 0.5 + 0.33)
	var i := int(car.get_instance_id()) % 4
	if kind == "tuktuk":
		_seat_in(car, "Alex", 0.0, 0.16, dz * 0.6 - 0.45, 0.0, 0.9)
	elif kind == "microbus":
		_seat_in(car, _driver_models()[i], 0.42, dy, dz, 0.0)
		_seat_in(car, _driver_models()[(i + 1) % 4], -0.42, 0.32, dz - 1.15, 0.0)
		_seat_in(car, _driver_models()[(i + 2) % 4], 0.42, 0.32, dz - 1.15, 0.0)
	else:
		_seat_in(car, _driver_models()[i], 0.38, dy, dz, 0.0)

func _local_aabb(m: Node3D) -> AABB:
	var out := AABB()
	var first := true
	var stack: Array = [[m, Transform3D.IDENTITY]]
	while stack.size() > 0:
		var pair: Array = stack.pop_back()
		var n: Node3D = pair[0]
		var xf: Transform3D = pair[1]
		if n is MeshInstance3D and n.mesh != null:
			var ab: AABB = xf * n.get_aabb()
			if first:
				out = ab
				first = false
			else:
				out = out.merge(ab)
		for ch in n.get_children():
			if ch is Node3D:
				stack.append([ch, xf * ch.transform])
	return out

func make_car(kind: String, paint: Color) -> Node3D:
	var pivot := Node3D.new()
	var m: Node3D = load(CAR_PATH[kind]).instantiate()
	pivot.add_child(m)
	var wheels: Array = []
	for c in m.find_children("*", "MeshInstance3D", true, false):
		var mi: MeshInstance3D = c
		var nm := mi.name.to_lower()
		if nm.contains("wheel"):
			wheels.append(mi)
		for si in mi.mesh.get_surface_count():
			var mat := mi.get_active_material(si)
			if mat is StandardMaterial3D:
				var d: StandardMaterial3D = mat.duplicate()
				var rn := d.resource_name.to_lower()
				if rn.contains("body_black"):
					d.albedo_color = Color(0.11, 0.11, 0.12)
					d.roughness = 0.32
					d.metallic = 0.35
				elif rn.contains("body_pbr") or rn.contains("_paint"):
					d.albedo_color = paint.lerp(Color(0.8, 0.74, 0.62), 0.08)
					d.roughness = 0.4
					d.metallic = 0.28
				elif rn.contains("glass"):
					d.albedo_color = Color(0.3, 0.36, 0.38, 0.2)
					d.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
					d.roughness = 0.08
					d.metallic = 0.35
				elif rn.contains("glow") or rn.contains("lightbar"):
					d.emission_enabled = true
					d.emission = Color(1.0, 0.9, 0.55)
					d.emission_energy_multiplier = 1.6
				elif rn.contains("trim_white") and kind == "taxi":
					d.albedo_color = Color(0.07, 0.07, 0.08)
				elif rn.contains("tire"):
					d.roughness = 0.95
				mi.set_surface_override_material(si, d)
	var ab := _local_aabb(m)
	m.position.y = -ab.position.y
	if OS.get_environment("CARDBG") != "":
		var nms := []
		for c2 in m.find_children("*", "MeshInstance3D", true, false):
			for si2 in c2.mesh.get_surface_count():
				var mm: Material = c2.get_active_material(si2)
				if mm is StandardMaterial3D:
					nms.append(mm.resource_name)
		print("CAR ", kind, " paint=", paint, " mats=", nms.slice(0, 4))
	if kind == "police":
		var roof: float = ab.size.y
		for sgn in [-1.0, 1.0]:
			var bx := MeshInstance3D.new()
			var bm := BoxMesh.new()
			bm.size = Vector3(0.52, 0.14, 0.3)
			bx.mesh = bm
			var bmat := StandardMaterial3D.new()
			bmat.albedo_color = Color(1.0, 0.1, 0.1) if sgn < 0.0 else Color(0.12, 0.3, 1.0)
			bmat.emission_enabled = true
			bmat.emission = Color(1.0, 0.12, 0.1) if sgn < 0.0 else Color(0.15, 0.35, 1.0)
			bmat.emission_energy_multiplier = 3.5
			bx.material_override = bmat
			bx.position = Vector3(0.29 * sgn, roof + 0.1, 0.15)
			pivot.add_child(bx)
		var rl := OmniLight3D.new()
		rl.position = Vector3(-0.45, ab.size.y + 0.22, 0.15)
		rl.light_color = Color(1.0, 0.12, 0.1)
		rl.light_energy = 4.0
		rl.omni_range = 10.0
		pivot.add_child(rl)
		var bl2 := OmniLight3D.new()
		bl2.position = Vector3(0.45, ab.size.y + 0.22, 0.15)
		bl2.light_color = Color(0.15, 0.35, 1.0)
		bl2.light_energy = 1.0
		bl2.omni_range = 10.0
		pivot.add_child(bl2)
		pivot.set_meta("rl", rl)
		pivot.set_meta("bl", bl2)
		police_cars.append(pivot)
	pivot.set_meta("kind", kind)
	pivot.set_meta("wheels", wheels)
	pivot.set_meta("len", ab.size.z)
	pivot.set_meta("ab", ab)
	return pivot

func _setup_anims(m: Node3D, names: Array, bone_fix := false) -> AnimationPlayer:
	var ap: AnimationPlayer = m.find_child("AnimationPlayer", true, false)
	var lib := AnimationLibrary.new()
	var pre := "mixamorig_"
	var skn: Skeleton3D = m.find_child("Skeleton3D", true, false)
	if skn:
		for bi in skn.get_bone_count():
			if skn.get_bone_name(bi).ends_with("Hips"):
				pre = skn.get_bone_name(bi).trim_suffix("Hips")
	for a in names:
		var asc: Node = load("res://assets/c/A_%s.glb" % a).instantiate()
		var an: Animation = asc.find_child("AnimationPlayer", true, false).get_animation("mixamo_com").duplicate()
		for t in an.get_track_count():
			if bone_fix:
				var rx := RegEx.new()
				rx.compile("mixamorig\\d*[:_]")
				an.track_set_path(t, NodePath(rx.sub(str(an.track_get_path(t)), pre, true)))
			if an.track_get_type(t) == Animation.TYPE_POSITION_3D and str(an.track_get_path(t)).ends_with("Hips"):
				var first: Vector3 = an.track_get_key_value(t, 0)
				for k in an.track_get_key_count(t):
					var v: Vector3 = an.track_get_key_value(t, k)
					v.x = first.x
					v.z = first.z
					an.track_set_key_value(t, k, v)
		if bone_fix:
			var tt := an.get_track_count() - 1
			while tt >= 0:
				var ty := an.track_get_type(tt)
				if ty == Animation.TYPE_POSITION_3D or ty == Animation.TYPE_SCALE_3D:
					an.remove_track(tt)
				tt -= 1
		an.loop_mode = Animation.LOOP_LINEAR if a in ["Idle", "Walk", "Run"] else Animation.LOOP_NONE
		lib.add_animation(a, an)
		asc.queue_free()
	ap.add_animation_library("g", lib)
	return ap

func _player() -> void:
	_boot("in-player")
	player = CharacterBody3D.new()
	var cs := CollisionShape3D.new()
	var cap := CapsuleShape3D.new()
	cap.radius = 0.35
	cap.height = 1.8
	cs.shape = cap
	cs.position = Vector3(0, 0.9, 0)
	player.add_child(cs)
	player.position = Vector3(0, 0.05, HALF_LEN - 14)
	add_child(player)
	pmodel = load("res://assets/james/Jg.gltf").instantiate()
	player.add_child(pmodel)
	normalize_height(pmodel, 1.78)
	pap = _setup_anims(pmodel, ["Idle", "Walk", "Run", "Punch", "Kick"])
	play("Idle")
	cam = Camera3D.new()
	cam.fov = 60
	cam.far = 220
	add_child(cam)

func play(n: String, speed := 1.0) -> void:
	if cur_anim != n:
		cur_anim = n
		pap.play("g/" + n, 0.18)
	pap.speed_scale = speed

func model_height(m: Node3D) -> float:
	var skn: Skeleton3D = m.find_child("Skeleton3D", true, false)
	if skn == null:
		return 0.0
	var lo := 1e9
	var hi := -1e9
	for i in skn.get_bone_count():
		var y := (skn.global_transform * skn.get_bone_global_rest(i)).origin.y
		lo = minf(lo, y)
		hi = maxf(hi, y)
	return hi - lo

func normalize_height(m: Node3D, target: float) -> void:
	var h := model_height(m)
	if h > 0.2:
		# bones stop at the top of the head and the soles; add a small margin
		var k := target / (h + 0.09)
		m.scale = m.scale * k
	print("HEIGHT ", m.get_parent().name, " raw=", h, " scale=", m.scale)

var DRESS_PAL := [Color(0.93, 0.92, 0.87), Color(0.85, 0.79, 0.66), Color(0.42, 0.5, 0.6),
	Color(0.22, 0.26, 0.35), Color(0.44, 0.45, 0.33), Color(0.4, 0.28, 0.2), Color(0.46, 0.16, 0.14)]

func _dress(m: Node3D, model: String) -> void:
	var k := rng.randi_range(0, DRESS_PAL.size() - 1)
	var k2 := (k + 3) % DRESS_PAL.size()
	var skin := Color(1, 1, 1).lerp(Color(0.86, 0.72, 0.58), rng.randf_range(0.15, 0.7))
	for c in m.find_children("*", "MeshInstance3D", true, false):
		var mi: MeshInstance3D = c
		for si in mi.mesh.get_surface_count():
			var mat: Material = mi.get_active_material(si)
			if mat is StandardMaterial3D:
				var d: StandardMaterial3D = mat.duplicate()
				var rn := d.resource_name.to_lower()
				if rn.contains("topmat") or rn.contains("shirt"):
					d.albedo_color = DRESS_PAL[k]
				elif rn.contains("bottommat") or rn.contains("pant"):
					d.albedo_color = DRESS_PAL[k2].darkened(0.25)
				elif rn.contains("shoesmat"):
					d.albedo_color = Color(0.12, 0.1, 0.09)
				elif rn.contains("bodymat"):
					d.albedo_color = skin
				elif rn.contains("body") and not rn.contains("bodymat"):
					# single-texture characters: warm skin tone only, no clothing shift
					d.albedo_color = skin.lerp(Color(1, 1, 1), 0.55)
				mi.set_surface_override_material(si, d)

func _mk_npc(model: String, pos: Vector3, st: String) -> Node3D:
	var n := Node3D.new()
	var m: Node3D
	var mx := model in ["Alex", "Kate", "Megan", "Remy"]
	if mx:
		m = load("res://assets/h/%s/%s_g.gltf" % [model, model]).instantiate()
	else:
		m = load("res://assets/c/%s.glb" % model).instantiate()
	n.add_child(m)
	n.position = pos
	n.set_meta("dir", 1.0 if rng.randf() < 0.5 else -1.0)
	n.set_meta("st", st)
	n.set_meta("hp", 3.0)
	n.set_meta("t", 0.0)
	n.set_meta("wt", 0.0)
	n.set_meta("ft", 0.0)
	n.set_meta("atk", 0.0)
	n.set_meta("chase", false)
	n.set_meta("ring", rng.randf() * TAU)
	n.set_meta("rad", 3.0 + rng.randf() * 1.6)
	n.rotation.y = 0.0 if n.get_meta("dir") > 0 else PI
	add_child(n)
	var pbody := StaticBody3D.new()
	var pcs := CollisionShape3D.new()
	var pcap := CapsuleShape3D.new()
	pcap.radius = 0.32
	pcap.height = 1.7
	pcs.shape = pcap
	pcs.position = Vector3(0, 0.85, 0)
	pbody.add_child(pcs)
	n.add_child(pbody)
	var ap: AnimationPlayer
	if mx:
		ap = _setup_anims(m, ["Walk"], true)
		ap.set_meta("w", "g/Walk")
		ap.play("g/Walk")
		if st == "stand":
			ap.speed_scale = 0.0
	else:
		ap = m.find_child("AnimationPlayer", true, false)
		if ap and ap.has_animation("Walk"):
			ap.get_animation("Walk").loop_mode = Animation.LOOP_LINEAR
			ap.play(ap.get_meta("w", "Walk"))
			if st == "stand":
				ap.speed_scale = 0.0
	n.set_meta("ap", ap)
	if mx:
		var female := model in ["Kate", "Megan"]
		normalize_height(m, rng.randf_range(1.58, 1.68) if female else rng.randf_range(1.68, 1.84))
		_dress(m, model)
	npcs.append(n)
	return n

func _npcs() -> void:
	_boot("in-npcs")
	var models := ["Remy", "Kate", "Megan", "Alex"]
	for i in 14:
		var side := 1 if i % 2 == 0 else -1
		_mk_npc(models[i % models.size()], Vector3(side * rng.randf_range(7.0, 8.2), 0.16, rng.randf_range(-HALF_LEN + 4, HALF_LEN - 4)), "walk")

var boss: Node3D
func _boss() -> void:
	_boot("in-boss")
	boss = Node3D.new()
	var m: Node3D = load("res://assets/c/suit.glb").instantiate()
	boss.add_child(m)
	normalize_height(m, 1.65)
	boss.position = Vector3(7.4, 0.16, HALF_LEN - 24)
	boss.rotation.y = -PI / 2.0 + 0.5
	add_child(boss)
	var sk: Skeleton3D = m.find_child("Skeleton3D", true, false)
	var ang := float(OS.get_environment("BANG")) if OS.get_environment("BANG") != "" else 1.3
	for pair in [["mixamorig_LeftArm", 1.0], ["mixamorig_RightArm", 1.0]]:
		var bi := sk.find_bone(pair[0])
		var rest := sk.get_bone_rest(bi).basis.get_rotation_quaternion()
		var ax := Vector3(1, 0, 0)
		if OS.get_environment("BAX") == "z": ax = Vector3(0, 0, 1)
		if OS.get_environment("BAX") == "y": ax = Vector3(0, 1, 0)
		sk.set_bone_pose_rotation(bi, Quaternion(ax, ang * pair[1]) * rest)


func _boot_read_prev() -> void:
	boot_prev = Boot.prev


func _boot(stage_name: String) -> void:
	Boot.stage(stage_name)


func _memdump() -> void:
	var seen_mesh := {}
	var seen_tex := {}
	var verts := 0
	var idx := 0
	var mesh_bytes := 0
	var tex_bytes := 0
	var tex_n := 0
	var gen_bytes := 0
	var file_bytes := 0
	var top: Array = []
	var mesh_n := 0
	var stack: Array = [self]
	while stack.size() > 0:
		var n: Node = stack.pop_back()
		for c in n.get_children():
			stack.append(c)
		if n is MeshInstance3D:
			var mi: MeshInstance3D = n
			if mi.mesh != null and not seen_mesh.has(mi.mesh.get_instance_id()):
				seen_mesh[mi.mesh.get_instance_id()] = true
				mesh_n += 1
				for si in mi.mesh.get_surface_count():
					var a: Array = mi.mesh.surface_get_arrays(si)
					var v = a[Mesh.ARRAY_VERTEX]
					if v != null:
						verts += v.size()
						mesh_bytes += v.size() * 12
					var nr = a[Mesh.ARRAY_NORMAL]
					if nr != null:
						mesh_bytes += nr.size() * 12
					var uv = a[Mesh.ARRAY_TEX_UV]
					if uv != null:
						mesh_bytes += uv.size() * 8
					var ix = a[Mesh.ARRAY_INDEX]
					if ix != null:
						idx += ix.size()
						mesh_bytes += ix.size() * 4
		if n is GeometryInstance3D:
			var gi: GeometryInstance3D = n
			var mats: Array = []
			if gi.material_override != null:
				mats.append(gi.material_override)
			if gi is MeshInstance3D and gi.mesh != null:
				for si in gi.mesh.get_surface_count():
					var sm = gi.mesh.surface_get_material(si)
					if sm != null:
						mats.append(sm)
			for mt in mats:
				if mt is BaseMaterial3D:
					var bm: BaseMaterial3D = mt
					for tx in [bm.albedo_texture, bm.normal_texture, bm.roughness_texture, bm.metallic_texture, bm.emission_texture, bm.ao_texture]:
						if tx != null and not seen_tex.has(tx.get_instance_id()):
							seen_tex[tx.get_instance_id()] = true
							var w: int = tx.get_width()
							var h: int = tx.get_height()
							tex_n += 1
							tex_bytes += w * h * 4
							var rp: String = tx.resource_path
							if rp == "":
								gen_bytes += w * h * 4
							else:
								file_bytes += w * h * 4
							top.append([w * h * 4, rp if rp != "" else "<generated>"])
	print("MEMDUMP meshes=%d unique_vertices=%d indices=%d mesh_MB=%.1f textures=%d texture_RGBA8_MB=%.1f total_MB=%.1f" % [mesh_n, verts, idx, mesh_bytes / 1048576.0, tex_n, tex_bytes / 1048576.0, (mesh_bytes + tex_bytes) / 1048576.0])
	top.sort_custom(func(x, y): return x[0] > y[0])
	for i in mini(8, top.size()):
		print("MEMDUMP top %d: %.1f MB %s" % [i, top[i][0] / 1048576.0, top[i][1]])
	print("MEMDUMP generated_MB=%.1f imported_MB=%.1f" % [gen_bytes / 1048576.0, file_bytes / 1048576.0])
	print("MEMDUMP static_MB=%.1f video_MB=%.1f" % [Performance.get_monitor(Performance.MEMORY_STATIC) / 1048576.0, Performance.get_monitor(Performance.RENDER_VIDEO_MEM_USED) / 1048576.0])


func _hud() -> void:
	var cl := CanvasLayer.new()
	add_child(cl)
	hud = Control.new()
	hud.set_script(load("res://hud.gd"))
	hud.set_anchors_preset(Control.PRESET_FULL_RECT)
	hud.set("m", self)
	hud.set("font", font_b)
	cl.add_child(hud)
	tod_clock = Label.new()
	tod_clock.add_theme_font_override("font", font_b)
	tod_clock.add_theme_font_size_override("font_size", 22)
	tod_clock.add_theme_color_override("font_color", Color(1, 1, 1, 0.95))
	tod_clock.add_theme_color_override("font_shadow_color", Color(0, 0, 0, 0.7))
	tod_clock.add_theme_constant_override("shadow_offset_x", 2)
	tod_clock.add_theme_constant_override("shadow_offset_y", 2)
	tod_clock.position = Vector2(1096, 86)
	cl.add_child(tod_clock)
	_update_clock()



var parked: Array = []
var cash := 300

# --- delivery jobs (first mission chain) ---
var job_stage := 0
var job_i := 0
var job_t := 0.0
var job_pay := 0
var job_target := Vector3.ZERO
var job_label := ""
var job_text := ""
var job_dist := 0
var up_engine := 0
var up_tyres := 0
var up_paint := 0
var up_col := Color(0.58, 0.09, 0.07)
var workbuy_done := false
var cop_bark_ms := 0
var cop_spawn_ms := 0
var pursuit_was := false
var stars_flash_t := 0.0
var vend_next_ms := 4000
var vend_last := -1
var taxi_ride := false
var taxi_ride_t := 0.0
var taxi_line2 := false
var taxi_last := -1
var expl_test_done := false
var voice_test_done := false
var job_left := 0
var job_marker: MeshInstance3D
var job_giver := Vector3(6.4, 0, -18.5)
# --- mission system (missions.gd) ---
var missions: Node
var mission_idx := 0
var mission_choice := ""
var hostile: Array = []
var d_cop_spd := 1.0
var d_cop_gap := 1.0
var d_cop_extra := 0
var d_cop_dist := 64.0
var d_heat := 1.0
var job_test := false
var job_next_t := 0
var job_chain := [
	{"pos": Vector3(-6.4, 0, 10.0), "name": "صيدلية ٢٤ ساعة", "pay": 60, "t": 120.0},
	{"pos": Vector3(-5.0, 0, -36.0), "name": "ورشة المعلم", "pay": 90, "t": 150.0},
	{"pos": Vector3(7.6, 0, 30.0), "name": "قهوة البلد", "pay": 140, "t": 180.0},
]
var mode := "foot"
var drive_car: Node3D
var car_speed := 0.0
var prompt := ""
var prompt_kind := ""
var prompt_obj = null
var venues: Array = []
var msg := ""
var msg_t := 0.0
var dead_t := 0.0
var arrested := false
var arrest_t := 0.0
var arrest_npcs: Array = []
var arrest_spot: OmniLight3D
var police_cars: Array = []
var siren_t := 0.0
var fight_t := 0.0
var combo := 0
var combo_t := 0.0
var seat_info := {}
var shisha_smoke: CPUParticles3D



func upgrade_next() -> String:
	if up_engine == 0:
		return "up_engine"
	if up_tyres == 0:
		return "up_tyres"
	if up_paint == 0:
		return "up_paint"
	return ""

func apply_paint(c: Node3D) -> void:
	for mi in c.find_children("*", "MeshInstance3D", true, false):
		var m2: MeshInstance3D = mi
		if m2.mesh == null:
			continue
		for si in m2.mesh.get_surface_count():
			var mat := m2.get_active_material(si)
			if mat is StandardMaterial3D:
				var d: StandardMaterial3D = mat
				var rn := d.resource_name.to_lower()
				if rn.contains("body_pbr") or rn.contains("_paint"):
					var dup: StandardMaterial3D = d.duplicate()
					dup.albedo_color = up_col
					dup.roughness = 0.36
					dup.metallic = 0.3
					m2.set_surface_override_material(si, dup)

func save_game() -> void:
	var d := {
		"cash": cash,
		"stars": stars,
		"job_i": job_i,
		"save_ver": 2,
		"mission_idx": mission_idx,
		"mission_choice": mission_choice,
		"up_engine": up_engine,
		"up_tyres": up_tyres,
		"up_paint": up_paint,
		"health": health,
	}
	var f := FileAccess.open("user://save.json", FileAccess.WRITE)
	if f != null:
		f.store_string(JSON.stringify(d))
		f.close()

func load_game() -> void:
	if not FileAccess.file_exists("user://save.json"):
		return
	var f := FileAccess.open("user://save.json", FileAccess.READ)
	if f == null:
		return
	var txt := f.get_as_text()
	f.close()
	var v = JSON.parse_string(txt)
	if typeof(v) != TYPE_DICTIONARY:
		return
	cash = int(v.get("cash", cash))
	stars = int(v.get("stars", stars))
	job_i = int(v.get("job_i", 0))
	# saves written before the mission system have no mission_idx: they start at mission 1
	mission_idx = clampi(int(v.get("mission_idx", 0)), 0, 5)
	mission_choice = str(v.get("mission_choice", ""))
	up_engine = int(v.get("up_engine", 0))
	up_tyres = int(v.get("up_tyres", 0))
	up_paint = int(v.get("up_paint", 0))
	health = float(v.get("health", health))

func _notification(what: int) -> void:
	if what == NOTIFICATION_APPLICATION_PAUSED or what == NOTIFICATION_WM_CLOSE_REQUEST or what == NOTIFICATION_APPLICATION_FOCUS_OUT:
		save_game()


func car_explode(c: Node3D) -> void:
	if c == null or not is_instance_valid(c):
		return
	if bool(c.get_meta("blown", false)):
		return
	c.set_meta("blown", true)
	var pos: Vector3 = c.position + Vector3(0, 0.7, 0)
	# sound
	_shot("boom", pos, 2.0, 90.0)
	_shot("boom", pos + Vector3(3, 0, 2), -6.0, 60.0)
	# flash
	var fl := OmniLight3D.new()
	fl.position = pos + Vector3(0, 1.0, 0)
	fl.light_color = Color(1.0, 0.62, 0.25)
	fl.light_energy = 9.0
	fl.omni_range = 26.0
	add_child(fl)
	var twf := create_tween()
	twf.tween_property(fl, "light_energy", 0.0, 0.7)
	twf.tween_callback(fl.queue_free)
	# --- fire: additive billboard particles, white-hot core to deep red
	var fire := CPUParticles3D.new()
	fire.position = pos
	fire.amount = 58
	fire.lifetime = 0.78
	fire.one_shot = true
	fire.explosiveness = 1.0
	fire.local_coords = false
	fire.emission_shape = CPUParticles3D.EMISSION_SHAPE_SPHERE
	fire.emission_sphere_radius = 0.5
	fire.direction = Vector3(0, 1, 0)
	fire.spread = 180.0
	fire.initial_velocity_min = 2.2
	fire.initial_velocity_max = 10.5
	fire.gravity = Vector3(0, 3.0, 0)
	fire.damping_min = 1.0
	fire.damping_max = 2.4
	fire.scale_amount_min = 1.2
	fire.scale_amount_max = 3.0
	fire.angle_min = 0.0
	fire.angle_max = 360.0
	var fq := QuadMesh.new()
	fq.size = Vector2(1.0, 1.0)
	fq.material = _fx_mat(_fx_soft(), true)
	(fq.material as StandardMaterial3D).albedo_color = Color(0.92, 0.92, 0.92, 1.0)
	fire.mesh = fq
	var fr := Gradient.new()
	fr.offsets = PackedFloat32Array([0.0, 0.10, 0.30, 0.62, 1.0])
	fr.colors = PackedColorArray([Color(1.0, 0.84, 0.46, 0.95), Color(1.0, 0.68, 0.20, 0.95), Color(1.0, 0.42, 0.06, 0.86), Color(0.76, 0.16, 0.02, 0.5), Color(0.16, 0.03, 0.01, 0.0)])
	fire.color_ramp = fr
	var fsc := Curve.new()
	fsc.add_point(Vector2(0.0, 0.30))
	fsc.add_point(Vector2(0.22, 1.0))
	fsc.add_point(Vector2(1.0, 0.12))
	fire.scale_amount_curve = fsc
	add_child(fire)
	fire.emitting = true
	var twfire := create_tween()
	twfire.tween_interval(2.0)
	twfire.tween_callback(fire.queue_free)
	# --- smoke: soft alpha billboards, grow over life, overlap builds density
	var smoke := CPUParticles3D.new()
	smoke.position = pos
	smoke.amount = 64
	smoke.lifetime = 3.0
	smoke.one_shot = true
	smoke.explosiveness = 0.80
	smoke.local_coords = false
	smoke.emission_shape = CPUParticles3D.EMISSION_SHAPE_SPHERE
	smoke.emission_sphere_radius = 1.1
	smoke.direction = Vector3(0, 1, 0)
	smoke.spread = 58.0
	smoke.initial_velocity_min = 1.1
	smoke.initial_velocity_max = 3.4
	smoke.gravity = Vector3(0, 0.85, 0)
	smoke.damping_min = 0.3
	smoke.damping_max = 0.9
	smoke.scale_amount_min = 2.0
	smoke.scale_amount_max = 4.2
	smoke.angle_min = 0.0
	smoke.angle_max = 360.0
	var sq := QuadMesh.new()
	sq.size = Vector2(1.0, 1.0)
	sq.material = _fx_mat(_fx_soft(), false)
	smoke.mesh = sq
	var sramp := Gradient.new()
	sramp.offsets = PackedFloat32Array([0.0, 0.12, 0.55, 1.0])
	sramp.colors = PackedColorArray([Color(0.30, 0.27, 0.24, 0.0), Color(0.17, 0.16, 0.15, 0.74), Color(0.10, 0.10, 0.10, 0.58), Color(0.05, 0.05, 0.05, 0.0)])
	smoke.color_ramp = sramp
	var ssc := Curve.new()
	ssc.add_point(Vector2(0.0, 0.55))
	ssc.add_point(Vector2(0.5, 0.9))
	ssc.add_point(Vector2(1.0, 1.0))
	smoke.scale_amount_curve = ssc
	add_child(smoke)
	var twsmoke := create_tween()
	twsmoke.tween_interval(0.06)
	twsmoke.tween_callback(func():
		if is_instance_valid(smoke):
			smoke.emitting = true
	)
	twsmoke.tween_interval(3.4)
	twsmoke.tween_callback(smoke.queue_free)
	# --- debris chunks
	var db := CPUParticles3D.new()
	db.position = pos
	db.amount = 16
	db.lifetime = 1.5
	db.one_shot = true
	db.explosiveness = 1.0
	db.local_coords = false
	db.direction = Vector3(0, 1, 0)
	db.spread = 80.0
	db.initial_velocity_min = 5.0
	db.initial_velocity_max = 13.0
	db.gravity = Vector3(0, -13.0, 0)
	db.scale_amount_min = 0.5
	db.scale_amount_max = 1.3
	db.angular_velocity_min = -420.0
	db.angular_velocity_max = 420.0
	var dbm := BoxMesh.new()
	dbm.size = Vector3(0.15, 0.12, 0.20)
	db.mesh = dbm
	var dbmat := StandardMaterial3D.new()
	dbmat.albedo_color = Color(1, 1, 1, 1)
	dbmat.vertex_color_use_as_albedo = true
	dbmat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	dbmat.roughness = 0.95
	dbmat.metallic = 0.0
	dbm.material = dbmat
	var dbramp := Gradient.new()
	dbramp.offsets = PackedFloat32Array([0.0, 0.15, 0.45, 1.0])
	dbramp.colors = PackedColorArray([Color(1.0, 0.72, 0.30, 1.0), Color(1.0, 0.42, 0.10, 1.0), Color(0.32, 0.13, 0.05, 1.0), Color(0.10, 0.09, 0.08, 1.0)])
	db.color_ramp = dbramp
	add_child(db)
	db.emitting = true
	var twdeb := create_tween()
	twdeb.tween_interval(2.2)
	twdeb.tween_callback(db.queue_free)
	# --- shockwave: thin expanding ring, not a filled disc
	var ring := MeshInstance3D.new()
	var pm := PlaneMesh.new()
	pm.size = Vector2(2.0, 2.0)
	ring.mesh = pm
	var rmat := StandardMaterial3D.new()
	rmat.albedo_texture = _fx_ring()
	rmat.albedo_color = Color(1.0, 0.93, 0.78, 0.95)
	rmat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	rmat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	rmat.blend_mode = BaseMaterial3D.BLEND_MODE_ADD
	rmat.cull_mode = BaseMaterial3D.CULL_DISABLED
	rmat.depth_draw_mode = BaseMaterial3D.DEPTH_DRAW_DISABLED
	rmat.render_priority = 1
	ring.material_override = rmat
	ring.position = Vector3(pos.x, 0.07, pos.z)
	add_child(ring)
	var twring := create_tween()
	twring.tween_property(ring, "scale", Vector3(5.6, 1.0, 5.6), 0.55).set_ease(Tween.EASE_OUT)
	twring.parallel().tween_property(rmat, "albedo_color:a", 0.0, 0.55)
	twring.tween_callback(ring.queue_free)
	# --- scorch mark left behind
	var sc := MeshInstance3D.new()
	var scm := CylinderMesh.new()
	scm.top_radius = 2.2
	scm.bottom_radius = 2.2
	scm.height = 0.02
	scm.radial_segments = 24
	sc.mesh = scm
	var scmat := StandardMaterial3D.new()
	scmat.albedo_color = Color(0.05, 0.04, 0.04, 1.0)
	scmat.roughness = 1.0
	sc.material_override = scmat
	sc.position = Vector3(pos.x, 0.03, pos.z)
	add_child(sc)
	cam_shake(0.55 * clampf(1.0 - pos.distance_to(cam.position) / 26.0, 0.25, 1.0), 0.55)
	# shove everything nearby
	var shove_n := 0
	var shove_c := 0
	for n in npcs:
		var dn: Vector3 = n.position - pos
		dn.y = 0
		if dn.length() < 13.0:
			n.set_meta("st", "down")
			n.set_meta("t", 0.0)
			shove_n += 1
			n.position += dn.normalized() * 1.6 if dn.length() > 0.1 else Vector3.ZERO
			n.rotation.x = -PI / 2.0
	for oc in traffic + parked + cops:
		if oc == c or not is_instance_valid(oc):
			continue
		var dc: Vector3 = oc.position - pos
		dc.y = 0
		var dcl := dc.length()
		if dcl < 11.0 and not bool(oc.get_meta("blown", false)):
			shove_c += 1
			oc.position += dc.normalized() * 1.8
			var ohp: float = oc.get_meta("hp", 100.0) - (70.0 if dcl < 6.0 else 35.0)
			oc.set_meta("hp", maxf(0.0, ohp))
			if ohp <= 0.0:
				call_deferred("car_explode", oc)
	var dp: Vector3 = player.position - pos
	dp.y = 0
	var dpl := dp.length()
	if dpl < 14.0:
		var k: float = 1.0 - dpl / 14.0
		if mode == "car" and drive_car == c:
			exit_car(true)
		hurt_player(38.0 * k)
		player.position += dp.normalized() * (1.4 * k) if dpl > 0.1 else Vector3.ZERO
		toast("الانفجار شالك!")
	print("EXPLFX pos=", pos, " npcs_shoved=", shove_n, " cars_shoved=", shove_c, " player_dist=", snappedf(dpl, 0.1), " sfx_ok=", sfx_ok)
	# the wreck
	if mode == "car" and drive_car == c:
		exit_car(true)
	traffic.erase(c)
	cops.erase(c)
	if not parked.has(c):
		parked.append(c)
	_burn_wreck(c)
	toast("العربية فرقعت!")

func _burn_wreck(c: Node3D) -> void:
	c.set_meta("wreck", true)
	c.set_meta("spd", 0.0)
	for mi in c.find_children("*", "MeshInstance3D", true, false):
		var m3: MeshInstance3D = mi
		for si in m3.mesh.get_surface_count():
			var mat := m3.get_active_material(si)
			if mat is StandardMaterial3D:
				var d2: StandardMaterial3D = mat.duplicate()
				d2.albedo_color = Color(0.07, 0.065, 0.06, 1.0)
				d2.metallic = 0.1
				d2.roughness = 1.0
				d2.emission_enabled = false
				m3.set_surface_override_material(si, d2)
	var p3 := CPUParticles3D.new()
	p3.amount = 16
	p3.lifetime = 3.4
	p3.position = Vector3(0, 0.9, 0)
	p3.direction = Vector3(0, 1, 0)
	p3.spread = 22.0
	p3.initial_velocity_min = 0.5
	p3.initial_velocity_max = 1.3
	p3.gravity = Vector3(0, 0.8, 0)
	p3.scale_amount_min = 1.0
	p3.scale_amount_max = 2.2
	p3.emission_shape = CPUParticles3D.EMISSION_SHAPE_BOX
	p3.emission_box_extents = Vector3(0.7, 0.2, 1.6)
	var m4 := QuadMesh.new()
	m4.size = Vector2(1.0, 1.0)
	m4.material = _fx_mat(_fx_soft(), false)
	p3.mesh = m4
	var p3ramp := Gradient.new()
	p3ramp.offsets = PackedFloat32Array([0.0, 0.2, 0.7, 1.0])
	p3ramp.colors = PackedColorArray([Color(0.28, 0.26, 0.25, 0.0), Color(0.24, 0.23, 0.22, 0.26), Color(0.14, 0.13, 0.13, 0.20), Color(0.10, 0.10, 0.10, 0.0)])
	p3.color_ramp = p3ramp
	c.add_child(p3)
	p3.emitting = true
	var fl2 := CPUParticles3D.new()
	fl2.amount = 20
	fl2.lifetime = 0.55
	fl2.position = Vector3(0, 0.55, 0)
	fl2.direction = Vector3(0, 1, 0)
	fl2.spread = 20.0
	fl2.initial_velocity_min = 0.5
	fl2.initial_velocity_max = 1.5
	fl2.gravity = Vector3(0, 1.3, 0)
	fl2.scale_amount_min = 0.4
	fl2.scale_amount_max = 1.0
	fl2.angle_min = 0.0
	fl2.angle_max = 360.0
	fl2.emission_shape = CPUParticles3D.EMISSION_SHAPE_BOX
	fl2.emission_box_extents = Vector3(0.75, 0.18, 1.7)
	var fmesh := QuadMesh.new()
	fmesh.size = Vector2(1.0, 1.0)
	fmesh.material = _fx_mat(_fx_soft(), true)
	fl2.mesh = fmesh
	var f2ramp := Gradient.new()
	f2ramp.offsets = PackedFloat32Array([0.0, 0.25, 0.65, 1.0])
	f2ramp.colors = PackedColorArray([Color(1.0, 0.92, 0.55, 0.9), Color(1.0, 0.62, 0.12, 0.8), Color(0.85, 0.22, 0.03, 0.35), Color(0.3, 0.05, 0.0, 0.0)])
	fl2.color_ramp = f2ramp
	var f2sc := Curve.new()
	f2sc.add_point(Vector2(0.0, 0.5))
	f2sc.add_point(Vector2(0.4, 1.0))
	f2sc.add_point(Vector2(1.0, 0.2))
	fl2.scale_amount_curve = f2sc
	c.add_child(fl2)
	fl2.emitting = true
	var twf2 := create_tween()
	twf2.tween_interval(2.4)
	twf2.tween_callback(func():
		if is_instance_valid(fl2):
			fl2.emitting = false
		if is_instance_valid(p3):
			p3.emitting = false
	)
	twf2.tween_interval(1.2)
	twf2.tween_callback(func():
		if is_instance_valid(fl2):
			fl2.queue_free()
		if is_instance_valid(p3):
			p3.queue_free()
	)

func _pursuit_shot_spawn() -> void:
	var fwd: Vector3 = -cam.global_transform.basis.z
	fwd.y = 0.0
	fwd = fwd.normalized()
	var right: Vector3 = fwd.cross(Vector3.UP).normalized()
	var offs: Array = [Vector3(-2.7, 0.0, 10.0), Vector3(2.9, 0.0, 14.5), Vector3(-0.2, 0.0, 20.0)]
	var k := 0
	for o in offs:
		var c: Node3D = make_car("police", Color(0.96, 0.96, 0.95))
		c.position = cam.global_position + fwd * float(o.z) + right * float(o.x)
		c.position.y = 0.0
		var look: Vector3 = cam.global_position - c.position
		look.y = 0.0
		c.rotation.y = atan2(look.x, look.z)
		add_child(c)
		c.set_meta("role", "chase")
		c.set_meta("hp", 100.0)
		cops.append(c)
		k += 1
	print("PURSHOT spawned cops=", k)

func _expl_shot_spawn() -> void:
	var sp_off := Vector3(0.4, 0.0, -15.0)
	if OS.get_environment("EXPLSPOT") != "":
		var q := OS.get_environment("EXPLSPOT").split(",")
		sp_off = Vector3(float(q[0]), float(q[1]), float(q[2]))
	var ec: Node3D = make_car("sedan", Color(0.72, 0.18, 0.16))
	ec.position = sp_off
	ec.rotation.y = deg_to_rad(18.0)
	add_child(ec)
	parked.append(ec)
	print("EXPLSHOT spawned and blowing ", ec.name, " at ", ec.position)
	car_explode(ec)

var fx_soft_tex: Texture2D
var fx_ring_tex: Texture2D
var shake_t := 0.0
var shake_dur := 0.3
var shake_amp := 0.0

func _fx_soft() -> Texture2D:
	if fx_soft_tex != null:
		return fx_soft_tex
	var g := Gradient.new()
	g.offsets = PackedFloat32Array([0.0, 0.40, 0.72, 1.0])
	g.colors = PackedColorArray([Color(1, 1, 1, 1.0), Color(1, 1, 1, 0.62), Color(1, 1, 1, 0.18), Color(1, 1, 1, 0.0)])
	var t := GradientTexture2D.new()
	t.gradient = g
	t.fill = GradientTexture2D.FILL_RADIAL
	t.fill_from = Vector2(0.5, 0.5)
	t.fill_to = Vector2(1.0, 0.5)
	t.width = 128
	t.height = 128
	fx_soft_tex = t
	return t

func _fx_ring() -> Texture2D:
	if fx_ring_tex != null:
		return fx_ring_tex
	var g := Gradient.new()
	g.offsets = PackedFloat32Array([0.0, 0.62, 0.80, 0.90, 1.0])
	g.colors = PackedColorArray([Color(1, 1, 1, 0.0), Color(1, 1, 1, 0.0), Color(1, 1, 1, 0.85), Color(1, 1, 1, 0.35), Color(1, 1, 1, 0.0)])
	var t := GradientTexture2D.new()
	t.gradient = g
	t.fill = GradientTexture2D.FILL_RADIAL
	t.fill_from = Vector2(0.5, 0.5)
	t.fill_to = Vector2(1.0, 0.5)
	t.width = 256
	t.height = 256
	fx_ring_tex = t
	return t

func _fx_mat(tex: Texture2D, additive: bool) -> StandardMaterial3D:
	var m := StandardMaterial3D.new()
	m.albedo_texture = tex
	m.albedo_color = Color(1, 1, 1, 1)
	m.vertex_color_use_as_albedo = true
	m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	m.blend_mode = BaseMaterial3D.BLEND_MODE_ADD if additive else BaseMaterial3D.BLEND_MODE_MIX
	m.billboard_mode = BaseMaterial3D.BILLBOARD_ENABLED
	m.billboard_keep_scale = true
	m.depth_draw_mode = BaseMaterial3D.DEPTH_DRAW_DISABLED
	m.cull_mode = BaseMaterial3D.CULL_DISABLED
	return m

var hitstop_until := 0

func hitstop(ms: int) -> void:
	if Time.get_ticks_msec() < hitstop_until:
		return
	hitstop_until = Time.get_ticks_msec() + ms
	Engine.time_scale = 0.06

func cam_shake(amp: float, dur: float) -> void:
	shake_amp = maxf(shake_amp, amp)
	shake_dur = maxf(shake_dur, dur)
	shake_t = maxf(shake_t, dur)

func _leaf_burst(p: Vector3, n: int) -> void:
	var q := CPUParticles3D.new()
	q.amount = n
	q.lifetime = 1.2
	q.one_shot = true
	q.explosiveness = 0.9
	q.direction = Vector3(0, 1, 0)
	q.spread = 70.0
	q.initial_velocity_min = 1.2
	q.initial_velocity_max = 3.4
	q.gravity = Vector3(0, -6.0, 0)
	q.scale_amount_min = 0.10
	q.scale_amount_max = 0.22
	var m3 := BoxMesh.new()
	m3.size = Vector3(0.18, 0.02, 0.12)
	var mm := StandardMaterial3D.new()
	mm.albedo_color = Color(0.24, 0.42, 0.18)
	mm.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	m3.material = mm
	q.mesh = m3
	q.position = p
	add_child(q)
	q.emitting = true
	await get_tree().create_timer(2.0).timeout
	if is_instance_valid(q):
		q.queue_free()

func _car_hp_fx(c: Node3D) -> void:
	var hp: float = c.get_meta("hp", 100.0)
	if hp <= 0.0:
		car_explode(c)
		return
	if hp < 45.0 and not c.has_meta("fx_smoke"):
		c.set_meta("fx_smoke", true)
		var p := CPUParticles3D.new()
		p.amount = 18
		p.lifetime = 1.6
		p.position = Vector3(0, 0.8, 0)
		p.direction = Vector3(0, 1, 0)
		p.spread = 20.0
		p.initial_velocity_min = 0.6
		p.initial_velocity_max = 1.6
		p.gravity = Vector3(0, 0.9, 0)
		p.scale_amount_min = 0.3
		p.scale_amount_max = 0.9
		var m2 := SphereMesh.new()
		m2.radius = 0.35
		m2.height = 0.7
		p.mesh = m2
		var mm2 := StandardMaterial3D.new()
		mm2.albedo_color = Color(0.2, 0.2, 0.2, 0.5)
		mm2.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
		mm2.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
		m2.material = mm2
		c.add_child(p)
		p.emitting = true

func _job_marker() -> void:
	if job_marker != null:
		return
	var mi := MeshInstance3D.new()
	var cm := CylinderMesh.new()
	cm.top_radius = 1.7
	cm.bottom_radius = 1.7
	cm.height = 0.05
	cm.radial_segments = 24
	mi.mesh = cm
	var mm := StandardMaterial3D.new()
	mm.albedo_color = Color(1.0, 0.8, 0.2, 0.5)
	mm.emission_enabled = true
	mm.emission = Color(1.0, 0.72, 0.12)
	mm.emission_energy_multiplier = 2.2
	mm.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	mm.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	mm.cull_mode = BaseMaterial3D.CULL_DISABLED
	mi.material_override = mm
	mi.visible = false
	add_child(mi)
	job_marker = mi

func job_start() -> void:
	job_i = 0
	job_stage = 1
	_job_apply()

func _job_apply() -> void:
	var j: Dictionary = job_chain[job_i]
	job_target = j["pos"]
	job_label = j["name"]
	job_pay = j["pay"]
	job_t = j["t"]
	_job_marker()
	job_marker.position = job_target + Vector3(0, 0.06, 0)
	job_marker.visible = true
	toast("أوردر: %s — %d ج" % [job_label, job_pay])

func _job_update(dt: float) -> void:
	if job_stage != 1:
		job_text = ""
		return
	job_t -= dt
	var d := Vector2(job_target.x - player.position.x, job_target.z - player.position.z).length()
	var tl: int = int(max(0.0, job_t))
	job_dist = int(d)
	job_left = tl
	job_text = job_label
	if job_marker != null:
		job_marker.position.y = 0.06 + sin(Time.get_ticks_msec() / 420.0) * 0.05
		job_marker.rotation.y += dt * 1.1
	if d < 5.0:
		cash += job_pay
		save_game()
		job_i += 1
		if job_i >= job_chain.size():
			job_stage = 0
			job_text = ""
			if job_marker != null:
				job_marker.visible = false
			toast("خلصت الشغلانة! +%d ج" % job_pay)
			return
		toast("تم التوصيل! +%d ج — الأوردر اللي بعده" % job_pay)
		_job_apply()
		return
	if job_t <= 0.0:
		job_stage = 0
		job_text = ""
		if job_marker != null:
			job_marker.visible = false
		toast("فات الوقت — الأوردر راح")


func ar_digit(n: int) -> String:
	var d := ["٠", "١", "٢", "٣", "٤", "٥", "٦", "٧", "٨", "٩"]
	var v := n
	if v < 0:
		v = -v
	var out := ""
	if v == 0:
		return "٠"
	while v > 0:
		out = d[v % 10] + out
		v = v / 10
	return out

func _update_clock() -> void:
	if tod_clock == null:
		return
	var mins := int(tod * 1440.0)
	var hh := int(mins / 60) % 24
	var mm := mins % 60
	var ap := "ص" if hh < 12 else "م"
	var h12 := hh % 12
	if h12 == 0:
		h12 = 12
	var mm_s := str(mm)
	if mm < 10:
		mm_s = "٠" + ar_digit(mm)
	else:
		mm_s = ar_digit(mm)
	tod_clock.text = "%s:%s %s" % [ar_digit(h12), mm_s, ap]

func toast(s: String) -> void:
	msg = s
	msg_t = 3.2

var sfx_cache := {}
var amb_street: AudioStreamPlayer
var amb_cafe: AudioStreamPlayer3D
var engine_p: AudioStreamPlayer3D
var siren_p: AudioStreamPlayer3D
var mus_calm: AudioStreamPlayer
var mus_chase: AudioStreamPlayer
var mus_log_t := 0.0
var step_t := 0.0
var horn_t := 6.0
var sfx_ok := false

func _stream(name: String, loop := false) -> AudioStream:
	var key := name + ("_loop" if loop else "")
	if not sfx_cache.has(key):
		var st: AudioStream = load("res://assets/sfx/%s.ogg" % name)
		if st != null and loop:
			st.set("loop", true)
		sfx_cache[key] = st
	return sfx_cache[key]


func _voice2d(name: String, vol := -12.0) -> void:
	if not sfx_ok:
		return
	var p := AudioStreamPlayer.new()
	p.stream = _stream(name)
	p.volume_db = vol
	add_child(p)
	p.finished.connect(p.queue_free)
	p.play()

func _shot(name: String, pos: Vector3, vol := -6.0, maxd := 26.0) -> void:
	if not sfx_ok:
		return
	var p := AudioStreamPlayer3D.new()
	p.stream = _stream(name)
	p.position = pos
	p.unit_size = 7.0
	p.max_distance = maxd
	p.volume_db = vol
	p.attenuation_model = AudioStreamPlayer3D.ATTENUATION_INVERSE_DISTANCE
	add_child(p)
	p.finished.connect(p.queue_free)
	p.play()

func _audio() -> void:
	_boot("in-audio")
	sfx_ok = true
	amb_street = AudioStreamPlayer.new()
	amb_street.stream = _stream("street", true)
	amb_street.volume_db = -24.0
	add_child(amb_street)
	amb_street.play()
	mus_calm = AudioStreamPlayer.new()
	mus_calm.stream = _stream("music_calm", true)
	mus_calm.volume_db = -80.0
	add_child(mus_calm)
	mus_calm.play()
	mus_chase = AudioStreamPlayer.new()
	mus_chase.stream = _stream("music_chase", true)
	mus_chase.volume_db = -80.0
	add_child(mus_chase)
	mus_chase.play()
	for v in venues:
		if v["kind"] == "cafe":
			amb_cafe = AudioStreamPlayer3D.new()
			amb_cafe.stream = _stream("crowd", true)
			amb_cafe.position = v["pos"] + Vector3(0, 1.2, 0)
			amb_cafe.unit_size = 4.0
			amb_cafe.max_distance = 16.0
			amb_cafe.volume_db = -16.0
			add_child(amb_cafe)
			amb_cafe.play()
	engine_p = AudioStreamPlayer3D.new()
	engine_p.stream = _stream("engine", true)
	engine_p.unit_size = 5.0
	engine_p.max_distance = 30.0
	engine_p.volume_db = -12.0
	add_child(engine_p)
	siren_p = AudioStreamPlayer3D.new()
	siren_p.stream = _stream("siren", true)
	siren_p.unit_size = 6.0
	siren_p.max_distance = 60.0
	siren_p.volume_db = -10.0
	add_child(siren_p)

func _traffic() -> void:
	_boot("in-traffic")
	var cars := ["taxi", "sedan", "hatch", "microbus", "compact", "taxi"]
	for i in 6:
		_boot("t%d-%s" % [i, cars[i]])
		await get_tree().process_frame
		var c: Node3D = make_car(cars[i], _paint_for(cars[i], i + 3))
		var dir := 1.0 if i % 2 == 0 else -1.0
		c.position = Vector3(-2.6 * dir, 0, -60 + i * 22.0)
		c.rotation.y = 0.0 if dir > 0 else PI
		c.set_meta("dir", dir)
		add_child(c)
		_fit_driver(c)
		traffic.append(c)
		_boot("t%d-ok" % i)
		await get_tree().process_frame
		RenderingServer.force_draw()

func prop_box(pos: Vector3, size: Vector3, col: Color) -> MeshInstance3D:
	return box(self, pos, size, col)

func _venues() -> void:
	_boot("in-venues")
	var cz := 30.0
	# cafe on east sidewalk
	prop_box(Vector3(7.6, 2.7, cz), Vector3(2.8, 0.12, 8.0), Color(0.75, 0.15, 0.12))
	for zz in [-3.8, 3.8]:
		prop_box(Vector3(6.3, 1.3, cz + zz), Vector3(0.1, 2.6, 0.1), Color(0.3, 0.3, 0.3))
	make_sign_board(self, "sign_venue_cafe", Vector3(6.2, 3.15, cz), -PI / 2.0, 1.0, 3.2, Color(0.1, 0.16, 0.12))
	var seats := []
	for tz in [-2.0, 2.0]:
		prop_box(Vector3(7.6, 0.55, cz + tz), Vector3(0.8, 0.07, 0.8), Color(0.45, 0.3, 0.18))
		prop_box(Vector3(7.6, 0.28, cz + tz), Vector3(0.12, 0.56, 0.12), Color(0.25, 0.2, 0.15))
		prop_box(Vector3(7.6, 0.7, cz + tz), Vector3(0.14, 0.28, 0.14), Color(0.1, 0.55, 0.55))
		prop_box(Vector3(7.5, 0.6, cz + tz + 0.25), Vector3(0.08, 0.1, 0.08), Color(0.9, 0.8, 0.5))
		for sx in [6.7, 8.5]:
			prop_box(Vector3(sx, 0.3, cz + tz), Vector3(0.45, 0.06, 0.45), Color(0.6, 0.45, 0.25))
			prop_box(Vector3(sx + (0.2 if sx < 7.0 else -0.2) * -1.0, 0.65, cz + tz), Vector3(0.05, 0.6, 0.45), Color(0.5, 0.36, 0.2))
			seats.append({"pos": Vector3(sx, 0.16, cz + tz), "face": (PI / 2.0 if sx < 7.0 else -PI / 2.0)})
	venues.append({"kind": "cafe", "pos": Vector3(7.6, 0, cz), "r": 5.5, "seats": seats, "table": Vector3(7.6, 0.7, cz - 2.0)})
	shisha_smoke = CPUParticles3D.new()
	shisha_smoke.position = Vector3(7.6, 1.0, cz - 2.0)
	shisha_smoke.emitting = false
	shisha_smoke.amount = 40
	shisha_smoke.lifetime = 2.5
	shisha_smoke.direction = Vector3(0, 1, 0)
	shisha_smoke.initial_velocity_min = 0.3
	shisha_smoke.initial_velocity_max = 0.6
	shisha_smoke.gravity = Vector3(0, 0.1, 0)
	var sm := SphereMesh.new()
	sm.radius = 0.12
	sm.height = 0.24
	shisha_smoke.mesh = sm
	var smm := StandardMaterial3D.new()
	smm.albedo_color = Color(0.9, 0.9, 0.9, 0.5)
	smm.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	sm.material = smm
	shisha_smoke.scale_amount_min = 0.5
	shisha_smoke.scale_amount_max = 2.0
	add_child(shisha_smoke)
	_mk_npc("worker", Vector3(8.5, 0.16, cz + 2.0), "stand").rotation.y = -PI / 2.0
	_mk_npc("casual_2", Vector3(6.7, 0.16, cz - 2.0), "stand").rotation.y = PI / 2.0
	# pharmacy booth, west
	var pz := 10.0
	prop_box(Vector3(-8.0, 1.2, pz), Vector3(1.8, 2.4, 2.6), Color(0.95, 0.95, 0.95))
	prop_box(Vector3(-8.0, 2.5, pz), Vector3(1.9, 0.12, 2.7), Color(0.1, 0.55, 0.3))
	prop_box(Vector3(-7.05, 1.6, pz), Vector3(0.05, 0.9, 0.3), Color(0.1, 0.7, 0.3))
	prop_box(Vector3(-7.05, 1.6, pz), Vector3(0.05, 0.3, 0.9), Color(0.1, 0.7, 0.3))
	prop_box(Vector3(-7.05, 0.95, pz), Vector3(0.05, 0.5, 1.8), Color(0.2, 0.3, 0.35))
	make_sign_board(self, "sign_venue_pharmacy24", Vector3(-7.04, 2.85, pz), PI / 2.0, 0.62, 2.5, Color(0.08, 0.3, 0.15))
	venues.append({"kind": "pharm", "pos": Vector3(-6.4, 0, pz), "r": 2.4})
	# food kiosk, east
	var fz := -14.0
	prop_box(Vector3(8.0, 1.1, fz), Vector3(1.8, 2.2, 2.4), Color(0.9, 0.55, 0.12))
	prop_box(Vector3(8.0, 2.3, fz), Vector3(2.0, 0.12, 2.6), Color(0.6, 0.2, 0.1))
	prop_box(Vector3(7.05, 1.0, fz), Vector3(0.05, 0.5, 1.6), Color(0.3, 0.2, 0.1))
	make_sign_board(self, "sign_venue_kiosk", Vector3(7.02, 2.82, fz), -PI / 2.0, 0.8, 2.4, Color(0.3, 0.2, 0.05))
	venues.append({"kind": "food", "pos": Vector3(6.4, 0, fz), "r": 2.4})
	# mechanic, west
	var mz := -36.0
	prop_box(Vector3(-8.0, 2.7, mz), Vector3(2.8, 0.14, 6.0), Color(0.15, 0.3, 0.6))
	for dz in [-2.8, 2.8]:
		prop_box(Vector3(-6.7, 1.3, mz + dz), Vector3(0.12, 2.6, 0.12), Color(0.3, 0.3, 0.3))
	make_sign_board(self, "sign_venue_workshop", Vector3(-6.62, 3.4, mz), PI / 2.0, 1.05, 4.6, Color(0.1, 0.12, 0.16))
	venues.append({"kind": "mech", "pos": Vector3(-5.0, 0, mz), "r": 5.5})
	# night lighting: doorway lamps on the shop fronts and street lamps down the road
	add_night_light(Vector3(6.6, 2.4, cz), Color(1, 0.78, 0.45), 1.8, 8.0)
	add_night_light(Vector3(-6.9, 2.2, pz), Color(0.85, 1, 0.9), 1.2, 6.0)
	add_night_light(Vector3(6.9, 2.1, fz), Color(1, 0.7, 0.35), 1.5, 7.0)
	add_night_light(Vector3(-6.5, 2.5, mz), Color(0.9, 0.95, 1), 1.3, 8.0)
	for i in 7:
		var lz := -54.0 + i * 18.0
		var side := 1.0 if i % 2 == 0 else -1.0
		prop_box(Vector3(8.9 * side, 2.6, lz), Vector3(0.12, 5.2, 0.12), Color(0.28, 0.28, 0.3))
		prop_box(Vector3(8.9 * side, 5.2, lz), Vector3(0.5, 0.16, 0.3), Color(0.3, 0.3, 0.32))
		add_night_light(Vector3(8.9 * side, 4.95, lz), Color(1, 0.82, 0.5), 2.4, 13.0)

func hurt_player(a: float) -> void:
	if dead_t > 0.0 or arrested:
		return
	health -= a
	if health <= 0.0:
		health = 0.0
		if stars > 0:
			begin_arrest()
		else:
			dead_t = 3.5

func respawn() -> void:
	if mode == "car":
		exit_car(true)
	mode = "foot"
	pmodel.position.y = 0
	health = 100.0
	cash = int(cash / 2)
	heat = 0.0
	stars = 0
	for c in cops:
		c.queue_free()
	cops.clear()
	player.position = Vector3(0, 0.05, HALF_LEN - 14)
	if missions != null:
		missions.call("on_player_down")
	toast("اتعالجت في المستشفى وخسرت نص فلوسك")

func _uniform(n: Node3D) -> void:
	for c in n.find_children("*", "MeshInstance3D", true, false):
		var mi: MeshInstance3D = c
		for si in mi.mesh.get_surface_count():
			var mat: Material = mi.get_active_material(si)
			if mat is StandardMaterial3D:
				var d: StandardMaterial3D = mat.duplicate()
				var rn := d.resource_name.to_lower()
				if rn.contains("topmat") or rn.contains("shirt"):
					d.albedo_color = Color(0.88, 0.86, 0.79)
				elif rn.contains("bottommat") or rn.contains("pant"):
					d.albedo_color = Color(0.10, 0.12, 0.20)
				elif rn.contains("shoesmat"):
					d.albedo_color = Color(0.06, 0.05, 0.05)
				elif rn.contains("body") and not rn.contains("bodymat"):
					d.albedo_color = Color(0.40, 0.45, 0.70)
				if OS.get_environment("UNIFDBG") != "":
					print("UNIFMAT ", rn)
				mi.set_surface_override_material(si, d)

func _police_mark(n: Node3D) -> void:
	var cap := MeshInstance3D.new()
	var cm := CylinderMesh.new()
	cm.top_radius = 0.118
	cm.bottom_radius = 0.125
	cm.height = 0.075
	cm.radial_segments = 16
	cap.mesh = cm
	var capmat := StandardMaterial3D.new()
	capmat.albedo_color = Color(0.07, 0.08, 0.11)
	capmat.roughness = 0.45
	capmat.metallic = 0.1
	cap.material_override = capmat
	cap.position = Vector3(0, 1.735, 0.01)
	n.add_child(cap)
	var vis := MeshInstance3D.new()
	var vm := BoxMesh.new()
	vm.size = Vector3(0.23, 0.022, 0.13)
	vis.mesh = vm
	vis.material_override = capmat
	vis.position = Vector3(0, 1.70, 0.11)
	n.add_child(vis)

func begin_arrest() -> void:
	if arrested or dead_t > 0.0 or mode == "car":
		return
	arrested = true
	arrest_t = 5.0
	health = max(health, 12.0)
	attack_t = 0.0
	var base := player.position
	var offs := [Vector3(1.05, 0.0, -0.15), Vector3(-1.05, 0.0, -0.15)]
	for i in offs.size():
		var o: Node3D = _mk_npc("Alex", Vector3(base.x + offs[i].x, 0.16, base.z + offs[i].z), "stand")
		o.set_meta("st", "stand")
		o.rotation.y = (-0.45 if i == 0 else 0.45)
		_uniform(o)
		_police_mark(o)
		arrest_npcs.append(o)
	pmodel.rotation.y = 0.0
	var spot := OmniLight3D.new()
	spot.position = base + Vector3(0.0, 3.1, 0.6)
	spot.light_color = Color(1.0, 0.96, 0.88)
	spot.light_energy = 2.6
	spot.omni_range = 9.0
	add_child(spot)
	arrest_spot = spot

func release_arrest() -> void:
	arrested = false
	arrest_t = 0.0
	for n in arrest_npcs:
		npcs.erase(n)
		n.queue_free()
	arrest_npcs.clear()
	if arrest_spot != null:
		arrest_spot.queue_free()
		arrest_spot = null
	for c in cops:
		c.queue_free()
	cops.clear()
	heat = 0.0
	stars = 0
	cash = int(cash / 2)
	health = 100.0
	if mode == "car":
		exit_car(true)
	mode = "foot"
	pmodel.visible = true
	pmodel.position.y = 0
	player.position = Vector3(0, 0.05, HALF_LEN - 14)
	if missions != null:
		missions.call("on_player_down")
	toast("طلعت بكفالة — خسرت نص فلوسك")

func start_attack(kind: String) -> void:
	if attack_t > 0.0 or dead_t > 0.0 or arrested or mode == "car":
		return
	if mode == "seated":
		stand_up()
	if kind == "Punch":
		combo = combo + 1 if combo_t > 0.0 else 1
		combo_t = 1.0
		if combo % 3 == 0:
			kind = "Kick"
	var an := pap.get_animation("g/" + kind)
	cur_anim = kind
	pap.play("g/" + kind, 0.05)
	pap.speed_scale = 1.6
	attack_t = min(an.length, 1.3) / 1.6
	hit_t = 0.28 if kind == "Punch" else 0.35
	set_meta("kind", kind)

func ko(n: Node3D) -> void:
	n.set_meta("st", "down")
	n.set_meta("t", 0.0)
	var tw := create_tween()
	tw.tween_property(n, "rotation:x", -PI / 2.0, 0.25)
	tw.parallel().tween_property(n, "position:y", 0.3, 0.25)
	var ap = n.get_meta("ap")
	if ap:
		ap.stop()
	heat += 0.6 * d_heat
	print("KO npc=", n.name, " pos=", n.position, " heat=", heat, " mode=", mode, " car=", (drive_car.position if drive_car != null else Vector3.ZERO), " spd=", car_speed, " stk=", get_stack().size())
	heat_decay = 0.0
	stars = min(5, int(ceil(heat)))
	var g := rng.randi_range(15, 45)
	cash += g
	toast("وقّعته! لقيت %d ج" % g)

func do_hit() -> void:
	_shot("punch" if cur_anim != "Kick" else "kick", player.position + Vector3(0, 1.2, 0), -4.0, 30.0)
	var fwd := Vector3(sin(pmodel.rotation.y), 0, cos(pmodel.rotation.y))
	var dmg := 1.0 if get_meta("kind", "Punch") == "Punch" else 1.6
	if missions != null:
		missions.foe_hit(player.position, fwd, dmg)
	for n in npcs:
		var st: String = n.get_meta("st")
		if st == "down":
			continue
		var d: Vector3 = n.position - player.position
		d.y = 0
		if d.length() < 2.1 and d.normalized().dot(fwd) > 0.2:
			n.set_meta("hp", float(n.get_meta("hp")) - dmg)
			n.position += d.normalized() * 0.35
			if cur_anim == "Kick":
				cam_shake(0.16, 0.16)
				hitstop(70)
			else:
				cam_shake(0.09, 0.11)
				hitstop(42)
			print("IMPACT hit anim=", cur_anim, " npc=", n.name, " dmg=", dmg)
			if Time.get_ticks_msec() - int(n.get_meta("bark_ms", -100000)) > 4000:
				n.set_meta("bark_ms", Time.get_ticks_msec())
				var vclip := "voice/npc1" if rng.randf() < 0.5 else "voice/npc2"
				_shot(vclip, n.position + Vector3(0, 1.5, 0), -12.0, 20.0)
				print("VOICE npc bark clip=", vclip, " npc=", n.name, " dist=", snappedf(d.length(), 0.1))
			fight_t = 16.0
			if float(n.get_meta("hp")) <= 0.0:
				ko(n)
			elif st != "fight":
				n.set_meta("st", "fight")
				n.set_meta("ft", 10.0)
				var ap = n.get_meta("ap")
				if ap:
					ap.speed_scale = 1.6

var sit_anim_res: Animation

func _sit_anim_for(m: Node3D, drive := false) -> Animation:
	if sit_anim_res == null:
		sit_anim_res = load("res://assets/anim/sit.tres")
	var a: Animation = sit_anim_res.duplicate(true)
	var sk: Skeleton3D = m.find_child("Skeleton3D", true, false)
	var pre := "mixamorig_"
	if sk:
		for bi in sk.get_bone_count():
			var bn := sk.get_bone_name(bi)
			if bn.ends_with("Hips"):
				pre = bn.substr(0, bn.length() - 4)
	var node_pre := "RootNode/Skeleton3D"
	var ap0: AnimationPlayer = m.find_child("AnimationPlayer", true, false)
	if ap0 != null and ap0.has_animation("g/Idle"):
		node_pre = String(ap0.get_animation("g/Idle").track_get_path(0)).split(":")[0]
	elif ap0 != null and sk != null:
		# NPC models only get the Walk clip, so derive the skeleton path directly
		var rp: Node = ap0.get_parent()
		if ap0.root_node != NodePath("") and ap0.has_node(ap0.root_node):
			rp = ap0.get_node(ap0.root_node)
		if rp != null:
			node_pre = str(rp.get_path_to(sk))
	if OS.get_environment("SITDBG") != "":
		print("SITPATH model=", m.name, " node_pre=", node_pre, " tracks=", a.get_track_count())
	for i in a.get_track_count():
		var p := a.track_get_path(i)
		var bone := String(p.get_concatenated_subnames())
		bone = bone.replace("mixamorig2_", "").replace("mixamorig_", "").replace("mixamorig", "")
		a.track_set_path(i, NodePath(node_pre + ":" + pre + bone))
	if drive:
		var av := 60.0
		var fv := 50.0
		var lg := 30.0
		if OS.get_environment("DRVLEG") != "":
			lg = float(OS.get_environment("DRVLEG"))
		if OS.get_environment("DRVA") != "":
			av = float(OS.get_environment("DRVA"))
		if OS.get_environment("DRVF") != "":
			fv = float(OS.get_environment("DRVF"))
		var axm := OS.get_environment("DRVAXIS")
		var lat := axm != "x" and axm != "z"
		var ax := Vector3(0, 0, 1)
		if axm == "x":
			ax = Vector3(1, 0, 0)
		var lx := Vector3(0, 0, 1)
		if OS.get_environment("DRVLAXIS") == "x":
			lx = Vector3(1, 0, 0)
		var lf := -1.0
		if OS.get_environment("DRVLF") == "0":
			lf = 1.0
		var right_sk := Vector3(1, 0, 0)
		if sk != null:
			var mb := sk.global_transform.affine_inverse() * m.global_transform
			right_sk = mb.basis.x.normalized()
		var leg_offs := {
			"LeftUpLeg": Quaternion(lx, deg_to_rad(lg)),
			"RightUpLeg": Quaternion(lx, deg_to_rad(lg)),
			"LeftLeg": Quaternion(lx, deg_to_rad(-lg * 1.5)),
			"RightLeg": Quaternion(lx, deg_to_rad(-lg * 1.5)),
		}
		var arm_offs := {
			"LeftArm": Quaternion(ax, deg_to_rad(-av)),
			"RightArm": Quaternion(ax, deg_to_rad(av)),
			"LeftForeArm": Quaternion(ax, deg_to_rad(-fv)),
			"RightForeArm": Quaternion(ax, deg_to_rad(fv)),
		}
		for t2 in a.get_track_count():
			if a.track_get_type(t2) != Animation.TYPE_ROTATION_3D:
				continue
			var bn2 := String(a.track_get_path(t2)).get_slice(":", 1)
			for kk in leg_offs.keys():
				if bn2.ends_with(kk):
					for k in a.track_get_key_count(t2):
						a.track_set_key_value(t2, k, a.track_get_key_value(t2, k) * leg_offs[kk])
			if not lat or sk == null:
				for kk in arm_offs.keys():
					if bn2.ends_with(kk):
						for k in a.track_get_key_count(t2):
							a.track_set_key_value(t2, k, a.track_get_key_value(t2, k) * arm_offs[kk])
				continue
			if bn2.find("Arm") < 0:
				continue
			var bi2 := sk.find_bone(bn2)
			if bi2 < 0:
				continue
			var al: Vector3 = (sk.get_bone_global_rest(bi2).basis.inverse() * right_sk).normalized()
			var lsgn := -1.0 if bn2.find("Left") >= 0 else 1.0
			lsgn *= lf
			var ang := deg_to_rad(av) * lsgn
			if bn2.ends_with("ForeArm"):
				ang = deg_to_rad(fv) * lsgn
			var q := Quaternion(al, ang)
			for k in a.track_get_key_count(t2):
				a.track_set_key_value(t2, k, a.track_get_key_value(t2, k) * q)
	if OS.get_environment("SITDBG") != "":
		print("SITDBG pre=", pre, " track0=", a.track_get_path(0), " bones=", sk.get_bone_name(0), ",", sk.get_bone_name(1))
	return a

func _pose_seated(on: bool) -> void:
	var ap: AnimationPlayer = pmodel.find_child("AnimationPlayer", true, false)
	if ap == null:
		return
	if on:
		if ap.has_animation_library("sitlib"):
			ap.remove_animation_library("sitlib")
		var lib := AnimationLibrary.new()
		lib.add_animation("sit", _sit_anim_for(pmodel))
		ap.add_animation_library("sitlib", lib)
		if OS.get_environment("SITDBG") != "":
			var sk2: Skeleton3D = pmodel.find_child("Skeleton3D", true, false)
			print("SITDBG idle0=", pap.get_animation("g/Idle").track_get_path(0),
				" skpath=", (sk2.get_path() if sk2 else NodePath("?")),
				" rootnode=", ap.root_node)
		ap.play("sitlib/sit")
		if OS.get_environment("SITDBG") != "":
			print("SITDBG ap=", ap.get_path(), " playing=", ap.current_animation, " libs=", ap.get_animation_library_list(), " same_as_pap=", ap == pap)
	else:
		ap.stop()
		ap.play("Idle")

func sit_down(seat: Dictionary) -> void:
	mode = "seated"
	seat_info = seat
	player.position = seat["pos"]
	pmodel.rotation.y = seat["face"]
	pmodel.position.y = 0.0
	_pose_seated(true)
	toast("قعدت على القهوة")

func stand_up() -> void:
	mode = "foot"
	pmodel.position.y = 0
	_pose_seated(false)
	play("Idle")
	player.position.x = clamp(player.position.x - 0.3, -8.6, 8.6)

func order(kind: String) -> void:
	if kind == "tea":
		if cash < 10:
			toast("مفيش فلوس كفاية")
		else:
			cash -= 10
			health = min(100.0, health + 5.0)
			toast("شاي سخن، الصحة +5")
	else:
		if cash < 25:
			toast("مفيش فلوس كفاية")
		else:
			cash -= 25
			health = min(100.0, health + 8.0)
			shisha_smoke.emitting = true
			get_tree().create_timer(5.0).timeout.connect(func(): shisha_smoke.emitting = false)
			toast("شيشة تفاحتين، الصحة +8")

func nearest_car() -> Node3D:
	var best: Node3D = null
	var bd := 3.6
	var all: Array = []
	all.append_array(traffic)
	all.append_array(parked)
	all.append_array(cops)
	for c in all:
		var d := Vector2(c.position.x - player.position.x, c.position.z - player.position.z).length()
		if d < bd:
			bd = d
			best = c
	return best

func enter_car(c: Node3D) -> void:
	traffic.erase(c)
	parked.erase(c)
	if cops.has(c):
		cops.erase(c)
		c.set_meta("cop", true)
		heat = max(heat, 2.0)
		stars = max(stars, 2)
		toast("سرقت عربية بوليس!")
	else:
		toast("ركبت العربية، اسحب لفوق للبنزين ولتحت للفرامل")
	drive_car = c
	if c == taxi_car:
		taxi_ride = true
		taxi_ride_t = 0.0
		taxi_line2 = false
		var ti := rng.randi_range(0, 3)
		taxi_last = ti
		_voice2d("voice/taxi%d" % (ti + 1), -12.0)
		print("VOICE taxi line1 clip=voice/taxi", ti + 1)
	if up_paint > 0:
		apply_paint(c)
	car_speed = 0.0
	mode = "car"
	pmodel.visible = false
	var dv = c.get_meta("driver", null)
	if dv != null:
		dv.visible = false

func exit_car(silent := false) -> void:
	if drive_car == null:
		return
	var ry := drive_car.rotation.y
	var side := Vector3(cos(ry), 0, -sin(ry)) * 2.0
	player.position = Vector3(clamp(drive_car.position.x + side.x, -8.5, 8.5), 0.05, drive_car.position.z + side.z)
	pmodel.visible = true
	var dv2 = drive_car.get_meta("driver", null)
	if dv2 != null:
		dv2.visible = true
	parked.append(drive_car)
	drive_car = null
	car_speed = 0.0
	if engine_p != null:
		engine_p.stop()
	taxi_ride = false
	mode = "foot"

func do_action() -> void:
	if missions != null and missions.consume_action():
		return
	if missions != null and missions.state == "choice":
		return
	if dead_t > 0.0 or arrested:
		return
	if mode == "car":
		for v in venues:
			if v["kind"] == "mech" and Vector2(drive_car.position.x - v["pos"].x, drive_car.position.z - v["pos"].z).length() < v["r"]:
				if cash < 40:
					toast("الميكانيكي عايز 40 ج")
				else:
					cash -= 40
					drive_car.set_meta("hp", 100.0)
					toast("الميكانيكي صلّح العربية")
				return
		if absf(car_speed) < 3.0:
			exit_car()
		return
	if mode == "seated":
		stand_up()
		return
	match prompt_kind:
		"up_engine":
			if cash < 300:
				toast("الموتور بـ ٣٠٠ ج ومعاكش")
			else:
				cash -= 300
				up_engine = 1
				toast("الموتور اتظبط — سحب وسرعة أعلى")
				save_game()
		"up_tyres":
			if cash < 200:
				toast("الكاوتش بـ ٢٠٠ ج")
			else:
				cash -= 200
				up_tyres = 1
				toast("كاوتش جديد — تحكم أحسن")
				save_game()
		"up_paint":
			if cash < 150:
				toast("الرش بـ ١٥٠ ج")
			else:
				cash -= 150
				up_paint = 1
				var pc = nearest_car()
				if pc != null:
					apply_paint(pc)
				toast("رشيت العربية")
				save_game()
		"job": job_start()
		"mission": missions.start(mission_idx)
		"car": enter_car(prompt_obj)
		"sit": sit_down(prompt_obj)
		"pharm":
			if health >= 99.0: toast("صحتك كاملة")
			elif cash < 60: toast("العلاج بـ 60 ج ومعاكش")
			else:
				cash -= 60
				health = min(100.0, health + 60.0)
				toast("اشتريت علاج، الصحة +60")
		"food":
			if health >= 99.0: toast("صحتك كاملة")
			elif cash < 15: toast("الساندوتش بـ 15 ج")
			else:
				cash -= 15
				health = min(100.0, health + 25.0)
				toast("فول وطعمية، الصحة +25")

func update_prompt() -> void:
	prompt = ""
	prompt_kind = ""
	prompt_obj = null
	if mode == "seated" or dead_t > 0.0 or arrested:
		return
	if mode == "car":
		for v in venues:
			if v["kind"] == "mech" and Vector2(drive_car.position.x - v["pos"].x, drive_car.position.z - v["pos"].z).length() < v["r"]:
				prompt = "صلّح العربية (40 ج)"
				return
		if absf(car_speed) < 3.0:
			prompt = "انزل"
		return
	var pp := player.position
	for v in venues:
		if v["kind"] == "mech" and Vector2(v["pos"].x - pp.x, v["pos"].z - pp.z).length() < 6.0:
			var uk := upgrade_next()
			if uk == "":
				prompt = "الورشة — كل حاجة مظبوطة"
				prompt_kind = ""
			else:
				prompt = {"up_engine": "ترقية موتور — ٣٠٠ ج", "up_tyres": "ترقية كاوتش — ٢٠٠ ج", "up_paint": "رش العربية — ١٥٠ ج"}[uk]
				prompt_kind = uk
			return
	var mp: String = missions.prompt_for(pp) if missions != null else ""
	if mp != "" and mode == "foot":
		prompt = mp
		prompt_kind = "mission"
		return
	if job_stage == 0 and Vector2(job_giver.x - pp.x, job_giver.z - pp.z).length() < 3.2:
		prompt = "خد أوردر التوصيل"
		prompt_kind = "job"
		return
	for v in venues:
		if v["kind"] == "cafe":
			var bs = null
			var bd := 1.6
			for s in v["seats"]:
				var d := Vector2(s["pos"].x - pp.x, s["pos"].z - pp.z).length()
				if d < bd:
					bd = d
					bs = s
			if bs != null:
				prompt = "اقعد"
				prompt_kind = "sit"
				prompt_obj = bs
				return
		elif Vector2(v["pos"].x - pp.x, v["pos"].z - pp.z).length() < v["r"] and v["kind"] != "mech":
			prompt = "صيدلية: علاج 60 ج" if v["kind"] == "pharm" else "كشك: أكل 15 ج"
			prompt_kind = v["kind"]
			return
	var c := nearest_car()
	if c != null:
		prompt = "اركب"
		prompt_kind = "car"
		prompt_obj = c

func _input(ev: InputEvent) -> void:
	var vp := get_viewport().get_visible_rect().size
	if ev is InputEventKey and ev.pressed and not ev.echo and missions != null and missions.state == "choice":
		if ev.keycode == KEY_1: missions.choose(0)
		if ev.keycode == KEY_2: missions.choose(1)
		return
	if ev is InputEventKey and ev.pressed and not ev.echo:
		if ev.keycode == KEY_F: do_action()
		if ev.keycode == KEY_1 and mode == "seated": order("tea")
		if ev.keycode == KEY_2 and mode == "seated": order("shisha")
		if ev.keycode == KEY_P: phone_open = not phone_open
	if ev is InputEventScreenTouch:
		var t: InputEventScreenTouch = ev
		var p := t.position * (vp / Vector2(get_window().size))
		if t.pressed:
			if missions != null and not title_on and missions.tap(p):
				return
			if title_on:
				if hud.call("start_rect", vp).has_point(p):
					title_on = false
				return
			if phone_open:
				var pk: String = hud.call("phone_tap", p)
				if pk != "":
					phone_tap(pk)
					return
			var b: String = hud.call("button_at", p)
			if b == "punch": start_attack("Punch")
			elif b == "kick": start_attack("Kick")
			elif b == "run": run_toggle = not run_toggle
			elif b == "act": do_action()
			elif b == "tea": order("tea")
			elif b == "shisha": order("shisha")
			elif b == "stand": stand_up()
			elif b == "phone": phone_open = not phone_open
			elif p.x < vp.x * 0.45 and stick_id == -1:
				stick_id = t.index
				stick_origin = p
				stick_pos = p
			elif b == "" and look_id == -1:
				look_id = t.index
		else:
			if t.index == stick_id:
				stick_id = -1
				stick_vec = Vector2.ZERO
			if t.index == look_id:
				look_id = -1
	elif ev is InputEventScreenDrag:
		var d: InputEventScreenDrag = ev
		var p2 := d.position * (vp / Vector2(get_window().size))
		if d.index == stick_id:
			stick_pos = p2
			var off := (p2 - stick_origin)
			stick_vec = (off / 90.0).limit_length(1.0)
		elif d.index == look_id:
			cam_yaw -= d.relative.x * 0.006
			cam_pitch = clamp(cam_pitch + d.relative.y * 0.004, 0.08, 0.9)

var ped_t: Node3D

func _physics_process(dt: float) -> void:
	if OS.get_environment("PEDTEST") != "" or OS.get_environment("TREETEST") != "":
		var tree_mode := OS.get_environment("TREETEST") != ""
		if walk_ticks == 0:
			title_on = false
			cam_yaw = 0.0
			stick_id = 0
			if tree_mode:
				player.position = Vector3(6.6, 0.2, 6.0)
			else:
				for n in npcs:
					n.set_meta("st", "stand")
					n.set_meta("chase", false)
				ped_t = npcs[0]
				ped_t.global_position = Vector3(0, 0.16, 20.0)
				player.position = Vector3(0, 0.2, 25.0)
			walk_ticks = 1
		walk_ticks += 1
		if not tree_mode and ped_t != null:
			ped_t.global_position = Vector3(0, 0.16, 20.0)
			ped_t.rotation.y = 0.0
		stick_vec = Vector2(0.0, -1.0)
		if walk_ticks % 15 == 0:
			print("SOLIDTEST tree=", tree_mode, " tick=", walk_ticks, " pos=", player.position, " ped=", (ped_t.global_position if ped_t != null else Vector3.ZERO), " kids=", (ped_t.get_child_count() if ped_t != null else -1), " mask=", player.collision_mask)
		if walk_ticks == 120:
			get_viewport().get_texture().get_image().save_png("/tmp/shot_%s.png" % ("treestop" if tree_mode else "pedstop"))
		if walk_ticks > 160:
			get_tree().quit()
	elif OS.get_environment("TREEFALL") != "":
		if walk_ticks == 0:
			title_on = false
			var tz := -20.0
			var bd := 999.0
			for t in trees:
				if float(t["pos"].x) < 0.0:
					continue
				var dz := absf(float(t["pos"].z) - tz)
				if dz < bd:
					bd = dz
					tree_t = t
			if tree_t != null:
				var c2 = null
				for pcc in parked:
					if is_instance_valid(pcc) and not bool(pcc.get_meta("blown", false)):
						c2 = pcc
						break
				if c2 != null:
					c2.position = Vector3(6.9, 0.0, float(tree_t["pos"].z) + 15.0)
					c2.rotation.y = PI
					enter_car(c2)
					print("TREEFALL car=", c2.name, " tree=", tree_t["pos"])
			walk_ticks = 1
		walk_ticks += 1
		stick_id = 0
		stick_vec = Vector2(0.0, -1.0)
		if tree_t != null and bool(tree_t["fallen"]) and drive_car != null and walk_ticks > 160:
			stick_vec = Vector2.ZERO
			car_speed = 0.0
			if walk_ticks == 170:
				drive_car.position = Vector3(2.0, 0.0, float(tree_t["pos"].z) + 7.0)
				drive_car.rotation.y = atan2(4.6, -7.0)
				car_speed = 0.0
			if walk_ticks == 210:
				print("TREEFALL frame mode=", mode, " player=", player.position)
				get_viewport().get_texture().get_image().save_png("/tmp/shot_treedown.png")
		if walk_ticks % 30 == 0:
			print("TREEFALL t=", walk_ticks, " car=", (drive_car.position if drive_car != null else Vector3.ZERO), " speed=", snappedf(car_speed, 0.1), " tree_hits=", (tree_t["hits"] if tree_t != null else -1), " fallen=", (tree_t["fallen"] if tree_t != null else false))
		if walk_ticks == 999:
			get_viewport().get_texture().get_image().save_png("/tmp/shot_treedown_b.png")
		if walk_ticks > 340:
			get_tree().quit()
	elif OS.get_environment("AUTOWALK") != "":
		if walk_ticks == 0:
			player.position = Vector3(130, 0.2, -84)
			cam_yaw = 0.0
			stick_id = 0
			title_on = false
		walk_ticks += 1
		stick_vec = Vector2(0.0, -1.0)
		if walk_ticks % 60 == 0:
			print("WALK ", walk_ticks, " pos=", player.position)
		if walk_ticks > 540:
			get_tree().quit()
	if shot != "":
		shot_t += dt
		_world(dt)
		update_prompt()
		if OS.get_environment("STARSHOT") != "":
			stars = 3
			stars_flash_t = 0.2
		if OS.get_environment("PURSHOT") != "" and not expl_test_done:
			expl_test_done = true
			_pursuit_shot_spawn()
		if OS.get_environment("EXPLSHOT") != "":
			if shot_t > 1.00 and not expl_test_done:
				expl_test_done = true
				_expl_shot_spawn()
			if shot_t > 1.12 and not expl_shot_a:
				expl_shot_a = true
				get_viewport().get_texture().get_image().save_png("/tmp/shot_%s_a.png" % OS.get_environment("SHOTNAME"))
			if shot_t > 1.60 and not expl_shot_c:
				expl_shot_c = true
				get_viewport().get_texture().get_image().save_png("/tmp/shot_%s_c.png" % OS.get_environment("SHOTNAME"))
			if shot_t > 2.80:
				get_viewport().get_texture().get_image().save_png("/tmp/shot_%s_b.png" % OS.get_environment("SHOTNAME"))
				get_tree().quit()
			return
		if shot_t > 1.8:
			get_viewport().get_texture().get_image().save_png("/tmp/shot_%s.png" % OS.get_environment("SHOTNAME"))
			get_tree().quit()
		return
	_world(dt)
	if msg_t > 0.0: msg_t -= dt
	if combo_t > 0.0: combo_t -= dt
	if fight_t > 0.0: fight_t -= dt
	if dead_t > 0.0:
		dead_t -= dt
		if dead_t <= 0.0:
			respawn()
	if arrested and arrest_t < 900.0:
		arrest_t -= dt
		if arrest_t <= 0.0:
			release_arrest()
	update_prompt()
	var sv := stick_vec
	if stick_id == -1:
		var kx := int(Input.is_key_pressed(KEY_D)) - int(Input.is_key_pressed(KEY_A))
		var ky := int(Input.is_key_pressed(KEY_S)) - int(Input.is_key_pressed(KEY_W))
		sv = Vector2(kx, ky)
		if Input.is_key_pressed(KEY_J): start_attack("Punch")
		if Input.is_key_pressed(KEY_K): start_attack("Kick")
		if Input.is_key_pressed(KEY_Q): cam_yaw += dt * 1.8
		if Input.is_key_pressed(KEY_E): cam_yaw -= dt * 1.8
	if title_on:
		sv = Vector2.ZERO
		cam_yaw += dt * 0.10
	var tgt := player.position + Vector3(0, 1.5, 0)
	var dist := 5.2
	if mode == "car":
		_drive(dt, sv)
		tgt = drive_car.position + Vector3(0, 1.2, 0)
		dist = 8.0
		cam_yaw = lerp_angle(cam_yaw, drive_car.rotation.y + PI, min(1.0, dt * 3.0))
		cam_pitch = 0.3
	else:
		_walk(dt, sv)
	var off := Vector3(sin(cam_yaw) * cos(cam_pitch), sin(cam_pitch), cos(cam_yaw) * cos(cam_pitch)) * dist
	cam.position = cam.position.lerp(tgt + off, min(1.0, dt * 10.0))
	cam.look_at(tgt)
	if shake_t > 0.0:
		shake_t -= dt
		var kk: float = clampf(shake_t / maxf(shake_dur, 0.01), 0.0, 1.0)
		var aa: float = shake_amp * kk * kk
		cam.position += Vector3(rng.randf_range(-aa, aa), rng.randf_range(-aa, aa) * 0.75, rng.randf_range(-aa, aa))
		cam.rotate_object_local(Vector3(0, 0, 1), rng.randf_range(-aa, aa) * 0.10)
	elif shake_amp > 0.0:
		shake_amp = 0.0

func _walk(dt: float, sv: Vector2) -> void:
	var move := Vector3.ZERO
	if sv.length() > 0.15 and dead_t <= 0.0 and not arrested and mode == "foot":
		move = Vector3(sv.x, 0, sv.y).rotated(Vector3.UP, cam_yaw)
	var run := run_toggle or sv.length() > 0.85 or Input.is_key_pressed(KEY_SHIFT)
	var speed := 0.0
	if mode == "seated":
		player.position = seat_info["pos"]
		return
	if attack_t > 0.0:
		attack_t -= dt
		if hit_t > 0.0:
			hit_t -= dt
			if hit_t <= 0.0:
				do_hit()
		if attack_t <= 0.0:
			cur_anim = ""
	else:
		if move.length() > 0.1:
			speed = 6.8 if run else 2.4
			play("Run" if run else "Walk", 1.0)
			pmodel.rotation.y = lerp_angle(pmodel.rotation.y, atan2(move.x, move.z), min(1.0, dt * 12.0))
		else:
			play("Idle")
	var vel := player.velocity
	var dirm := move.normalized() if move.length() > 0.01 else Vector3.ZERO
	vel.x = dirm.x * speed
	vel.z = dirm.z * speed
	vel.y -= 20.0 * dt
	if player.is_on_floor():
		vel.y = -0.1
	player.velocity = vel
	player.move_and_slide()
	if speed > 0.1 and player.is_on_floor():
		step_t -= dt
		if step_t <= 0.0:
			step_t = 0.3 if run else 0.46
			_shot("step1" if rng.randf() < 0.5 else "step2", player.position, -13.0, 12.0)
	else:
		step_t = 0.0
	if player.position.z > -70.0:
		player.position.x = clampf(player.position.x, -8.6, 8.6)
		player.position.z = clampf(player.position.z, -70.0, HALF_LEN - 1)
	else:
		player.position.x = clampf(player.position.x, -228.0, 228.0)
		player.position.z = clampf(player.position.z, -288.0, -70.0)

func _drive(dt: float, sv: Vector2) -> void:
	var c := drive_car
	var hp: float = c.get_meta("hp", 100.0)
	var vmax := 22.0 * (0.45 + 0.55 * hp / 100.0) * (1.28 if up_engine > 0 else 1.0)
	var thr := -sv.y
	if dead_t > 0.0:
		thr = 0.0
	if thr > 0.2:
		if car_speed < -0.5: car_speed += 30.0 * dt
		else: car_speed = min(vmax, car_speed + (17.0 if up_engine > 0 else 12.0) * dt * thr)
	elif thr < -0.2:
		if car_speed > 0.5: car_speed -= 30.0 * dt
		else: car_speed = max(-6.0, car_speed - 7.0 * dt)
	else:
		car_speed = lerpf(car_speed, 0.0, min(1.0, 0.7 * dt))
	var steer := sv.x if dead_t <= 0.0 else 0.0
	c.rotation.y -= steer * clampf(car_speed / 6.0, -1.0, 1.0) * (1.9 if up_tyres > 0 else 1.5) * dt
	var fwd := Vector3(sin(c.rotation.y), 0, cos(c.rotation.y))
	c.position += fwd * car_speed * dt
	if c.position.z > -70.0:
		if absf(c.position.x) > 8.2:
			c.position.x = clampf(c.position.x, -8.2, 8.2)
			car_speed *= 0.8
			c.rotation.y = lerp_angle(c.rotation.y, 0.0 if cos(c.rotation.y) > 0 else PI, 0.1)
		if c.position.z > HALF_LEN - 3:
			c.position.z = clampf(c.position.z, -HALF_LEN + 3, HALF_LEN - 3)
			car_speed = -car_speed * 0.3
	else:
		var oldp := c.position
		c.position.x = clampf(c.position.x, -226.0, 226.0)
		c.position.z = clampf(c.position.z, -286.0, -70.0)
		for w in car_walls:
			if w.has_point(Vector2(c.position.x, c.position.z)):
				c.position = oldp
				car_speed = -car_speed * 0.3
				break
	# trees: one hit is damage and a lean, two bring it down
	for t in trees:
		if bool(t["fallen"]) or float(t["cool"]) > 0.0:
			continue
		var tp: Vector3 = t["pos"]
		var dd2 := Vector2(c.position.x - tp.x, c.position.z - tp.z)
		if dd2.length() < 1.5:
			var imp3 := absf(car_speed)
			var back := dd2.normalized() if dd2.length() > 0.01 else Vector2(0, 1)
			c.position.x += back.x * 0.9
			c.position.z += back.y * 0.9
			car_speed = -car_speed * 0.28
			if imp3 > 3.0:
				t["cool"] = 0.8
				c.set_meta("hp", maxf(0.0, float(c.get_meta("hp", 100.0)) - imp3 * 1.6))
				cam_shake(clampf(imp3 * 0.035, 0.10, 0.40), 0.30)
				if imp3 > 9.0:
					hitstop(55)
				_leaf_burst(tp + Vector3(0, 3.0, 0), 14)
				t["hits"] = int(t["hits"]) + 1
				var tg2: Node3D = t["node"]
				if int(t["hits"]) == 1:
					toast("خبطت الشجرة!")
					tg2.rotation.z = 0.14 * (1.0 if back.x >= 0.0 else -1.0)
					tg2.rotation.x = 0.05 * signf(back.y)
					print("TREE hit1 imp=", snappedf(imp3, 0.1), " car_hp=", c.get_meta("hp"))
				else:
					toast("الشجرة وقعت!")
					t["fallen"] = true
					var tb: StaticBody3D = t["body"]
					tb.queue_free()
					tg2.rotation.y = 0.0
					tg2.rotation.x = 0.0
					tg2.rotation.z = 1.45 if back.x > 0.0 else -1.45
					_leaf_burst(tp + Vector3(0, 2.0, 0), 26)
					print("TREE fell imp=", snappedf(imp3, 0.1), " car_hp=", c.get_meta("hp"))
				_car_hp_fx(c)
	# collisions with other cars
	var others: Array = []
	others.append_array(traffic)
	others.append_array(parked)
	others.append_array(cops)
	others.append_array(hostile)
	for o in others:
		var d := Vector2(c.position.x - o.position.x, c.position.z - o.position.z)
		if d.length() < 2.3:
			var imp := absf(car_speed)
			if imp > 2.0:
				c.set_meta("hp", maxf(0.0, hp - imp * 1.2))
				toast("خبطت!")
				cam_shake(clampf(imp * 0.035, 0.10, 0.42), 0.28)
				if imp > 9.0:
					hitstop(55)
				print("IMPACT crash imp=", snappedf(imp, 0.1), " car_hp=", c.get_meta("hp"))
				_car_hp_fx(c)
			var push := d.normalized() if d.length() > 0.01 else Vector2(1, 0)
			c.position.x += push.x * 0.5
			c.position.z += push.y * 0.5
			car_speed *= -0.3
	# run over pedestrians
	if absf(car_speed) > 5.0:
		for n in npcs:
			if n.get_meta("st") != "down" and Vector2(n.position.x - c.position.x, n.position.z - c.position.z).length() < 1.7:
				ko(n)
	player.position = c.position
	if engine_p != null:
		engine_p.position = c.position + Vector3(0, 0.4, 0)
		engine_p.pitch_scale = 0.65 + clampf(absf(car_speed) / 22.0, 0.0, 1.0) * 1.15
		if not engine_p.playing:
			engine_p.play()
	if mode == "car" and drive_car != null:
		pass

func _world(dt: float) -> void:
	for t in trees:
		if float(t["cool"]) > 0.0:
			t["cool"] = float(t["cool"]) - dt
	_taxi_update(dt)
	_taxi_ride_talk(dt)
	_job_update(dt)
	var gather: bool = fight_t > 0.0
	for n in npcs:
		var st: String = n.get_meta("st")
		var ap = n.get_meta("ap")
		var to_p: Vector3 = player.position - n.position
		to_p.y = 0
		var dl := to_p.length()
		if st == "walk":
			var dir: float = n.get_meta("dir")
			n.position.z += dir * 1.2 * dt
			if abs(n.position.z) > HALF_LEN - 3:
				n.set_meta("dir", -dir)
				n.rotation.y = 0.0 if dir < 0 else PI
			if gather and dl < 26.0 and shot == "":
				n.set_meta("st", "watch")
				n.set_meta("wt", rng.randf_range(9.0, 16.0))
				n.set_meta("chase", rng.randf() < 0.35)
		elif st == "watch":
			var want: Vector3 = player.position + Vector3(sin(n.get_meta("ring")), 0, cos(n.get_meta("ring"))) * float(n.get_meta("rad"))
			want.x = clampf(want.x, -8.6, 8.6)
			var dd: Vector3 = want - n.position
			dd.y = 0
			if dd.length() > 0.4:
				n.position += dd.normalized() * 2.6 * dt
				if ap: ap.speed_scale = 1.4
			elif ap:
				ap.speed_scale = 0.0
			if dl > 0.1:
				n.rotation.y = lerp_angle(n.rotation.y, atan2(to_p.x, to_p.z), min(1.0, dt * 6.0))
			n.set_meta("wt", float(n.get_meta("wt")) - dt)
			if n.get_meta("chase") and dl > 7.0:
				n.set_meta("st", "chase")
				n.set_meta("ft", 6.0)
				if ap: ap.speed_scale = 2.2
			elif float(n.get_meta("wt")) <= 0.0 or not gather:
				n.set_meta("st", "walk")
				n.set_meta("dir", 1.0 if rng.randf() < 0.5 else -1.0)
				n.rotation.y = 0.0 if n.get_meta("dir") > 0 else PI
				if ap: ap.speed_scale = 1.0
		elif st == "chase":
			if dl > 2.8:
				n.position += to_p.normalized() * 4.8 * dt
			elif ap:
				ap.speed_scale = 0.0
			n.rotation.y = lerp_angle(n.rotation.y, atan2(to_p.x, to_p.z), min(1.0, dt * 8.0))
			n.set_meta("ft", float(n.get_meta("ft")) - dt)
			if float(n.get_meta("ft")) <= 0.0:
				n.set_meta("chase", false)
				n.set_meta("st", "walk")
				n.set_meta("dir", 1.0 if rng.randf() < 0.5 else -1.0)
				n.rotation.y = 0.0 if n.get_meta("dir") > 0 else PI
				if ap: ap.speed_scale = 1.0
		elif st == "fight":
			fight_t = maxf(fight_t, 4.0) if mode != "car" else fight_t
			n.rotation.y = lerp_angle(n.rotation.y, atan2(to_p.x, to_p.z), min(1.0, dt * 8.0))
			if dl > 1.4 and mode != "car":
				n.position += to_p.normalized() * 3.2 * dt
			elif mode != "car":
				if ap: ap.speed_scale = 0.0
				n.set_meta("atk", float(n.get_meta("atk")) + dt)
				if float(n.get_meta("atk")) > 1.3:
					n.set_meta("atk", 0.0)
					hurt_player(1.5)
			n.set_meta("ft", float(n.get_meta("ft")) - dt)
			if float(n.get_meta("ft")) <= 0.0 or mode == "car":
				n.set_meta("st", "walk")
				n.set_meta("hp", 3.0)
				n.set_meta("dir", 1.0 if rng.randf() < 0.5 else -1.0)
				n.rotation.y = 0.0 if n.get_meta("dir") > 0 else PI
				if ap: ap.speed_scale = 1.0
		elif st == "down":
			var t: float = n.get_meta("t") + dt
			n.set_meta("t", t)
			if t > 8.0:
				n.set_meta("st", "walk")
				n.set_meta("hp", 3.0)
				n.rotation.x = 0
				n.position.y = 0.16
				if ap:
					ap.play(ap.get_meta("w", "Walk"))
					ap.speed_scale = 1.0
		elif st == "stand":
			if mode == "foot" and attack_t > 0.0 and dl < 3.0:
				n.set_meta("st", "fight")
				n.set_meta("ft", 10.0)
				if ap: ap.speed_scale = 1.6
	var kv := Vector3(6.4, 1.6, -14.0)
	if Time.get_ticks_msec() > vend_next_ms:
		vend_next_ms = Time.get_ticks_msec() + rng.randi_range(12000, 20000)
		var vd := Vector2(kv.x - player.position.x, kv.z - player.position.z).length()
		if vd < 18.0 and dead_t <= 0.0 and not arrested:
			var vi := rng.randi_range(0, 3)
			var guard := 0
			while vi == vend_last and guard < 8:
				vi = rng.randi_range(0, 3)
				guard += 1
			vend_last = vi
			var vname := "voice/vend%d" % (vi + 1)
			_shot(vname, kv, -15.0, 18.0)
			print("VOICE vendor clip=", vname, " dist=", snappedf(vd, 0.1))
	for c in traffic:
		var dir: float = c.get_meta("dir")
		c.position.z += dir * 7.0 * dt
		horn_t -= dt
		if horn_t <= 0.0:
			horn_t = rng.randf_range(6.0, 16.0)
			_shot("horn", c.position + Vector3(0, 0.9, 0), -11.0, 48.0)
		if c.position.z > HALF_LEN - 2: c.position.z = -HALF_LEN + 2
		if c.position.z < -HALF_LEN + 2: c.position.z = HALF_LEN - 2
	if shot != "" or dead_t > 0.0 or arrested:
		return
	if heat > 0.0:
		heat_decay += dt
		if heat_decay > 14.0:
			heat_decay = 0.0
			heat = max(0.0, heat - 1.0)
			var ns: int = int(ceil(heat))
			if ns != stars:
				stars = ns
				stars_flash_t = 0.4
	var want_c: int = min(stars, 3) + (d_cop_extra if stars > 0 else 0)
	if stars > 0 and not pursuit_was:
		pursuit_was = true
		toast("الشرطة جاية!")
		print("PURSUIT start stars=", stars)
	# spawn one car at a time, offscreen, with a gap between them
	if cops.size() < want_c and Time.get_ticks_msec() > cop_spawn_ms:
		cop_spawn_ms = Time.get_ticks_msec() + int(1500.0 * d_cop_gap)
		_spawn_cop(cops.size())
	if stars == 0 and cops.size() > 0 and pursuit_was:
		pursuit_was = false
		for c2 in cops:
			if is_instance_valid(c2):
				c2.set_meta("role", "leave")
				c2.set_meta("leave_t", 0.0)
		toast("هربت منهم!")
		print("PURSUIT escaped, cops breaking off=", cops.size())
	for c in cops:
		if not is_instance_valid(c):
			continue
		var d: Vector3 = player.position - c.position
		d.y = 0
		var dl2 := d.length()
		var role: String = c.get_meta("role", "chase")
		var spd: float = (7.0 + stars * 1.8) * d_cop_spd
		if role == "leave":
			var away: Vector3 = c.position - player.position
			away.y = 0
			if away.length() < 1.0:
				away = Vector3(0, 0, 1)
			away = away.normalized()
			c.position += away * 13.0 * dt
			c.position.x = clamp(c.position.x, -5.4, 5.4)
			c.position.z = clamp(c.position.z, -HALF_LEN + 2.0, HALF_LEN - 2.0)
			c.rotation.y = lerp_angle(c.rotation.y, atan2(away.x, away.z), min(1.0, dt * 3.0))
			var lt: float = float(c.get_meta("leave_t", 0.0)) + dt
			c.set_meta("leave_t", lt)
			if lt > 9.0 or dl2 > 95.0:
				c.queue_free()
				cops.erase(c)
				print("PURSUIT cop left the scene ", c.name)
			continue
		if role == "block":
			var bt: Vector3 = c.get_meta("bt", c.position)
			var db: Vector3 = bt - c.position
			db.y = 0
			if db.length() > 2.4:
				c.position += db.normalized() * minf(spd * 1.15, db.length() * 2.2) * dt
				c.position.x = clamp(c.position.x, -5.4, 5.4)
				c.rotation.y = lerp_angle(c.rotation.y, atan2(db.x, db.z), min(1.0, dt * 4.0))
			else:
				c.rotation.y = lerp_angle(c.rotation.y, PI * 0.5, min(1.0, dt * 3.0))
			var bt_t: float = float(c.get_meta("bt_t", 0.0)) + dt
			c.set_meta("bt_t", bt_t)
			if bt_t > 10.0:
				c.set_meta("role", "chase")
				print("PURSUIT block released ", c.name)
		else:
			if dl2 > 4.0:
				var boost: float = 1.0
				if dl2 < 24.0:
					boost = 1.35
				c.position += d.normalized() * spd * boost * dt
				c.position.x = clamp(c.position.x, -5.4, 5.4)
			c.rotation.y = lerp_angle(c.rotation.y, atan2(d.x, d.z), min(1.0, dt * 5.0))
			if mode == "car" and drive_car != null and dl2 < 4.8:
				var rt: float = float(c.get_meta("ram_t", 0.0)) - dt
				c.set_meta("ram_t", rt)
				if rt <= 0.0:
					c.set_meta("ram_t", 1.6)
					var dmg: float = 9.0 + stars * 3.0
					drive_car.set_meta("hp", maxf(0.0, float(drive_car.get_meta("hp", 100.0)) - dmg))
					_car_hp_fx(drive_car)
					if drive_car == null:
						continue
					car_speed = -absf(car_speed) * 0.35 - 1.5
					drive_car.position += d.normalized() * 0.35
					cam_shake(0.18, 0.22)
					toast("الشرطة خبطت فيك!")
					print("PURSUIT ram cop=", c.name, " dist=", snappedf(dl2, 0.1), " stars=", stars, " car_hp=", drive_car.get_meta("hp", 100.0))
		if stars > 0 and dl2 < 25.0 and Time.get_ticks_msec() - cop_bark_ms > 6000:
			cop_bark_ms = Time.get_ticks_msec()
			var cclip := "voice/cop1" if rng.randf() < 0.5 else "voice/cop2"
			_shot(cclip, c.position + Vector3(0, 1.6, 0), -12.0, 30.0)
			print("VOICE cop bark clip=", cclip, " stars=", stars, " dist=", snappedf(dl2, 0.1))
		if siren_p != null and not siren_p.playing:
			siren_p.position = c.position + Vector3(0, 1.7, 0)
			siren_p.play()
		if stars > 0 and mode == "foot" and dl2 < 5.0:
			var gr: float = c.get_meta("grab", 0.0) + dt
			c.set_meta("grab", gr)
			if gr > 0.9:
				begin_arrest()
		else:
			c.set_meta("grab", 0.0)
		if dl2 < 22.0:
			var sh: float = c.get_meta("sh", 0.0) + dt
			if sh > 0.8:
				sh = 0.0
				if rng.randf() < 0.6:
					hurt_player(7.0 if mode != "car" else 4.0)
					if mode == "car" and drive_car != null:
						drive_car.set_meta("hp", maxf(0.0, float(drive_car.get_meta("hp", 100.0)) - 6.0))
						_car_hp_fx(drive_car)
			c.set_meta("sh", sh)


func _spawn_cop(i: int) -> void:
	var c: Node3D = make_car("police", Color(0.96, 0.96, 0.95))
	var zz: float = player.position.z + (-d_cop_dist if player.position.z > 0.0 else d_cop_dist)
	zz = clampf(zz, -HALF_LEN + 5.0, HALF_LEN - 5.0)
	c.position = Vector3(clampf(rng.randf_range(-4.2, 4.2), -5.2, 5.2), 0.0, zz)
	add_child(c)
	c.set_meta("role", "chase")
	c.set_meta("hp", 100.0)
	if i == 1 and stars >= 2:
		var fwd := Vector3(0.0, 0.0, -1.0)
		if mode == "car" and drive_car != null:
			fwd = -drive_car.global_transform.basis.z
		elif absf(cam_yaw) > 0.01:
			fwd = Vector3(sin(cam_yaw), 0.0, cos(cam_yaw))
		fwd.y = 0.0
		if fwd.length() < 0.1:
			fwd = Vector3(0.0, 0.0, -1.0)
		fwd = fwd.normalized()
		var bp2: Vector3 = player.position + fwd * 48.0
		bp2.x = clampf(bp2.x, -3.2, 3.2)
		bp2.z = clampf(bp2.z, -HALF_LEN + 5.0, HALF_LEN - 5.0)
		bp2.y = 0.0
		c.set_meta("bt", bp2)
		c.set_meta("role", "block")
		var back: Vector3 = bp2 - fwd * 30.0
		back.x = clampf(back.x, -5.2, 5.2)
		back.z = clampf(back.z, -HALF_LEN + 5.0, HALF_LEN - 5.0)
		c.position = back
	cops.append(c)
	print("PURSUIT spawn i=", i, " role=", c.get_meta("role"), " pos=", c.position, " stars=", stars)

func _map_pins() -> void:
	map_pins = [
		{"name": "قهوة البلد", "pos": Vector3(7.6, 0, 30.0), "col": Color(0.95, 0.75, 0.25)},
		{"name": "صيدلية", "pos": Vector3(-7.0, 0, 10.0), "col": Color(0.35, 0.9, 0.5)},
		{"name": "كشك فول", "pos": Vector3(7.0, 0, -14.0), "col": Color(1.0, 0.55, 0.2)},
		{"name": "ورشة المعلم", "pos": Vector3(-6.0, 0, -36.0), "col": Color(0.4, 0.65, 1.0)},
		{"name": "الجامع", "pos": Vector3(-14.0, 0, 58.0), "col": Color(0.85, 0.85, 0.9)},
		{"name": "بيت الأسطى", "pos": Vector3(13.0, 0, 62.0), "col": Color(1.0, 0.45, 0.45)},
	]
	for mk in city_map["marks"]:
		map_pins.append({"name": String(mk[0]), "pos": Vector3(float(mk[1]), 0, float(mk[2])), "col": mk[3], "big": true})

func phone_tap(key: String) -> void:
	if key == "" or key == "noop":
		return
	if key == "close":
		phone_open = false
		phone_page = ""
		return
	if key == "back":
		phone_page = ""
		return
	if key.begins_with("p:"):
		phone_page = key.substr(2)
		return
	if key == "shutter":
		take_photo()
		return
	if key.begins_with("taxi:"):
		call_taxi(int(key.substr(5)))
		return

func take_photo() -> void:
	if hud == null:
		return
	hud.visible = false
	if tod_clock != null:
		tod_clock.visible = false
	var was_vis := false
	if pmodel != null:
		was_vis = pmodel.visible
		pmodel.visible = false
	await RenderingServer.frame_post_draw
	var img := get_viewport().get_texture().get_image()
	hud.visible = true
	if tod_clock != null:
		tod_clock.visible = true
	if pmodel != null:
		pmodel.visible = was_vis
	if img == null:
		return
	img.resize(768, 432, Image.INTERPOLATE_BILINEAR)
	photo_n += 1
	DirAccess.make_dir_recursive_absolute("user://photos")
	img.save_png("user://photos/photo_%02d.png" % photo_n)
	photo_tex = ImageTexture.create_from_image(img)
	phone_page = "photo"
	toast("الصورة اتخزنت في الألبوم")

func call_taxi(i: int) -> void:
	if taxi_car != null and is_instance_valid(taxi_car):
		toast("التاكسي جاي خلاص")
		return
	if i < 0 or i >= map_pins.size():
		return
	var start_z: float = clampf(player.position.z - 60.0, -HALF_LEN + 6.0, HALF_LEN - 6.0)
	var car: Node3D = make_car("taxi", Color(0.93, 0.82, 0.18))
	car.position = Vector3(-3.2, 0, start_z)
	car.rotation.y = 0.0
	add_child(car)
	_fit_driver(car)
	taxi_car = car
	taxi_state = "coming"
	phone_open = false
	phone_page = ""
	toast("التاكسي في السكة، استناه")

func _taxi_ride_talk(dt: float) -> void:
	if not taxi_ride:
		return
	if mode != "car" or drive_car != taxi_car:
		return
	taxi_ride_t += dt
	if taxi_line2 or taxi_ride_t < 25.0:
		return
	taxi_line2 = true
	var ti := rng.randi_range(0, 3)
	var guard := 0
	while ti == taxi_last and guard < 8:
		ti = rng.randi_range(0, 3)
		guard += 1
	taxi_last = ti
	_voice2d("voice/taxi%d" % (ti + 1), -12.0)
	print("VOICE taxi line2 clip=voice/taxi", ti + 1, " t=", snappedf(taxi_ride_t, 0.1))

func _taxi_update(dt: float) -> void:
	if taxi_car == null or not is_instance_valid(taxi_car):
		return
	if taxi_state != "coming":
		return
	var d: Vector3 = player.position - taxi_car.position
	d.y = 0.0
	var dl := d.length()
	if dl > 8.0:
		var dirv := d / dl
		taxi_car.position += dirv * 8.0 * dt
		taxi_car.rotation.y = atan2(dirv.x, dirv.z)
	else:
		taxi_state = "arrived"
		parked.append(taxi_car)
		toast("التاكسي وصل — اضغط تفاعل عشان تركب")

# ================= landmark district (stage 3) =================
var car_walls: Array = []
var trees: Array = []
var tree_t
var city_map := {"roads": [], "water": [], "marks": [], "blocks": []}

func _wall(pos: Vector3, size: Vector3) -> void:
	var sb := StaticBody3D.new()
	var cs := CollisionShape3D.new()
	var bs := BoxShape3D.new()
	bs.size = size
	cs.shape = bs
	sb.position = pos
	sb.add_child(cs)
	add_child(sb)

func _barrier(pos: Vector3, size: Vector3) -> void:
	_wall(pos, size)
	car_walls.append(Rect2(pos.x - size.x * 0.5, pos.z - size.z * 0.5, size.x, size.z))

func _flat(cx: float, cz: float, sx: float, sz: float, y: float, m: Material) -> MeshInstance3D:
	var r := MeshInstance3D.new()
	var pm := PlaneMesh.new()
	pm.size = Vector2(sx, sz)
	r.mesh = pm
	r.material_override = m
	r.position = Vector3(cx, y, cz)
	add_child(r)
	return r

func _asphalt_mat(sx: float, sz: float) -> StandardMaterial3D:
	var m := StandardMaterial3D.new()
	m.albedo_texture = make_asphalt()
	m.uv1_scale = Vector3(maxf(sx, 2.0) / 7.0, maxf(sz, 2.0) / 7.0, 1.0)
	m.roughness = 1.0
	m.albedo_color = Color(0.6, 0.6, 0.62)
	return m

func _road(cx: float, cz: float, sx: float, sz: float, dash := "") -> void:
	_flat(cx, cz, sx, sz, 0.03, _asphalt_mat(sx, sz))
	city_map["roads"].append([cx - sx * 0.5, cz - sz * 0.5, sx, sz])
	if dash == "x":
		var n := int(sx / 9.0)
		for i in n:
			box(self, Vector3(cx - sx * 0.5 + 3.0 + i * 9.0, 0.05, cz), Vector3(3.4, 0.02, 0.34), Color(0.85, 0.82, 0.6))
	elif dash == "z":
		var n2 := int(sz / 9.0)
		for i in n2:
			box(self, Vector3(cx, 0.05, cz - sz * 0.5 + 3.0 + i * 9.0), Vector3(0.34, 0.02, 3.4), Color(0.85, 0.82, 0.6))

func mat_emit(c: Color, e := 1.4) -> StandardMaterial3D:
	var m := StandardMaterial3D.new()
	m.albedo_color = c
	m.emission_enabled = true
	m.emission = c
	m.emission_energy_multiplier = e
	m.roughness = 0.6
	return m

var masonry_tex: Texture2D = null

func make_masonry() -> ImageTexture:
	var W := 512
	var H := 512
	var img := Image.create(W, H, false, Image.FORMAT_RGB8)
	img.fill(Color(0.13, 0.12, 0.10))
	var rows := 16
	var bh := H / rows
	for row in rows:
		var rr := RandomNumberGenerator.new()
		rr.seed = 9182 + row * 17
		var blocks := []
		var x := -(row % 2) * 42
		while x < W:
			var bw := rr.randi_range(60, 108)
			blocks.append([x, bw, rr.randf_range(-0.10, 0.11), rr.randf_range(-0.02, 0.03), rr.randf()])
			x += bw
		for rep in 2:
			for b in blocks:
				var bx: int = b[0] - rep * W
				var bw2: int = b[1]
				var v: float = 0.47 + b[2]
				var warm: float = b[3]
				var c := Color(v + warm, v * 0.97, v * 0.90 - warm * 0.5)
				var x0: int = maxi(bx + 4, 0)
				var w0: int = mini(bw2 - 4, W - x0)
				if w0 > 5:
					if b[4] < 0.14:
						c = c.darkened(0.22)
					img.fill_rect(Rect2i(x0, row * bh + 4, w0, bh - 6), c)
					img.fill_rect(Rect2i(x0, row * bh + bh - 8, w0, 4), c.darkened(0.16))
	# grime mottling, wrapped across the tile edges so the repeat has no seam band
	var r := RandomNumberGenerator.new()
	r.seed = 551
	for i in 700:
		var sx := r.randi_range(0, W - 1)
		var sy := r.randi_range(0, H - 1)
		var sr := r.randi_range(6, 18)
		var g := r.randf_range(-0.09, 0.05)
		var nc := Color(clampf(0.47 + g, 0.0, 1.0), clampf(0.46 + g, 0.0, 1.0), clampf(0.42 + g * 0.9, 0.0, 1.0))
		for yy in range(sy - sr, sy + sr):
			for xx in range(sx - sr, sx + sr):
				var d := Vector2(xx - sx, yy - sy).length() / float(sr)
				if d < 1.0:
					var px := posmod(xx, W)
					var py := posmod(yy, H)
					img.set_pixel(px, py, img.get_pixel(px, py).lerp(nc, 0.45 * (1.0 - d)))
	img.generate_mipmaps()
	return ImageTexture.create_from_image(img)

var lead_tex: Texture2D = null

func make_leadtex() -> ImageTexture:
	var W := 256
	var H := 256
	var img := Image.create(W, H, false, Image.FORMAT_RGB8)
	var r := RandomNumberGenerator.new()
	r.seed = 7731
	for y in H:
		for x in W:
			var n := 0.5 + 0.14 * sin(float(x) * 0.09 + sin(float(y) * 0.05) * 2.0) + 0.10 * sin(float(y) * 0.21)
			img.set_pixel(x, y, Color(n, n * 1.01, n * 1.0))
	# soft oxidation blotches and vertical run-off streaks
	for i in 320:
		var sx := r.randi_range(0, W - 1)
		var sy := r.randi_range(0, H - 1)
		var sr := r.randi_range(4, 20)
		var g := r.randf_range(-0.16, 0.12)
		for yy in range(sy - sr, sy + sr):
			for xx in range(sx - sr, sx + sr):
				var dx := float(xx - sx)
				var dy := float(yy - sy)
				if dx * dx + dy * dy < float(sr * sr):
					var px := img.get_pixel(posmod(xx, W), posmod(yy, H))
					var k := 0.35 * (1.0 - sqrt(dx * dx + dy * dy) / float(sr))
					img.set_pixel(posmod(xx, W), posmod(yy, H), px.lightened(g) if g > 0.0 else px.darkened(-g * k * 2.0))
	for i in 90:
		var sx := r.randi_range(0, W - 1)
		var sy := r.randi_range(0, H - 1)
		var ln := r.randi_range(10, 46)
		var g := r.randf_range(0.03, 0.10)
		for k in ln:
			var yy2 := posmod(sy + k, H)
			var px2 := img.get_pixel(sx, yy2)
			img.set_pixel(sx, yy2, px2.darkened(g * (1.0 - float(k) / float(ln))))
	img.generate_mipmaps()
	return ImageTexture.create_from_image(img)

func mat_lead(col: Color) -> StandardMaterial3D:
	if lead_tex == null:
		lead_tex = make_leadtex()
	var m := StandardMaterial3D.new()
	m.albedo_texture = lead_tex
	m.albedo_color = col
	m.uv1_triplanar = true
	m.uv1_scale = Vector3(0.34, 0.34, 0.34)
	m.roughness = 0.72
	m.metallic = 0.15
	return m

var bark_tex: Texture2D
var foliage_tex: Texture2D

func make_plaster() -> ImageTexture:
	var W := 128
	var img := Image.create(W, W, false, Image.FORMAT_RGB8)
	img.fill(Color(0.70, 0.68, 0.62))
	var r := RandomNumberGenerator.new()
	r.seed = 2027
	for i in 90:
		var cx := r.randi() % W
		var cy := r.randi() % W
		var cr := r.randi_range(4, 14)
		var g := r.randf_range(-0.06, 0.04)
		for yy in range(cy - cr, cy + cr):
			for xx in range(cx - cr, cx + cr):
				var dx := float(xx - cx)
				var dy := float(yy - cy)
				if dx * dx + dy * dy < float(cr * cr):
					var px := img.get_pixel(posmod(xx, W), posmod(yy, W))
					img.set_pixel(posmod(xx, W), posmod(yy, W), Color(clampf(px.r + g, 0, 1), clampf(px.g + g, 0, 1), clampf(px.b + g * 0.9, 0, 1)))
	img.generate_mipmaps()
	return ImageTexture.create_from_image(img)

func make_bark() -> ImageTexture:
	var W := 96
	var H := 192
	var img := Image.create(W, H, false, Image.FORMAT_RGB8)
	img.fill(Color(0.27, 0.20, 0.14))
	var r := RandomNumberGenerator.new()
	r.seed = 611
	for i in 150:
		var x := r.randi() % W
		var y := r.randi() % H
		var w := r.randi_range(1, 3)
		var h := r.randi_range(12, 60)
		var v := r.randf_range(-0.09, 0.10)
		var base := img.get_pixel(x, y)
		var nc := Color(clampf(base.r + v, 0, 1), clampf(base.g + v * 0.9, 0, 1), clampf(base.b + v * 0.8, 0, 1))
		for k in h:
			for j in w:
				img.set_pixel(posmod(x + j, W), posmod(y + k, H), nc)
	for i in 500:
		var v2 := r.randf_range(0.10, 0.22)
		img.set_pixel(r.randi() % W, r.randi() % H, Color(v2, v2 * 0.78, v2 * 0.55))
	img.generate_mipmaps()
	return ImageTexture.create_from_image(img)

func make_foliage() -> ImageTexture:
	var W := 128
	var img := Image.create(W, W, false, Image.FORMAT_RGB8)
	img.fill(Color(0.17, 0.28, 0.13))
	var r := RandomNumberGenerator.new()
	r.seed = 8842
	for i in 900:
		var cx := r.randi() % W
		var cy := r.randi() % W
		var cr := r.randi_range(1, 4)
		var hue := r.randf_range(0.22, 0.33)
		var sat := r.randf_range(0.25, 0.55)
		var val := r.randf_range(0.16, 0.40)
		var c := Color.from_hsv(hue, sat, val)
		for yy in range(cy - cr, cy + cr):
			for xx in range(cx - cr, cx + cr):
				var dx := float(xx - cx)
				var dy := float(yy - cy)
				if dx * dx + dy * dy < float(cr * cr):
					img.set_pixel(posmod(xx, W), posmod(yy, W), c)
	img.generate_mipmaps()
	return ImageTexture.create_from_image(img)

func mat_stone(col: Color, tiling := 0.34, off := Vector3.ZERO) -> StandardMaterial3D:
	if masonry_tex == null:
		masonry_tex = make_masonry()
	var m := StandardMaterial3D.new()
	m.albedo_texture = masonry_tex
	m.albedo_color = col
	m.uv1_triplanar = true
	m.uv1_scale = Vector3(tiling, tiling, tiling)
	m.uv1_offset = off
	m.roughness = 0.95
	m.texture_filter = BaseMaterial3D.TEXTURE_FILTER_LINEAR_WITH_MIPMAPS_ANISOTROPIC
	return m

func box_tex(parent: Node, pos: Vector3, size: Vector3, mat: Material, collide := false) -> MeshInstance3D:
	var mi := MeshInstance3D.new()
	var bm := BoxMesh.new()
	bm.size = size
	mi.mesh = bm
	mi.material_override = mat
	mi.position = pos
	parent.add_child(mi)
	if collide:
		var sb := StaticBody3D.new()
		var cs := CollisionShape3D.new()
		var bs := BoxShape3D.new()
		bs.size = size
		cs.shape = bs
		sb.position = pos
		sb.add_child(cs)
		parent.add_child(sb)
	return mi

func _ramp(pos: Vector3, size: Vector3, rx: float) -> void:
	var sb := StaticBody3D.new()
	var cs := CollisionShape3D.new()
	var bs := BoxShape3D.new()
	bs.size = size
	cs.shape = bs
	sb.position = pos
	sb.rotation.x = rx
	sb.add_child(cs)
	add_child(sb)

func _facade_block(bx: float, cz: float, bw: float, bd: float, bh: float, seed_: int, shop: bool, citadel_side := false) -> void:
	var wallc: Color = [Color(0.72, 0.64, 0.5), Color(0.66, 0.58, 0.46), Color(0.6, 0.56, 0.5)][seed_ % 3]
	if citadel_side:
		wallc = [Color(0.30, 0.26, 0.21), Color(0.26, 0.23, 0.19)][seed_ % 2]
	var trim := Color(0.42, 0.34, 0.24)
	var shutc: Color = [Color(0.18, 0.4, 0.32), Color(0.4, 0.26, 0.15), Color(0.2, 0.38, 0.5)][seed_ % 3]
	box(self, Vector3(bx, bh * 0.5, cz), Vector3(bw, bh, bd), wallc.darkened(0.1), true)
	city_map["blocks"].append([bx - bw * 0.5, cz - bd * 0.5, bw, bd])
	var floors: int = maxi(2, int(round((bh - 4.2) / 3.0)))
	var ft := make_facade(wallc, trim, shutc, seed_ * 7 + 3)
	var midy: float = 4.2 + (bh - 4.2) * 0.5
	quad_front(self, Vector3(bx, midy, cz - bd * 0.5 - 0.02), Vector2(bw, bh - 4.2), ft, Vector2(bw / 6.0, floors), PI)
	quad_front(self, Vector3(bx, midy, cz + bd * 0.5 + 0.02), Vector2(bw, bh - 4.2), ft, Vector2(bw / 6.0, floors), 0.0)
	quad_front(self, Vector3(bx - bw * 0.5 - 0.02, midy, cz), Vector2(bd, bh - 4.2), ft, Vector2(bd / 6.0, floors), -PI / 2.0)
	quad_front(self, Vector3(bx + bw * 0.5 + 0.02, midy, cz), Vector2(bd, bh - 4.2), ft, Vector2(bd / 6.0, floors), PI / 2.0)
	if citadel_side:
		# stone plinth, roof parapet, balconies, split units and downpipes, so these two read as
		# built masonry instead of a printed card next to the citadel wall
		box_tex(self, Vector3(bx, 1.15, cz), Vector3(bw + 0.36, 2.3, bd + 0.36), mat_stone(Color(0.30, 0.27, 0.23), 0.42), true)
		box_tex(self, Vector3(bx, bh + 0.5, cz), Vector3(bw + 0.3, 1.0, bd + 0.3), mat_stone(Color(0.33, 0.30, 0.25), 0.4), false)
		var fh: float = (bh - 4.2) / float(maxi(1, floors))
		for f in floors:
			var fy: float = 4.2 + fh * (float(f) + 0.15)
			var balc: Color = Color(0.52, 0.47, 0.40)
			box(self, Vector3(bx, fy, cz - bd * 0.5 - 0.42), Vector3(bw * 0.52, 0.16, 0.84), balc)
			box(self, Vector3(bx, fy + 0.5, cz - bd * 0.5 - 0.82), Vector3(bw * 0.52, 0.9, 0.07), balc.darkened(0.2))
			box(self, Vector3(bx, fy, cz + bd * 0.5 + 0.42), Vector3(bw * 0.52, 0.16, 0.84), balc)
			box(self, Vector3(bx, fy + 0.5, cz + bd * 0.5 + 0.82), Vector3(bw * 0.52, 0.9, 0.07), balc.darkened(0.2))
			for side_i: int in [-1, 1]:
				var acz: float = cz + side_i * (bd * 0.5 + 0.22)
				box(self, Vector3(bx - bw * 0.3, fy + 1.0, acz), Vector3(0.9, 0.6, 0.42), Color(0.62, 0.60, 0.55))
				box(self, Vector3(bx + bw * 0.22, fy + 1.0, acz), Vector3(0.9, 0.6, 0.42), Color(0.58, 0.56, 0.52))
				box(self, Vector3(bx + bw * 0.42, bh * 0.5, cz + side_i * (bd * 0.5 + 0.12)), Vector3(0.14, bh, 0.14), Color(0.35, 0.33, 0.29))
	if shop:
		var st := make_shop(seed_ % 3 != 0, Color(0.4, 0.3, 0.2), seed_ * 11 + 1)
		quad_front(self, Vector3(bx, 2.1, cz - bd * 0.5 - 0.02), Vector2(bw, 4.2), st, Vector2(bw / 3.0, 1.0), PI)
		var dx: float = bx + bw * 0.2
		box(self, Vector3(dx, 1.25, cz - bd * 0.5 - 0.13), Vector3(2.2, 2.5, 0.22), Color(0.26, 0.2, 0.15))
		box(self, Vector3(dx, 2.55, cz - bd * 0.5 - 0.13), Vector3(2.4, 0.16, 0.24), Color(0.32, 0.25, 0.18))
		var aw := box(self, Vector3(bx - bw * 0.1, 3.45, cz - bd * 0.5 - 0.85), Vector3(bw * 0.62, 0.12, 1.7), Color.from_hsv(float(seed_ % 5) * 0.17, 0.55, 0.72))
		aw.rotation.x = -0.26
		box(self, Vector3(bx, 4.75, cz - bd * 0.5 - 0.3), Vector3(bw * 0.72, 0.9, 0.4), [Color(0.75, 0.12, 0.1), Color(0.12, 0.45, 0.25), Color(0.1, 0.3, 0.6)][seed_ % 3])
		label3d(self, ["بقالة النور", "كافيه النيل", "صيدلية العائلة", "مطعم الأسماك", "بوفيه الشرق", "محل هدايا"][seed_ % 6], Vector3(bx, 4.75, cz - bd * 0.5 - 0.53), PI, 0.0075, Color(1, 1, 1), cairo_bold())
		add_night_light(Vector3(bx, 3.2, cz - bd * 0.5 - 0.6), Color(1, 0.82, 0.5), 1.4, 7.0)
	# parapet, stair hut, water tank
	box(self, Vector3(bx, bh + 0.55, cz), Vector3(bw, 1.1, bd), wallc.darkened(0.2))
	box(self, Vector3(bx + bw * 0.26, bh + 2.0, cz), Vector3(3.0, 2.4, 3.0), Color(0.62, 0.34, 0.24))
	var tank := MeshInstance3D.new()
	var tm := CylinderMesh.new()
	tm.top_radius = 0.7
	tm.bottom_radius = 0.7
	tm.height = 1.3
	tank.mesh = tm
	tank.material_override = mat_color(Color(0.92, 0.92, 0.9))
	tank.position = Vector3(bx - bw * 0.26, bh + 1.9, cz + 1.0)
	add_child(tank)

func _landmarks() -> void:
	_boot("in-landmarks")
	await get_tree().process_frame
	city_map["roads"].append([-6.0, -77.0, 12.0, 149.0])
	city_map["blocks"].append([-42.0, -74.0, 33.0, 148.0])
	city_map["blocks"].append([9.0, -74.0, 33.0, 148.0])
	# ---- ground for the whole district ----
	var gb := StaticBody3D.new()
	var gcs := CollisionShape3D.new()
	var gbs := BoxShape3D.new()
	gbs.size = Vector3(470, 1, 226)
	gcs.shape = gbs
	gcs.position = Vector3(0, -0.5, -183)
	gb.add_child(gcs)
	add_child(gb)
	_flat(0, -183, 470, 226, 0.0, mat_color(Color(0.62, 0.57, 0.47)))
	# ---- roads ----
	_road(0, -83, 48, 30)                  # junction plaza at the end of the avenue
	_road(0, -84, 412, 14, "x")            # corniche east-west
	_road(0, -114, 16, 46)                 # bridge approach
	_road(-196, -168, 14, 170, "z")        # desert road south from the west end
	_road(-150, -212, 100, 12, "x")        # link to the pyramids
	_road(130, -92, 12, 24)               # citadel approach
	# ---- the Nile ----
	var wm := StandardMaterial3D.new()
	wm.albedo_color = Color(0.10, 0.20, 0.24)
	wm.metallic = 0.0
	wm.roughness = 0.45
	_flat(-40, -114, 220, 44, 0.06, wm)
	_flat(-40, -163, 220, 54, 0.06, wm)
	city_map["water"].append([-150, -136, 220, 44])
	city_map["water"].append([-150, -190, 220, 54])
	# keep feet and wheels out of the water, except over the bridge
	_barrier(Vector3(-79, 2, -114), Vector3(142, 4, 44))
	_barrier(Vector3(39, 2, -114), Vector3(62, 4, 44))
	_barrier(Vector3(-101, 2, -163), Vector3(98, 4, 54))
	_barrier(Vector3(61, 2, -163), Vector3(18, 4, 54))
	# ---- corniche sea wall + railing along the north bank ----
	for i in 14:
		var xw := -12.0 - i * 9.6
		box(self, Vector3(xw, 0.5, -90.6), Vector3(9.2, 1.0, 0.5), Color(0.72, 0.68, 0.58), true)
		box(self, Vector3(xw, 1.25, -90.6), Vector3(0.14, 0.6, 0.14), Color(0.55, 0.5, 0.42))
	for i in 5:
		var xe := 12.0 + i * 9.6
		box(self, Vector3(xe, 0.5, -90.6), Vector3(9.2, 1.0, 0.5), Color(0.72, 0.68, 0.58), true)
		box(self, Vector3(xe, 1.25, -90.6), Vector3(0.14, 0.6, 0.14), Color(0.55, 0.5, 0.42))
	# ---- city blocks framing the corniche (north side, east and west of the avenue) ----
	var bseed := 0
	for s2: int in [-1, 1]:
		for i in 8:
			var bx := s2 * (48.0 + i * 22.0)
			if s2 < 0 and absf(bx + 96.0) < 16.0:
				continue   # leave the gap for Bab Zuweila
			if s2 > 0 and absf(bx - 130.0) < 22.0:
				continue   # leave the gap for the citadel approach
			var bw := rng.randf_range(13.0, 19.0)
			var bh := rng.randf_range(11.0, 22.0)
			var flank: bool = absf(bx - 92.0) < 1.0 or absf(bx - 158.0) < 1.0
			_facade_block(bx, -71.0, bw, 11.0, bh, bseed, true, flank)
			bseed += 1
	# ---- island (Gezira) ----
	_flat(0, -163, 104, 54, 0.05, mat_color(Color(0.36, 0.48, 0.28)))
	_road(0, -140, 90, 8)
	_road(0, -184, 90, 8)
	_road(-46, -162, 8, 44)
	_road(46, -162, 8, 44)
	city_map["blocks"].append([-52, -190, 104, 54])
	_bridge()
	_cairo_tower()
	_bab_zuweila()
	_citadel()
	_pyramids()
	_district_blocks()
	_tourists()
	_district_lights()
	_map_pins()

func _bridge() -> void:
	# 6th October style bridge over the Nile, lions at the north mouth
	box(self, Vector3(0, 0.12, -114), Vector3(16, 0.5, 52), Color(0.55, 0.54, 0.52), true)
	for s: int in [-1, 1]:
		for i in 9:
			var z := -92.0 - i * 5.6
			box(self, Vector3(s * 7.8, 0.95, z), Vector3(0.3, 1.3, 0.3), Color(0.42, 0.44, 0.46))
			box(self, Vector3(s * 7.8, 1.6, z + 2.8), Vector3(0.14, 0.16, 5.4), Color(0.46, 0.48, 0.5))
	# piers in the water
	for i in 3:
		var z2 := -98.0 - i * 14.0
		for s3: int in [-1, 1]:
			box(self, Vector3(s3 * 5.5, -1.2, z2), Vector3(1.8, 4.0, 1.8), Color(0.6, 0.58, 0.55))
	# deck lamps
	for i in 5:
		var z3 := -94.0 - i * 10.0
		for s4: int in [-1, 1]:
			box(self, Vector3(s4 * 7.8, 3.2, z3), Vector3(0.16, 3.4, 0.16), Color(0.3, 0.3, 0.32))
			box(self, Vector3(s4 * 7.8, 4.9, z3), Vector3(0.44, 0.16, 0.3), Color(1.0, 0.86, 0.6))
	_lion(Vector3(-11.5, 0, -90.0), PI * 0.5)
	_lion(Vector3(11.5, 0, -90.0), -PI * 0.5)

func _lion(p: Vector3, ry: float) -> void:
	var g := Node3D.new()
	g.position = p
	g.rotation.y = ry
	add_child(g)
	var stone := Color(0.62, 0.57, 0.47)
	box(g, Vector3(0, 0.9, 0), Vector3(3.6, 1.8, 3.2), Color(0.42, 0.4, 0.36), true)
	box(g, Vector3(0, 2.0, 0), Vector3(3.9, 0.3, 3.5), stone)
	# body, lying with forelegs out
	box(g, Vector3(0, 2.55, -0.2), Vector3(1.15, 1.0, 2.5), stone)
	box(g, Vector3(0, 2.35, -1.15), Vector3(0.9, 0.7, 0.9), stone)
	for sx: float in [-0.42, 0.42]:
		box(g, Vector3(sx, 2.2, -1.5), Vector3(0.28, 0.42, 1.3), stone)
		box(g, Vector3(sx, 2.05, -2.1), Vector3(0.34, 0.24, 0.5), stone.darkened(0.15))
	# chest and head
	box(g, Vector3(0, 2.75, 1.0), Vector3(1.0, 1.15, 0.75), stone)
	var head := MeshInstance3D.new()
	var sm := SphereMesh.new()
	sm.radius = 0.52
	sm.height = 1.04
	head.mesh = sm
	head.material_override = mat_color(stone.lightened(0.06))
	head.position = Vector3(0, 3.55, 1.12)
	g.add_child(head)
	var mane := MeshInstance3D.new()
	var sm2 := SphereMesh.new()
	sm2.radius = 0.72
	sm2.height = 1.1
	mane.mesh = sm2
	mane.material_override = mat_color(stone.darkened(0.12))
	mane.position = Vector3(0, 3.5, 0.92)
	g.add_child(mane)
	box(g, Vector3(0, 3.32, 1.55), Vector3(0.34, 0.26, 0.3), stone.darkened(0.2))
	# tail
	box(g, Vector3(0.62, 2.5, -1.6), Vector3(0.16, 0.5, 0.16), stone.darkened(0.1))

func _cairo_tower() -> void:
	var g := Node3D.new()
	g.position = Vector3(0, 0, -160)
	add_child(g)
	var conc := Color(0.55, 0.53, 0.49)
	var trim := Color(0.88, 0.68, 0.26)
	# plinth and lobby
	box(g, Vector3(0, 0.35, 0), Vector3(30, 0.7, 30), Color(0.7, 0.66, 0.58), true)
	box(g, Vector3(0, 2.6, 0), Vector3(14, 4.6, 14), conc.darkened(0.08), true)
	for i in 4:
		var a := i * PI * 0.5
		box(g, Vector3(sin(a) * 7.4, 2.2, cos(a) * 7.4), Vector3(2.6, 3.6, 2.6), Color(0.34, 0.44, 0.5))
	# tapering lattice shaft: 8 ribs + rings
	var h := 40.0
	var r0 := 8.2
	var r1 := 4.6
	for i in 8:
		var a2 := i * TAU / 8.0
		var rib := box(g, Vector3(sin(a2) * (r0 + r1) * 0.5, 5.0 + h * 0.5, cos(a2) * (r0 + r1) * 0.5), Vector3(1.1, h, 1.1), conc.darkened(0.12), true)
		rib.rotation.y = a2
		rib.rotation.x = 0.0
	var core := MeshInstance3D.new()
	var cmc := CylinderMesh.new()
	cmc.top_radius = 3.0
	cmc.bottom_radius = 4.2
	cmc.height = h
	cmc.radial_segments = 12
	core.mesh = cmc
	core.material_override = mat_color(Color(0.34, 0.34, 0.37))
	core.position = Vector3(0, 5.0 + h * 0.5, 0)
	g.add_child(core)
	for k in 8:
		var f := float(k) / 7.0
		var rr := lerpf(r0, r1, f)
		var ring := MeshInstance3D.new()
		var cm := CylinderMesh.new()
		cm.top_radius = rr
		cm.bottom_radius = rr
		cm.height = 0.55
		cm.radial_segments = 16
		ring.mesh = cm
		ring.material_override = mat_color(trim.darkened(0.05) if k % 2 == 0 else conc)
		ring.position = Vector3(0, 5.0 + f * h, 0)
		g.add_child(ring)
	# crown / observation deck
	var deck := MeshInstance3D.new()
	var dm := CylinderMesh.new()
	dm.top_radius = 10.6
	dm.bottom_radius = 8.2
	dm.height = 3.2
	dm.radial_segments = 16
	deck.mesh = dm
	deck.material_override = mat_color(conc.lightened(0.05))
	deck.position = Vector3(0, 46.0, 0)
	g.add_child(deck)
	var band := MeshInstance3D.new()
	var bm := CylinderMesh.new()
	bm.top_radius = 9.6
	bm.bottom_radius = 9.6
	bm.height = 1.5
	bm.radial_segments = 16
	band.mesh = bm
	band.material_override = mat_emit(Color(1.0, 0.82, 0.45), 1.1)
	band.position = Vector3(0, 46.6, 0)
	g.add_child(band)
	var deck2 := MeshInstance3D.new()
	var dm2 := CylinderMesh.new()
	dm2.top_radius = 5.0
	dm2.bottom_radius = 6.6
	dm2.height = 2.4
	dm2.radial_segments = 16
	deck2.mesh = dm2
	deck2.material_override = mat_color(trim)
	deck2.position = Vector3(0, 49.4, 0)
	g.add_child(deck2)
	# mast
	var crown_ring := MeshInstance3D.new()
	var crm := CylinderMesh.new()
	crm.top_radius = 9.7
	crm.bottom_radius = 9.7
	crm.height = 0.22
	crm.radial_segments = 16
	crown_ring.mesh = crm
	crown_ring.material_override = mat_emit(Color(1.0, 0.78, 0.35), 1.6)
	crown_ring.position = Vector3(0, 47.6, 0)
	g.add_child(crown_ring)
	var mast := MeshInstance3D.new()
	var mm := CylinderMesh.new()
	mm.top_radius = 0.18
	mm.bottom_radius = 0.42
	mm.height = 13.0
	mm.radial_segments = 8
	mast.mesh = mm
	mast.material_override = mat_color(Color(0.7, 0.7, 0.72))
	mast.position = Vector3(0, 56.5, 0)
	g.add_child(mast)
	# entrance canopy + name plate
	box(g, Vector3(0, 5.2, 12.0), Vector3(9.0, 0.4, 5.0), Color(0.85, 0.3, 0.2))
	box(g, Vector3(0, 5.6, 7.6), Vector3(11.0, 1.6, 0.3), Color(0.22, 0.26, 0.3))
	label3d(g, "برج القاهرة", Vector3(0, 5.6, 7.8), 0.0, 0.016, Color(1, 0.94, 0.78), amiri_bold())
	label3d(g, "CAIRO TOWER", Vector3(0, 4.9, 7.8), 0.0, 0.009, Color(1, 0.86, 0.5), cairo_bold())
	# plaza detail
	for i in 10:
		var a3 := i * TAU / 10.0
		box(g, Vector3(sin(a3) * 17.0, 0.22, cos(a3) * 17.0), Vector3(1.6, 0.45, 1.6), Color(0.5, 0.48, 0.42))
		var tree := MeshInstance3D.new()
		var tm := CylinderMesh.new()
		tm.top_radius = 0.22
		tm.bottom_radius = 0.3
		tm.height = 2.2
		tree.mesh = tm
		tree.material_override = mat_color(Color(0.32, 0.24, 0.16))
		tree.position = Vector3(sin(a3) * 20.5, 1.1, cos(a3) * 20.5)
		g.add_child(tree)
		var crown := MeshInstance3D.new()
		var csm := SphereMesh.new()
		csm.radius = 2.1
		csm.height = 3.4
		crown.mesh = csm
		crown.material_override = mat_color(Color(0.2, 0.38, 0.2))
		crown.position = Vector3(sin(a3) * 20.5, 3.6, cos(a3) * 20.5)
		g.add_child(crown)
	city_map["marks"].append(["برج القاهرة", 0.0, -160.0, Color(0.98, 0.72, 0.28), 1])

func _bab_zuweila() -> void:
	var g := Node3D.new()
	g.position = Vector3(-96, 0, -84)
	add_child(g)
	var stone := Color(0.54, 0.49, 0.4)
	var stone2 := Color(0.45, 0.41, 0.33)
	# wall running north-south with an arched opening over the corniche
	box(g, Vector3(0, 7.0, -12.5), Vector3(4.4, 14.0, 13.0), stone2, true)
	box(g, Vector3(0, 7.0, 12.5), Vector3(4.4, 14.0, 13.0), stone2, true)
	box(g, Vector3(0, 12.6, 0), Vector3(4.4, 3.0, 12.0), stone2, true)
	# arch: jambs + curved voussoirs
	for s: int in [-1, 1]:
		box(g, Vector3(0, 3.0, s * 5.4), Vector3(4.6, 6.0, 1.6), stone, true)
	var ar := 5.0
	var spring := 6.0
	var wtop := 11.0
	var slices := 26
	for i in slices:
		var z := -ar + (2.0 * ar / float(slices)) * (float(i) + 0.5)
		var arc := spring + sqrt(maxf(0.0, ar * ar - z * z))
		var hh := wtop - arc
		if hh > 0.03:
			box(g, Vector3(0, arc + hh * 0.5, z), Vector3(4.5, hh, 2.0 * ar / float(slices) + 0.05), stone.lightened(0.04))
		box(g, Vector3(0, arc + 0.22, z), Vector3(4.56, 0.44, 2.0 * ar / float(slices) + 0.05), stone.darkened(0.14))
	box(g, Vector3(0, spring + ar + 0.55, 0), Vector3(4.62, 1.1, 0.9), stone.lightened(0.12))
	# battlements along the top
	for i in 12:
		var z := -19.0 + i * 3.4
		if absf(z) < 6.0:
			continue
		box(g, Vector3(0, 14.6, z), Vector3(4.6, 1.3, 1.6), stone2)
	# round towers flanking the gate
	for s2: int in [-1, 1]:
		var tw := MeshInstance3D.new()
		var tm := CylinderMesh.new()
		tm.top_radius = 3.4
		tm.bottom_radius = 4.2
		tm.height = 15.0
		tm.radial_segments = 14
		tw.mesh = tm
		tw.material_override = mat_color(stone)
		tw.position = Vector3(0, 7.5, s2 * 7.4)
		g.add_child(tw)
		var cap := MeshInstance3D.new()
		var cm := CylinderMesh.new()
		cm.top_radius = 0.4
		cm.bottom_radius = 4.4
		cm.height = 2.2
		cm.radial_segments = 14
		cap.mesh = cm
		cap.material_override = mat_color(stone2.darkened(0.1))
		cap.position = Vector3(0, 16.1, s2 * 7.4)
		g.add_child(cap)
		# minaret
		var mn := MeshInstance3D.new()
		var mm := CylinderMesh.new()
		mm.top_radius = 0.55
		mm.bottom_radius = 0.95
		mm.height = 14.0
		mm.radial_segments = 10
		mn.mesh = mm
		mn.material_override = mat_color(Color(0.78, 0.72, 0.6))
		mn.position = Vector3(0, 23.0, s2 * 7.4)
		g.add_child(mn)
		var bal := MeshInstance3D.new()
		var bm := CylinderMesh.new()
		bm.top_radius = 1.5
		bm.bottom_radius = 1.3
		bm.height = 1.0
		bm.radial_segments = 10
		bal.mesh = bm
		bal.material_override = mat_color(Color(0.72, 0.66, 0.55))
		bal.position = Vector3(0, 29.6, s2 * 7.4)
		g.add_child(bal)
		var spire := MeshInstance3D.new()
		var sm := CylinderMesh.new()
		sm.top_radius = 0.02
		sm.bottom_radius = 1.05
		sm.height = 3.6
		sm.radial_segments = 10
		spire.mesh = sm
		spire.material_override = mat_color(Color(0.62, 0.58, 0.48))
		spire.position = Vector3(0, 31.9, s2 * 7.4)
		g.add_child(spire)
	var archl := OmniLight3D.new()
	archl.light_color = Color(1, 0.82, 0.5)
	archl.light_energy = 2.2
	archl.omni_range = 9.0
	archl.shadow_enabled = false
	archl.position = Vector3(0, 7.0, 0)
	g.add_child(archl)
	box(g, Vector3(2.3, 12.6, 0), Vector3(0.16, 1.5, 8.0), Color(0.24, 0.2, 0.16))
	label3d(g, "باب زويلة", Vector3(2.4, 12.6, 0), PI * 0.5, 0.011, Color(1, 0.94, 0.78), amiri_bold())
	# small mosque behind the gate
	box(g, Vector3(-17, 3.0, 16), Vector3(12, 6, 14), stone.lightened(0.06), true)
	var dome := MeshInstance3D.new()
	var dm := SphereMesh.new()
	dm.radius = 5.0
	dm.height = 5.0
	dm.is_hemisphere = true
	dome.mesh = dm
	dome.material_override = mat_lead(Color(0.25, 0.27, 0.28))
	dome.position = Vector3(-17, 6.0, 16)
	g.add_child(dome)
	city_map["marks"].append(["باب زويلة", -96.0, -84.0, Color(0.85, 0.78, 0.55), 1])

func _citadel() -> void:
	var g := Node3D.new()
	g.position = Vector3(130, 0, -140)
	add_child(g)
	var rock := Color(0.5, 0.45, 0.37)
	var pale := Color(0.38, 0.35, 0.29)
	# plateau
	box_tex(g, Vector3(0, 2.9, 0), Vector3(96, 5.8, 76), mat_stone(Color(0.34, 0.30, 0.25), 0.22), true)
	box_tex(g, Vector3(0, 5.9, 0), Vector3(94, 0.4, 74), mat_stone(Color(0.30, 0.27, 0.22), 0.45), false)
	# solid stairs up from the corniche, resting on the ground at every step
	for k in 16:
		var lz := 52.0 - float(k) * 0.85
		var hh := clampf(5.8 * (52.0 - lz) / 13.0, 0.35, 5.8)
		box_tex(g, Vector3(0, hh * 0.5, lz), Vector3(12.0, hh, 0.9), mat_stone(Color(0.30, 0.27, 0.22), 0.55), false)

	# curtain walls with crenellations
	for s: int in [-1, 1]:
		box_tex(g, Vector3(s * 46, 9.0, 0), Vector3(2.0, 6.0, 80), mat_stone(Color(0.36, 0.32, 0.27), 0.320, Vector3(3.7 * s, 1.3, 0.0)), true)
		if s < 0:
			box_tex(g, Vector3(0, 9.0, -40), Vector3(92, 6.0, 2.0), mat_stone(Color(0.36, 0.32, 0.27), 0.350, Vector3(1.9, 2.4, 0.0)), true)
		else:
			box_tex(g, Vector3(-27, 9.0, 40), Vector3(38, 6.0, 2.0), mat_stone(Color(0.36, 0.32, 0.27), 0.310, Vector3(0.7, 0.0, 2.6)), true)
			box_tex(g, Vector3(27, 9.0, 40), Vector3(38, 6.0, 2.0), mat_stone(Color(0.36, 0.32, 0.27), 0.340, Vector3(2.2, 1.7, 0.0)), true)
			box_tex(g, Vector3(-7.5, 9.5, 40), Vector3(5.0, 7.0, 3.2), mat_stone(Color(0.40, 0.36, 0.30)), true)
			box_tex(g, Vector3(7.5, 9.5, 40), Vector3(5.0, 7.0, 3.2), mat_stone(Color(0.40, 0.36, 0.30)), true)
			for i in 14:
				var gx := -5.0 + (10.0 / 14.0) * (float(i) + 0.5)
				var garc := 6.0 + sqrt(maxf(0.0, 25.0 - gx * gx))
				var ghh := 13.0 - garc
				if ghh > 0.03:
					box_tex(g, Vector3(gx, garc + ghh * 0.5, 40.0), Vector3(0.78, ghh, 2.06), mat_stone(Color(0.42, 0.38, 0.32)), false)
				box(g, Vector3(gx, garc + 0.2, 40.0), Vector3(0.78, 0.4, 2.08), pale.darkened(0.22))
			box(g, Vector3(0, 11.55, 40.0), Vector3(0.9, 1.1, 2.10), pale.lightened(0.05))
			box_tex(g, Vector3(0, 7.3, 40), Vector3(92.4, 0.45, 2.5), mat_stone(Color(0.26, 0.23, 0.19)), false)
			for i in 21:
				var sx2 := -42.0 + float(i) * 4.2
				if absf(sx2) < 7.0:
					continue
				box(g, Vector3(sx2, 9.6, 41.04), Vector3(0.34, 1.2, 0.1), Color(0.17, 0.16, 0.14))
	for i in 20:
		var z := -38.0 + i * 4.0
		for s2: int in [-1, 1]:
			box(g, Vector3(s2 * 46, 12.6, z), Vector3(2.4, 1.4, 1.8), pale.darkened(0.15))
	# walkable slope under the steps: a capsule cannot climb a 0.38 m riser
	_ramp(Vector3(130, 2.6, -94.5), Vector3(12.0, 0.4, 17.0), 0.396)
	# Muhammad Ali mosque
	box_tex(g, Vector3(-8, 10.5, 0), Vector3(30, 9.0, 30), mat_stone(Color(0.40, 0.37, 0.31), 0.30), true)
	var big := MeshInstance3D.new()
	var bm := SphereMesh.new()
	bm.radius = 12.0
	bm.height = 12.0
	bm.is_hemisphere = true
	big.mesh = bm
	big.material_override = mat_lead(Color(0.24, 0.26, 0.27))
	big.position = Vector3(-8, 15.0, 0)
	g.add_child(big)
	for i in 4:
		var a := i * PI * 0.5 + PI * 0.25
		var sd := MeshInstance3D.new()
		var sm := SphereMesh.new()
		sm.radius = 6.2
		sm.height = 6.2
		sm.is_hemisphere = true
		sd.mesh = sm
		sd.material_override = mat_lead(Color(0.25, 0.27, 0.28))
		sd.position = Vector3(-8 + sin(a) * 15.5, 13.2, cos(a) * 15.5)
		g.add_child(sd)
	# two pencil minarets
	for s3: int in [-1, 1]:
		var mn := MeshInstance3D.new()
		var mm := CylinderMesh.new()
		mm.top_radius = 1.0
		mm.bottom_radius = 1.5
		mm.height = 26.0
		mm.radial_segments = 10
		mn.mesh = mm
		mn.material_override = mat_stone(Color(0.40, 0.37, 0.31), 0.50)
		mn.position = Vector3(-8 + s3 * 19.0, 28.0, 19.0)
		g.add_child(mn)
		for k in 2:
			var ring := MeshInstance3D.new()
			var rm := CylinderMesh.new()
			rm.top_radius = 2.2
			rm.bottom_radius = 2.2
			rm.height = 0.7
			rm.radial_segments = 10
			ring.mesh = rm
			ring.material_override = mat_color(pale.darkened(0.1))
			ring.position = Vector3(-8 + s3 * 19.0, 32.0 + k * 9.0, 19.0)
			g.add_child(ring)
		var cap := MeshInstance3D.new()
		var cm := CylinderMesh.new()
		cm.top_radius = 0.02
		cm.bottom_radius = 1.6
		cm.height = 4.0
		cm.radial_segments = 10
		cap.mesh = cm
		cap.material_override = mat_lead(Color(0.26, 0.28, 0.29))
		cap.position = Vector3(-8 + s3 * 19.0, 43.0, 19.0)
		g.add_child(cap)
	# annex filling the north-east corner of the courtyard, so no sightline from the gate
	# runs out to open sky between the mosque and the curtain wall
	box_tex(g, Vector3(26.0, 9.0, -30.0), Vector3(26.0, 6.0, 22.0), mat_stone(Color(0.34, 0.31, 0.26), 0.30, Vector3(1.3, 0.0, 2.1)), true)
	box_tex(g, Vector3(26.0, 12.15, -30.0), Vector3(26.4, 0.35, 22.4), mat_stone(Color(0.27, 0.24, 0.20), 0.30), false)
	for i in 6:
		var ax := 15.0 + float(i) * 4.4
		box_tex(g, Vector3(ax, 12.7, -19.2), Vector3(2.2, 1.1, 0.9), mat_stone(Color(0.32, 0.29, 0.24), 0.4), false)
	# courtyard, gate and flags
	box_tex(g, Vector3(-8, 6.3, 22.0), Vector3(26, 0.4, 12), mat_stone(Color(0.34, 0.31, 0.26), 0.45), false)
	box(g, Vector3(-20.0, 9.6, 41.2), Vector3(13.4, 1.9, 0.22), Color(0.055, 0.05, 0.045))
	label3d(g, "قلعة صلاح الدين", Vector3(-20.0, 9.6, 41.35), 0.0, 0.011, Color(1, 0.95, 0.82), amiri_bold())
	city_map["marks"].append(["القلعة", 130.0, -140.0, Color(0.9, 0.9, 0.95), 1])
	# cars may not climb the plateau
	car_walls.append(Rect2(130 - 50, -140 - 40, 100, 80))

func _pyramid(p: Vector3, base: float, h: float, cap: bool) -> void:
	var g := Node3D.new()
	g.position = p
	add_child(g)
	var pyr := MeshInstance3D.new()
	var cm := CylinderMesh.new()
	cm.top_radius = 0.6
	cm.bottom_radius = base
	cm.height = h
	cm.radial_segments = 4
	pyr.mesh = cm
	pyr.material_override = mat_color(Color(0.59, 0.49, 0.33))
	pyr.position = Vector3(0, h * 0.5, 0)
	pyr.rotation.y = PI * 0.25
	g.add_child(pyr)
	var sb := StaticBody3D.new()
	var cs := CollisionShape3D.new()
	var bs := BoxShape3D.new()
	bs.size = Vector3(base * 1.1, h, base * 1.1)
	cs.shape = bs
	sb.position = Vector3(0, h * 0.5, 0)
	sb.add_child(cs)
	g.add_child(sb)
	if cap:
		var c := MeshInstance3D.new()
		var ccm := CylinderMesh.new()
		ccm.top_radius = 0.5
		ccm.bottom_radius = base * 0.22
		ccm.height = h * 0.18
		ccm.radial_segments = 4
		c.mesh = ccm
		c.material_override = mat_color(Color(0.92, 0.9, 0.84))
		c.position = Vector3(0, h - h * 0.09, 0)
		c.rotation.y = PI * 0.25
		g.add_child(c)

func _pyramids() -> void:
	var sand := StandardMaterial3D.new()
	sand.albedo_color = Color(0.69, 0.59, 0.42)
	sand.roughness = 1.0
	_flat(-150, -242, 200, 92, 0.04, sand)
	_pyramid(Vector3(-150, 0, -244), 33.0, 46.0, false)
	_pyramid(Vector3(-96, 0, -228), 27.0, 38.0, true)
	_pyramid(Vector3(-196, 0, -222), 16.0, 23.0, false)
	# small sphinx silhouette
	var g := Node3D.new()
	g.position = Vector3(-118, 0, -212)
	g.rotation.y = -0.5
	add_child(g)
	var st := Color(0.74, 0.66, 0.5)
	box(g, Vector3(0, 1.6, 0), Vector3(3.0, 3.2, 9.0), st, true)
	box(g, Vector3(0, 3.9, 3.4), Vector3(2.2, 2.4, 2.2), st.lightened(0.05))
	box(g, Vector3(0, 3.6, 4.6), Vector3(1.5, 1.5, 0.6), st.darkened(0.08))
	box(g, Vector3(0, 4.9, 3.2), Vector3(2.6, 1.4, 1.6), st.darkened(0.12))
	city_map["marks"].append(["الأهرامات", -150.0, -244.0, Color(0.95, 0.85, 0.5), 1])

func _district_blocks() -> void:
	# low desert buildings near the pyramids road and the citadel approach
	var cols := [Color(0.8, 0.72, 0.56), Color(0.72, 0.66, 0.54)]
	for i in 5:
		var x := -204.0 + i * 26.0
		var h := rng.randf_range(6.0, 11.0)
		_facade_block(x, -206.0, 14.0, 10.0, h, i + 5, false)

func _tourists() -> void:
	var spots := [
		["Kate", Vector3(6.0, 0.1, -150.0), "stand"],
		["Megan", Vector3(-7.5, 0.1, -152.0), "stand"],
		["suit", Vector3(4.0, 0.1, -142.0), "walk"],
		["Alex", Vector3(-3.0, 0.1, -100.0), "walk"],
		["Remy", Vector3(-88.0, 0.1, -79.0), "stand"],
		["casual_hoodie", Vector3(-104.0, 0.1, -89.0), "walk"],
		["Kate", Vector3(124.0, 6.1, -120.0), "walk"],
		["Megan", Vector3(140.0, 6.1, -116.0), "stand"],
		["suit", Vector3(-146.0, 0.1, -230.0), "stand"],
		["Alex", Vector3(-112.0, 0.1, -224.0), "walk"],
		["Megan", Vector3(-90.0, 0.1, -222.0), "stand"],
	]
	for s in spots:
		_mk_npc(String(s[0]), s[1], String(s[2]))

func _district_lights() -> void:
	add_night_light(Vector3(0, 6, -150), Color(1, 0.86, 0.55), 4.0, 26.0)
	add_night_light(Vector3(0, 44, -160), Color(1, 0.78, 0.4), 3.0, 24.0)
	add_night_light(Vector3(-96, 8, -84), Color(1, 0.8, 0.5), 2.6, 18.0)
	add_night_light(Vector3(130, 12, -140), Color(0.9, 0.95, 1.0), 3.0, 30.0)
	add_night_light(Vector3(-150, 12, -232), Color(1, 0.85, 0.6), 3.4, 34.0)
	for i in 8:
		var x := -180.0 + i * 48.0
		box(self, Vector3(x, 3.0, -90.0), Vector3(0.16, 6.0, 0.16), Color(0.28, 0.28, 0.3))
		box(self, Vector3(x, 6.0, -90.0), Vector3(0.5, 0.16, 0.3), Color(1.0, 0.85, 0.6))
		add_night_light(Vector3(x, 5.8, -90.0), Color(1, 0.82, 0.5), 2.6, 16.0)
