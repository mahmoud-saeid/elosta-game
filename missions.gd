extends Node
# Mission framework + the five story missions. `m` is main.gd.
# State that must survive a restart (mission_idx, mission_choice) lives in main's save file.

var m
var cur := -1                # mission being played (0..4), -1 none
var state := "idle"          # idle | active | failed | success | choice | ended
var phase := ""
var title := ""
var obj := ""
var timer := -1.0
var pay := 0
var fail_reason := ""
var banner := ""
var banner_t := 0.0
var has_target := false
var target := Vector3.ZERO
var t_phase := 0.0           # seconds spent in the current phase
var extras: Array = []       # nodes owned by the running mission
var foes: Array = []         # dictionaries, see make_foe
var guards: Array = []
var detect := 0.0
var fare := 0.0
var meter_on := false
var fade := 0.0
var fade_to := 0.0
var fade_cb := Callable()
var giver: Node3D
var giver_ring: MeshInstance3D
var giver_beam: MeshInstance3D
var hub := Vector3(7.4, 0.0, 48.0)
var trail: Array = []
var trail_acc := 0.0
var strip := 0.0
var strip_total := 0.0
var ambient: Array = []
var saved_tod := 0.0
var saved_tod_fixed := false
var zone3_built := false
var zone4_built := false
var shipments := 0
var fares_done := 0
var pax: Array = []
var cur_pax := -1
var bus: Node3D
var car: Node3D
var traffic_added: Array = []
var traffic_t := 0.0
var patrols: Array = []
var ledger: MeshInstance3D
var have_item := false
var thief: Dictionary = {}
var path_pts: Array = []
var bot_on := false
var bot_log_t := 0.0
var cap_on := false
var cap_done := {}
var msg_line := ""
var last_state_print := ""
var ending_text := ""

const TITLES := ["يوم أول في الحارة", "الدين", "العربية المسروقة", "ليلة الفرح", "مطاردة الكوبري"]
const BASE_PAY := [250, 450, 700, 1100, 2000]
const BASE_TIME := [150.0, 140.0, 95.0, 150.0, 100.0]
const INTRO := [
	"المعلم صقر: يا سيد، النهاردة أول يوم ليك. خد الميكروباص وودّي الزباين قبل الزحمة.",
	"المعلم صقر: فلوسي عند التجار. هات الشحنات التلاتة، وخلي بالك من الكمين.",
	"نور: عربيتي اتسرقت من الورشة! اتتبّع الحرامية في الحواري واجيبها قبل ما تتفكك.",
	"المعلم صقر: الليلة فرح عند الباشا زكي. ادخل المخزن وهات الدفتر من غير ما حد يشوفك.",
	"المعلم صقر: الباشا زكي عرف! اهرب بالعربية من الحارة للكورنيش وعلى الكوبري.",
]

func _ready() -> void:
	set_process(false)

# ---------------------------------------------------------------- difficulty
func diff(i: int) -> Dictionary:
	return {
		"peds": 3 * i,
		"cop_spd": 1.0 + 0.12 * i,
		"cop_gap": 1.0 - 0.15 * i,
		"cop_extra": (1 if i >= 2 else 0) + (1 if i >= 4 else 0),
		"cop_dist": 64.0 - 5.0 * i,
		"heat": 1.0 + 0.25 * i,
		"time": 1.0 - 0.07 * i,
		"pay": 1.0 + 0.3 * i,
		"patrol": mini(i, 3),
		"chaser_spd": 15.0 + 1.6 * i,
		"ram": 8.0 + 1.5 * i,
	}

func apply_world() -> void:
	# World difficulty follows the saved mission index, in free roam as well as in missions.
	var d := diff(m.mission_idx)
	m.d_cop_spd = d["cop_spd"]
	m.d_cop_gap = d["cop_gap"]
	m.d_cop_extra = d["cop_extra"]
	m.d_cop_dist = d["cop_dist"]
	m.d_heat = d["heat"]
	var want: int = d["peds"]
	var models := ["Remy", "Kate", "Megan", "Alex"]
	while ambient.size() < want:
		var k := ambient.size()
		var side := 1 if k % 2 == 0 else -1
		var z: float = -60.0 + fmod(float(k) * 17.3, 120.0)
		var n: Node3D = m._mk_npc(models[k % models.size()], Vector3(side * 7.4, 0.16, z), "walk")
		ambient.append(n)
	print("DIFF idx=%d peds_extra=%d npcs=%d cop_spd=%.2f cop_gap=%.2f cop_extra=%d cop_dist=%.0f heat_x=%.2f time_x=%.2f pay_x=%.2f patrols=%d" % [
		m.mission_idx, ambient.size(), m.npcs.size(), d["cop_spd"], d["cop_gap"], d["cop_extra"], d["cop_dist"], d["heat"], d["time"], d["pay"], d["patrol"]])

func setup() -> void:
	apply_world()
	_build_giver()
	set_process(true)
	print("MISSION setup idx=%d choice=%s" % [m.mission_idx, m.mission_choice])
	if OS.get_environment("MTEST") != "":
		bot_on = true
		cap_on = OS.get_environment("MCAP") != ""
		m.title_on = false
		m.hud.visible = true

# ---------------------------------------------------------------- giver
func _build_giver() -> void:
	giver = m.boss
	giver.position = Vector3(hub.x, 0.16, hub.z)
	giver.rotation.y = -PI / 2.0
	var mm := StandardMaterial3D.new()
	mm.albedo_color = Color(1.0, 0.8, 0.2, 0.28)
	mm.emission_enabled = true
	mm.emission = Color(1.0, 0.72, 0.12)
	mm.emission_energy_multiplier = 2.0
	mm.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	mm.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	mm.cull_mode = BaseMaterial3D.CULL_DISABLED
	giver_beam = MeshInstance3D.new()
	var cm := CylinderMesh.new()
	cm.top_radius = 0.9
	cm.bottom_radius = 0.9
	cm.height = 16.0
	cm.radial_segments = 20
	giver_beam.mesh = cm
	giver_beam.material_override = mm
	giver_beam.position = Vector3(hub.x, 8.0, hub.z)
	m.add_child(giver_beam)
	giver_ring = MeshInstance3D.new()
	var rm := CylinderMesh.new()
	rm.top_radius = 1.9
	rm.bottom_radius = 1.9
	rm.height = 0.05
	rm.radial_segments = 28
	giver_ring.mesh = rm
	giver_ring.material_override = mm
	giver_ring.position = Vector3(hub.x, 0.09, hub.z)
	m.add_child(giver_ring)
	var lb: Label3D = m.label3d(m, "المعلم صقر", Vector3(hub.x - 0.2, 2.5, hub.z), 0.0, 0.009, Color(1, 0.9, 0.5))
	lb.billboard = BaseMaterial3D.BILLBOARD_ENABLED
	lb.double_sided = true
	lb.no_depth_test = true

func giver_active() -> bool:
	return state in ["idle", "ended"] and m.mission_idx < 5

func prompt_for(pp: Vector3) -> String:
	if state != "idle":
		return ""
	if Vector2(hub.x - pp.x, hub.z - pp.z).length() < 3.8:
		if m.mission_idx >= 5:
			return "المعلم صقر: الحكاية خلصت"
		return "مهمة %s: %s" % [m.hud.ar_num(m.mission_idx + 1), TITLES[m.mission_idx]]
	return ""

# ---------------------------------------------------------------- lifecycle
func start(i: int) -> void:
	if state == "active":
		return
	cur = i
	state = "active"
	m.job_stage = 0
	if m.job_marker != null:
		m.job_marker.visible = false
	var d := diff(i)
	title = TITLES[i]
	pay = int(BASE_PAY[i] * d["pay"])
	timer = -1.0
	has_target = false
	t_phase = 0.0
	foes.clear()
	guards.clear()
	detect = 0.0
	trail.clear()
	m.health = 100.0
	m.heat = 0.0
	m.stars = 0
	ending_text = ""
	print("MISSION start n=%d title=%s pay=%d time_base=%.0f time_scaled=%.0f diff_idx=%d" % [i + 1, title, pay, BASE_TIME[i], BASE_TIME[i] * d["time"], m.mission_idx])
	m.toast(INTRO[i])
	msg_line = INTRO[i]
	banner_t = 0.0
	_patrols_spawn(d["patrol"])
	match i:
		0: _m1_start()
		1: _m2_start()
		2: _m3_start()
		3: _m4_start()
		4: _m5_start()
	if bot_on and OS.get_environment("MCLEAR") != "":
		# test-only: move the street's cars out of the way (not freed, so nothing dangles)
		for c in m.traffic:
			if is_instance_valid(c):
				c.position = Vector3(c.position.x, -40.0, c.position.z)
		for c2 in m.parked:
			if is_instance_valid(c2) and c2 != bus and c2 != car:
				c2.position = Vector3(c2.position.x, -40.0, c2.position.z)
		print("MISSION test-only: street cars moved below ground (MCLEAR)")
	snap("m%d_start" % (i + 1))

func set_phase(p: String, o: String) -> void:
	phase = p
	obj = o
	t_phase = 0.0
	print("MISSION n=%d phase=%s obj=[%s] timer=%.1f" % [cur + 1, p, o, timer])

func set_target(p: Vector3) -> void:
	target = p
	has_target = true
	m.job_target = p
	m._job_marker()
	m.job_marker.position = p + Vector3(0, 0.06, 0)
	m.job_marker.visible = true

func clear_target() -> void:
	has_target = false
	if m.job_marker != null:
		m.job_marker.visible = false

func tscale() -> float:
	return diff(m.mission_idx)["time"]

func fail(reason: String) -> void:
	if state != "active":
		return
	state = "failed"
	fail_reason = reason
	clear_target()
	m.stick_vec = Vector2.ZERO
	print("MISSION FAIL n=%d reason=[%s] phase=%s timer=%.1f" % [cur + 1, reason, phase, timer])
	snap("m%d_fail" % (cur + 1))

func retry() -> void:
	if state != "failed":
		return
	var i := cur
	print("MISSION RETRY n=%d" % (i + 1))
	cleanup()
	state = "idle"
	_reset_player_for(i)
	start(i)

func quit_mission() -> void:
	var i := cur
	cleanup()
	state = "idle"
	cur = -1
	m.player.position = Vector3(hub.x - 3.0, 0.16, hub.z + 2.0)
	m.mode = "foot"
	print("MISSION quit n=%d" % (i + 1))

func _reset_player_for(_i: int) -> void:
	if m.mode == "car":
		m.exit_car(true)
	m.mode = "foot"
	m.pmodel.visible = true
	m.health = 100.0
	m.dead_t = 0.0
	m.player.position = Vector3(hub.x - 3.0, 0.16, hub.z + 2.0)
	m.player.velocity = Vector3.ZERO

func succeed(extra_text := "") -> void:
	if state != "active" and state != "choice":
		return
	var cash_before: int = m.cash
	m.cash += pay
	var i := cur
	m.mission_idx = maxi(m.mission_idx, i + 1)
	m.save_game()
	state = "success"
	banner = "نجحت المهمة  +%s ج" % m.hud.ar_num(pay)
	banner_t = 5.0
	ending_text = extra_text
	clear_target()
	print("MISSION SUCCESS n=%d payout=%d cash %d->%d mission_idx=%d saved" % [i + 1, pay, cash_before, m.cash, m.mission_idx])
	snap("m%d_success" % (i + 1))

func finish_success() -> void:
	cleanup()
	state = "idle" if m.mission_idx < 5 else "ended"
	cur = -1
	apply_world()

func cleanup() -> void:
	for n in extras:
		if is_instance_valid(n):
			n.queue_free()
	extras.clear()
	for f in foes:
		if is_instance_valid(f["node"]):
			f["node"].queue_free()
	foes.clear()
	for g in guards:
		if is_instance_valid(g["node"]):
			g["node"].queue_free()
	guards.clear()
	for c in m.hostile:
		if is_instance_valid(c):
			c.queue_free()
	m.hostile.clear()
	for c2 in traffic_added:
		if is_instance_valid(c2):
			m.traffic.erase(c2)
			c2.queue_free()
	traffic_added.clear()
	for c3 in patrols:
		if is_instance_valid(c3):
			m.traffic.erase(c3)
			c3.queue_free()
	patrols.clear()
	for p in pax:
		if is_instance_valid(p["node"]):
			p["node"].queue_free()
	pax.clear()
	for car_n in [bus, car]:
		if car_n != null and is_instance_valid(car_n):
			if m.drive_car == car_n:
				m.exit_car(true)
			m.parked.erase(car_n)
			car_n.queue_free()
	bus = null
	car = null
	if m.mode == "car":
		m.exit_car(true)
	if m.tod_fixed and OS.get_environment("TOD") == "":
		m.tod_fixed = saved_tod_fixed
		m.tod = saved_tod
		m._tod_apply()
	clear_target()
	meter_on = false
	have_item = false
	thief = {}
	strip = 0.0
	detect = 0.0

func on_player_down() -> void:
	# called from main.respawn() / release_arrest()
	if state == "active":
		fail("وقعت ومقدرتش تكمل")

func consume_action() -> bool:
	if state == "failed":
		retry()
		return true
	return false

func choice_rects(s: Vector2) -> Array:
	return [Rect2(s.x * 0.5 - 330, s.y * 0.5 + 10, 310, 84), Rect2(s.x * 0.5 + 20, s.y * 0.5 + 10, 310, 84)]

func fail_rects(s: Vector2) -> Array:
	return [Rect2(s.x * 0.5 - 330, s.y * 0.5 + 40, 310, 76), Rect2(s.x * 0.5 + 20, s.y * 0.5 + 40, 310, 76)]

func tap(p: Vector2) -> bool:
	var s: Vector2 = m.get_viewport().get_visible_rect().size
	if state == "choice":
		var r := choice_rects(s)
		if r[0].has_point(p):
			choose(0)
			return true
		if r[1].has_point(p):
			choose(1)
			return true
		return true
	if state == "failed":
		var r2 := fail_rects(s)
		if r2[0].has_point(p):
			retry()
		elif r2[1].has_point(p):
			cleanup()
			state = "idle"
			cur = -1
			m.player.position = Vector3(hub.x - 3.0, 0.16, hub.z + 2.0)
		return true
	return state == "success"

func choose(c: int) -> void:
	if state != "choice":
		return
	m.mission_choice = "stay" if c == 0 else "newpage"
	print("MISSION CHOICE n=5 choice=%s" % m.mission_choice)
	if c == 0:
		succeed("سيد فضل مع المعلم صقر. الحارة لسه بتاعته، والدفتر اتحرق.")
	else:
		succeed("سيد مشي وفتح صفحة جديدة. الدفتر راح للنيابة والحارة اتغيرت.")

# ---------------------------------------------------------------- helpers
func d2(a: Vector3, b: Vector3) -> float:
	return Vector2(a.x - b.x, a.z - b.z).length()

func spawn_car(kind: String, pos: Vector3, ry: float, paint: Color, driver := true) -> Node3D:
	var c: Node3D = m.make_car(kind, paint)
	c.position = pos
	c.rotation.y = ry
	m.add_child(c)
	if driver and kind in ["taxi", "microbus", "tuktuk"]:
		m._fit_driver(c)
	return c

func car_dead(c: Node3D) -> bool:
	return c == null or not is_instance_valid(c) or bool(c.get_meta("blown", false)) or float(c.get_meta("hp", 100.0)) <= 0.0

func in_car(c: Node3D) -> bool:
	return m.mode == "car" and m.drive_car == c

func marker(pos: Vector3, col: Color, r := 1.7, h := 0.05) -> MeshInstance3D:
	var mi := MeshInstance3D.new()
	var cm := CylinderMesh.new()
	cm.top_radius = r
	cm.bottom_radius = r
	cm.height = h
	cm.radial_segments = 24
	mi.mesh = cm
	var mm := StandardMaterial3D.new()
	mm.albedo_color = Color(col.r, col.g, col.b, 0.5)
	mm.emission_enabled = true
	mm.emission = col
	mm.emission_energy_multiplier = 2.0
	mm.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	mm.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	mi.material_override = mm
	mi.position = pos + Vector3(0, 0.1, 0)
	m.add_child(mi)
	extras.append(mi)
	return mi

func actor(model: String, pos: Vector3) -> Node3D:
	var n: Node3D = m._mk_npc(model, pos, "mission")
	m.npcs.erase(n)
	extras.append(n)
	return n

func anim_speed(n: Node3D, sp: float) -> void:
	var ap = n.get_meta("ap")
	if ap:
		ap.speed_scale = sp

func face(n: Node3D, dir: Vector3) -> void:
	if Vector2(dir.x, dir.z).length() > 0.05:
		n.rotation.y = lerp_angle(n.rotation.y, atan2(dir.x, dir.z), 0.25)

func make_foe(model: String, pos: Vector3, hp: float, spd: float, dmg: float) -> Dictionary:
	var n: Node3D = actor(model, pos)
	anim_speed(n, 0.0)
	var f := {"node": n, "hp": hp, "alive": true, "spd": spd, "dmg": dmg, "atk": 0.0, "active": false, "y": pos.y, "tag": ""}
	foes.append(f)
	return f

func foe_hit(origin: Vector3, fwd: Vector3, dmg: float) -> void:
	for f in foes:
		if not f["alive"]:
			continue
		var n: Node3D = f["node"]
		var d: Vector3 = n.position - origin
		d.y = 0
		if d.length() < 2.2 and d.normalized().dot(fwd) > 0.1:
			f["hp"] = float(f["hp"]) - dmg
			n.position += d.normalized() * 0.3
			f["active"] = true
			print("MISSION foe hit tag=%s hp=%.1f" % [f["tag"], f["hp"]])
			if float(f["hp"]) <= 0.0:
				f["alive"] = false
				anim_speed(n, 0.0)
				var tw := create_tween()
				tw.tween_property(n, "rotation:x", -PI / 2.0, 0.25)
				tw.parallel().tween_property(n, "position:y", float(f["y"]) + 0.3, 0.25)
				print("MISSION foe down tag=%s" % f["tag"])

func foes_alive(tag := "") -> int:
	var c := 0
	for f in foes:
		if f["alive"] and (tag == "" or f["tag"] == tag):
			c += 1
	return c

func update_foes(dt: float) -> void:
	for f in foes:
		if not f["alive"] or not f["active"]:
			continue
		var n: Node3D = f["node"]
		var to_p: Vector3 = m.player.position - n.position
		to_p.y = 0
		var dl: float = to_p.length()
		face(n, to_p)
		if m.mode == "car":
			anim_speed(n, 0.0)
			continue
		if dl > 1.5:
			n.position += to_p.normalized() * float(f["spd"]) * dt
			anim_speed(n, 1.8)
		else:
			anim_speed(n, 0.0)
			f["atk"] = float(f["atk"]) + dt
			if float(f["atk"]) > 1.2:
				f["atk"] = 0.0
				m.hurt_player(f["dmg"])
				m.cam_shake(0.1, 0.12)
				print("MISSION foe hits player tag=%s hp=%.1f" % [f["tag"], m.health])

func _patrols_spawn(n: int) -> void:
	for i in n:
		var c := spawn_car("police", Vector3(2.4 if i % 2 == 0 else -2.4, 0, -40.0 + i * 30.0), 0.0 if i % 2 == 0 else PI, Color(0.96, 0.96, 0.95), false)
		c.set_meta("dir", 1.0 if i % 2 == 0 else -1.0)
		c.set_meta("patrol", true)
		m.traffic.append(c)
		patrols.append(c)
	if n > 0:
		print("MISSION patrol cars=%d" % n)

func _patrol_check() -> void:
	if m.mode != "car" or m.drive_car == null:
		return
	for c in patrols:
		if is_instance_valid(c) and d2(c.position, m.drive_car.position) < 3.0 and not c.get_meta("hit", false):
			c.set_meta("hit", true)
			m.heat = maxf(m.heat, 2.0)
			m.stars = maxi(m.stars, 2)
			m.toast("خبطت عربية بوليس!")
			print("MISSION patrol collision -> stars=%d" % m.stars)

# ---------------------------------------------------------------- per-frame
func _process(dt: float) -> void:
	if m == null or m.player == null:
		return
	if fade_dir_active:
		_fade_step(dt)
	if banner_t > 0.0:
		banner_t -= dt
		if banner_t <= 0.0 and state == "success":
			finish_success()
	if state == "active":
		t_phase += dt
		if timer >= 0.0:
			timer -= dt
			if timer <= 0.0:
				timer = 0.0
				fail("خلص الوقت")
				return
		if m.dead_t > 0.0:
			on_player_down()
			return
		_patrol_check()
		_trail_step(dt)
		update_foes(dt)
		_hostile_step(dt)
		match cur:
			0: _m1(dt)
			1: _m2(dt)
			2: _m3(dt)
			3: _m4(dt)
			4: _m5(dt)
	if giver != null and giver_ring != null:
		giver_ring.rotation.y += dt * 1.2
		var vis := giver_active()
		giver_ring.visible = vis
		giver_beam.visible = vis
		if vis and state == "idle":
			giver_beam.scale.x = 1.0 + 0.08 * sin(Time.get_ticks_msec() / 300.0)
	if bot_on:
		_bot(dt)

func _trail_step(dt: float) -> void:
	trail_acc += dt
	var p: Vector3 = m.player.position
	if trail.is_empty() or d2(trail[trail.size() - 1], p) > 1.6:
		trail.append(p)
		if trail.size() > 400:
			trail.pop_front()

# hostile cars follow the player's own trail, so they stay on the roads and the bridge deck
func _hostile_step(dt: float) -> void:
	for c in m.hostile:
		if not is_instance_valid(c):
			continue
		if c.get_meta("role", "chase") != "chase":
			continue
		var pp: Vector3 = m.player.position
		var to_p: Vector3 = pp - c.position
		to_p.y = 0
		var dl: float = to_p.length()
		var goal := pp
		if dl > 14.0 and trail.size() > 2:
			var bi := int(c.get_meta("ti", 0))
			bi = clampi(bi, 0, trail.size() - 1)
			while bi < trail.size() - 1 and d2(c.position, trail[bi]) < 3.0:
				bi += 1
			c.set_meta("ti", bi)
			goal = trail[bi]
		var dv: Vector3 = goal - c.position
		dv.y = 0
		if dv.length() > 0.5:
			var spd: float = float(c.get_meta("spd", 16.0))
			c.position += dv.normalized() * spd * dt
			c.rotation.y = lerp_angle(c.rotation.y, atan2(dv.x, dv.z), min(1.0, dt * 5.0))
		if c.position.z > -70.0:
			c.position.x = clampf(c.position.x, -5.4, 5.4)
		elif c.position.z < -92.0 and c.position.z > -140.0:
			c.position.x = clampf(c.position.x, -7.0, 7.0)
		if m.mode == "car" and m.drive_car != null and dl < 4.6:
			var rt: float = float(c.get_meta("ram_t", 0.0)) - dt
			c.set_meta("ram_t", rt)
			if rt <= 0.0:
				c.set_meta("ram_t", 1.5)
				var dmg: float = diff(m.mission_idx)["ram"]
				m.drive_car.set_meta("hp", maxf(0.0, float(m.drive_car.get_meta("hp", 100.0)) - dmg))
				m._car_hp_fx(m.drive_car)
				m.car_speed = -absf(m.car_speed) * 0.3 - 1.0
				m.cam_shake(0.2, 0.22)
				m.toast("خبطوا فيك!")
				print("MISSION hostile ram dmg=%.1f car_hp=%.1f" % [dmg, m.drive_car.get_meta("hp", 100.0)])

func hostile_car(pos: Vector3, ry: float, role: String, kind := "sedan") -> Node3D:
	var c := spawn_car(kind, pos, ry, Color(0.08, 0.08, 0.1), false)
	c.set_meta("role", role)
	c.set_meta("spd", diff(m.mission_idx)["chaser_spd"])
	m.hostile.append(c)
	return c

# ---------------------------------------------------------------- fade / scene cuts
var fade_dir_active := false
var fade_phase := 0
func cut_to(pos: Vector3, yaw: float, after: Callable) -> void:
	fade_dir_active = true
	fade_phase = 0
	fade = 0.0
	fade_cb = after
	set_meta("cut_pos", pos)
	set_meta("cut_yaw", yaw)

func _fade_step(dt: float) -> void:
	if fade_phase == 0:
		fade = minf(1.0, fade + dt * 3.0)
		if fade >= 1.0:
			var p: Vector3 = get_meta("cut_pos")
			if m.mode == "car" and m.drive_car != null:
				m.drive_car.position = p
				m.drive_car.rotation.y = get_meta("cut_yaw")
				m.car_speed = 0.0
			m.player.position = p
			m.player.velocity = Vector3.ZERO
			m.cam_yaw = get_meta("cut_yaw") + PI
			m.cam.position = p + Vector3(0, 3.0, 0)
			fade_phase = 1
			if fade_cb.is_valid():
				fade_cb.call()
	else:
		fade = maxf(0.0, fade - dt * 2.5)
		if fade <= 0.0:
			fade_dir_active = false

# ---------------------------------------------------------------- capture + bot helpers
func snap(tag: String) -> void:
	if not cap_on or cap_done.has(tag):
		return
	cap_done[tag] = true
	call_deferred("_snap_now", tag)

func _snap_now(tag: String) -> void:
	await get_tree().process_frame
	await get_tree().process_frame
	await RenderingServer.frame_post_draw
	var img: Image = m.get_viewport().get_texture().get_image()
	if img != null:
		img.save_png("/tmp/mframe_%s.png" % tag)
		print("MFRAME saved /tmp/mframe_%s.png" % tag)

func bot_walk(p: Vector3, run := true) -> void:
	var dv: Vector3 = p - m.player.position
	dv.y = 0
	m.stick_id = 0
	if dv.length() < 0.4:
		m.stick_vec = Vector2.ZERO
		return
	var l: Vector3 = dv.normalized().rotated(Vector3.UP, -m.cam_yaw)
	m.stick_vec = Vector2(l.x, l.z) * (1.0 if run else 0.55)

func bot_drive(p: Vector3, slow := false) -> void:
	var c: Node3D = m.drive_car
	if c == null:
		return
	var dv: Vector3 = p - c.position
	dv.y = 0
	var want := atan2(dv.x, dv.z)
	var err := wrapf(want - c.rotation.y, -PI, PI)
	var steer := clampf(-err * 1.6, -1.0, 1.0)
	var thr := -1.0
	if slow or dv.length() < 8.0 and absf(err) > 0.6:
		thr = -0.35
	if absf(err) > 1.2 and m.car_speed > 8.0:
		thr = 0.0
	# keep clear of cars and people ahead
	var fwd := Vector3(sin(c.rotation.y), 0, cos(c.rotation.y))
	var rgt := Vector3(cos(c.rotation.y), 0, -sin(c.rotation.y))
	var obs: Array = []
	obs.append_array(m.traffic)
	obs.append_array(m.parked)
	obs.append_array(m.cops)
	obs.append_array(m.hostile)
	for o in obs:
		if o == c or not is_instance_valid(o) or o == bus or o == car:
			continue
		var rel: Vector3 = o.position - c.position
		rel.y = 0
		var ah := rel.dot(fwd)
		var lt := rel.dot(rgt)
		if ah > 0.0 and ah < 12.0 and absf(lt) < 1.9:
			var sgn := 1.0 if lt > 0.8 else (-1.0 if lt < -0.8 else (-1.0 if (-c.position.x) * rgt.x > 0.0 else 1.0))
			steer += sgn * (1.0 - ah / 12.0)
			if ah < 8.0:
				thr = maxf(thr, 0.0)
			if ah < 5.0 and m.car_speed > 3.0:
				thr = 0.6
	for n in m.npcs:
		if n.get_meta("st") == "down":
			continue
		var rel2: Vector3 = n.position - c.position
		rel2.y = 0
		var ah2 := rel2.dot(fwd)
		var lt2 := rel2.dot(rgt)
		if ah2 > 0.0 and ah2 < 9.0 and absf(lt2) < 1.6:
			steer += (1.0 if lt2 >= 0.0 else -1.0) * (1.0 - ah2 / 9.0)
	if m.car_speed > (4.5 if slow else 7.0):
		thr = 0.3 if slow and m.car_speed > 6.0 else 0.0
	steer = clampf(steer, -1.0, 1.0)
	m.stick_id = 0
	m.stick_vec = Vector2(steer, thr)

func bot_stop() -> void:
	m.stick_id = 0
	m.stick_vec = Vector2(0, 0.6 if m.car_speed > 1.5 and m.mode == "car" else 0.0)

func bot_enter(c: Node3D) -> bool:
	if m.mode == "car" and m.drive_car == c:
		return true
	if c == null or not is_instance_valid(c):
		return false
	var dv: Vector3 = c.position - m.player.position
	dv.y = 0
	if dv.length() > 2.6:
		bot_walk(c.position)
		return false
	m.stick_vec = Vector2.ZERO
	m.enter_car(c)
	return true

func bot_punch_at(n: Node3D) -> void:
	var dv: Vector3 = n.position - m.player.position
	dv.y = 0
	m.pmodel.rotation.y = atan2(dv.x, dv.z)
	if dv.length() > 1.6:
		bot_walk(n.position)
	else:
		m.stick_vec = Vector2.ZERO
		m.start_attack("Punch")

# ================================================================ MISSION 1
const M1_FARES := [
	{"from": Vector3(-4.0, 0, 26.0), "to": Vector3(4.0, 0, -12.0), "who": "Kate"},
	{"from": Vector3(-4.0, 0, -30.0), "to": Vector3(4.0, 0, -48.0), "who": "Remy"},
	{"from": Vector3(-4.0, 0, -58.0), "to": Vector3(4.0, 0, 15.0), "who": "Megan"},
]

func _m1_start() -> void:
	bus = spawn_car("microbus", Vector3(3.0, 0, 52.0), PI, Color(0.93, 0.93, 0.9))
	bus.set_meta("hp", 100.0)
	m.parked.append(bus)
	fares_done = 0
	cur_pax = -1
	pax.clear()
	for i in M1_FARES.size():
		var f: Dictionary = M1_FARES[i]
		var n := actor(f["who"], f["from"] + Vector3(-1.4, 0.16, 0))
		n.rotation.y = PI / 2.0
		pax.append({"node": n, "state": "wait"})
	traffic_t = 0.0
	set_phase("board", "اركب الميكروباص وابدأ الشغل")
	set_target(bus.position)

func _m1(dt: float) -> void:
	if car_dead(bus):
		fail("الميكروباص باظ")
		return
	match phase:
		"board":
			if in_car(bus):
				timer = BASE_TIME[0] * tscale()
				cur_pax = 0
				_m1_next_pickup()
		"pickup":
			_m1_traffic(dt)
			var p: Dictionary = pax[cur_pax]
			var n: Node3D = p["node"]
			if in_car(bus) and d2(bus.position, n.position) < 6.0 and absf(m.car_speed) < 4.0:
				n.visible = false
				p["state"] = "riding"
				fare = 5.0
				meter_on = true
				m.toast("الزبون ركب — العداد اشتغل")
				print("MISSION M1 pickup %d fare_start=%.1f" % [cur_pax + 1, fare])
				set_phase("drop", "وصّل الزبون واستنى العداد — قف عند العلامة")
				set_target(M1_FARES[cur_pax]["to"])
				snap("m1_meter")
		"drop":
			_m1_traffic(dt)
			if m.mode == "car" and m.drive_car == bus:
				fare += absf(m.car_speed) * dt * 0.55
			var to: Vector3 = M1_FARES[cur_pax]["to"]
			if in_car(bus) and d2(bus.position, to) < 6.0 and absf(m.car_speed) < 4.0:
				var got := int(round(fare))
				m.cash += got
				meter_on = false
				var p2: Dictionary = pax[cur_pax]
				var n2: Node3D = p2["node"]
				n2.visible = true
				n2.position = to + Vector3(1.4, 0.16, 0)
				p2["state"] = "done"
				fares_done += 1
				m.toast("الراجل دفع %s ج" % m.hud.ar_num(got))
				print("MISSION M1 dropoff %d fare=%d cash=%d" % [cur_pax + 1, got, m.cash])
				if fares_done >= 3:
					succeed()
				else:
					cur_pax += 1
					_m1_next_pickup()

func _m1_next_pickup() -> void:
	set_phase("pickup", "روح خد الزبون من العلامة (%s من ٣)" % m.hud.ar_num(cur_pax + 1))
	set_target(M1_FARES[cur_pax]["from"])

func _m1_traffic(dt: float) -> void:
	traffic_t += dt
	if traffic_t > 28.0 and traffic_added.size() < 4:
		traffic_t = 0.0
		var c := spawn_car("taxi", Vector3(-2.6, 0, 68.0), PI, Color(0.96, 0.96, 0.94))
		c.set_meta("dir", -1.0)
		m.traffic.append(c)
		traffic_added.append(c)
		m.toast("الزحمة بتزيد!")
		print("MISSION M1 traffic building cars_added=%d" % traffic_added.size())

# ================================================================ MISSION 2
const M2_SHIP := [Vector3(-6.0, 0, 14.0), Vector3(6.6, 0, -26.0), Vector3(-5.6, 0, -56.0)]
const M2_NAMES := ["سوق الخضار", "تاجر الأقمشة", "مخزن الجملة"]

func _m2_start() -> void:
	car = spawn_car("sedan", Vector3(3.0, 0, 52.0), PI, Color(0.2, 0.22, 0.28))
	car.set_meta("hp", 100.0)
	m.parked.append(car)
	shipments = 0
	set_phase("board", "اركب عربية المعلم")
	set_target(car.position)

func _m2(dt: float) -> void:
	if car_dead(car):
		fail("العربية باظت")
		return
	match phase:
		"board":
			if in_car(car):
				timer = BASE_TIME[1] * tscale()
				_m2_next()
		"collect":
			if in_car(car) and d2(car.position, M2_SHIP[shipments]) < 6.0 and absf(m.car_speed) < 6.0:
				shipments += 1
				m.toast("الشحنة %s اتشالت" % m.hud.ar_num(shipments))
				print("MISSION M2 shipment %d collected at %s" % [shipments, M2_NAMES[shipments - 1]])
				snap("m2_ship%d" % shipments)
				if shipments == 2:
					_m2_ambush()
				elif shipments >= 3:
					set_phase("return", "الشحنات معاك — رجّعها للمعلم صقر")
					set_target(Vector3(hub.x - 2.5, 0, hub.z))
				else:
					_m2_next()
		"escape":
			var near_h := 999.0
			for c in m.hostile:
				if is_instance_valid(c) and c.get_meta("role") == "chase":
					near_h = minf(near_h, d2(c.position, car.position))
			if in_car(car) and d2(car.position, M2_SHIP[2]) < 6.0 and absf(m.car_speed) < 6.0:
				shipments = 3
				m.toast("الشحنة ٣ اتشالت")
				print("MISSION M2 shipment 3 collected, ambush survived hostile_nearest=%.1f car_hp=%.1f" % [near_h, car.get_meta("hp", 100.0)])
				set_phase("return", "اهرب بالشحنات ورجّعها للمعلم صقر")
				set_target(Vector3(hub.x - 2.5, 0, hub.z))
		"return":
			if in_car(car) and d2(car.position, Vector3(hub.x - 2.5, 0, hub.z)) < 7.0 and absf(m.car_speed) < 6.0:
				succeed()

func _m2_next() -> void:
	set_phase("collect", "هات شحنة %s من %s" % [m.hud.ar_num(shipments + 1), M2_NAMES[shipments]])
	set_target(M2_SHIP[shipments])

func _m2_ambush() -> void:
	var d := diff(m.mission_idx)
	# two blockers ahead in the road, chasers coming from behind
	hostile_car(Vector3(-2.2, 0, -34.0), 0.0, "block")
	hostile_car(Vector3(2.8, 0, -44.0), 0.3, "block")
	var n_chase: int = 2 + (1 if m.mission_idx >= 3 else 0)
	for i in n_chase:
		hostile_car(Vector3(-2.0 + i * 3.0, 0, 34.0 + i * 8.0), PI, "chase")
	m.toast("كمين! الرجالة بتوع التاجر وراك!")
	print("MISSION M2 ambush blockers=2 chasers=%d chaser_spd=%.1f" % [n_chase, d["chaser_spd"]])
	set_phase("escape", "كمين! اهرب منهم وهات الشحنة التالتة من %s" % M2_NAMES[2])
	set_target(M2_SHIP[2])
	snap("m2_ambush")

# ================================================================ zones (M3/M4)
func ramp(a: Vector3, b: Vector3, width: float) -> void:
	var sb := StaticBody3D.new()
	var cs := CollisionShape3D.new()
	var bs := BoxShape3D.new()
	var len := a.distance_to(b)
	bs.size = Vector3(width, 0.3, len)
	cs.shape = bs
	sb.add_child(cs)
	var mi := MeshInstance3D.new()
	var bm := BoxMesh.new()
	bm.size = bs.size
	mi.mesh = bm
	mi.material_override = m.mat_color(Color(0.5, 0.46, 0.4))
	sb.add_child(mi)
	m.add_child(sb)
	sb.position = (a + b) * 0.5 - Vector3(0, 0.15, 0)
	sb.look_at(b - Vector3(0, 0.15, 0), Vector3.UP)

func block(cx: float, cz: float, w: float, d: float, h: float, seed_: int) -> void:
	m._facade_block(cx, cz, w, d, h, seed_, false)
	m.car_walls.append(Rect2(cx - w * 0.5, cz - d * 0.5, w, d))

const A_START := Vector3(100.0, 0.2, -209.0)
const A_YARD := Vector3(134.0, 0.2, -270.0)
const A_PATH := [
	Vector3(100.0, 0.0, -209.0), Vector3(100.0, 0.0, -243.0), Vector3(104.0, 0.0, -246.0),
	Vector3(97.0, 0.0, -246.0), Vector3(97.0, 0.0, -254.0), Vector3(104.0, 0.0, -254.0),
	Vector3(108.0, 5.0, -254.0), Vector3(120.0, 5.0, -254.0), Vector3(130.0, 5.0, -254.0),
	Vector3(136.0, 5.0, -254.0), Vector3(142.0, 0.0, -254.0), Vector3(142.0, 0.0, -266.0),
]

func _build_zone3() -> void:
	if zone3_built:
		return
	zone3_built = true
	# alley: x 98..102, walls 7 m high on both sides
	block(91.0, -226.0, 14.0, 36.0, 7.0, 21)
	block(109.0, -226.0, 14.0, 36.0, 7.0, 22)
	# yard behind the alley, a low side wall so the way on is clear
	block(90.0, -262.0, 10.0, 20.0, 6.0, 23)
	# roof block: rooftop at y = 5, reached by a ramp from the ground
	block(123.0, -254.0, 30.0, 12.0, 5.0, 24)
	ramp(Vector3(103.0, 0.0, -254.0), Vector3(109.0, 5.0, -254.0), 3.0)
	# second rooftop, plank between them is part of one slab, so also a walkway down
	ramp(Vector3(145.0, 0.0, -254.0), Vector3(139.0, 5.0, -254.0), 3.0)
	# parapet rails (visual cues, no collision) to read as rooftops
	for i in 7:
		m.box(m, Vector3(110.0 + i * 4.5, 5.35, -259.6), Vector3(3.6, 0.7, 0.2), Color(0.5, 0.45, 0.38))
	# yard: floor mark, crates, wall
	m.box(m, Vector3(134.0, 0.03, -270.0), Vector3(22.0, 0.06, 18.0), Color(0.42, 0.38, 0.32))
	for p in [Vector3(124.0, 0.6, -266.0), Vector3(125.5, 0.6, -266.0), Vector3(144.0, 0.6, -274.0)]:
		m.box(m, p, Vector3(1.2, 1.2, 1.2), Color(0.5, 0.36, 0.2), true)
	m.box(m, Vector3(134.0, 1.5, -280.5), Vector3(22.0, 3.0, 0.5), Color(0.55, 0.5, 0.42), true)
	m.box(m, Vector3(122.75, 1.5, -270.0), Vector3(0.5, 3.0, 22.0), Color(0.55, 0.5, 0.42), true)
	m.box(m, Vector3(145.25, 1.5, -275.0), Vector3(0.5, 3.0, 12.0), Color(0.55, 0.5, 0.42), true)
	m.add_night_light(Vector3(100.0, 6.0, -225.0), Color(1, 0.85, 0.6), 2.0, 14.0)
	m.add_night_light(Vector3(134.0, 6.0, -268.0), Color(1, 0.85, 0.6), 2.4, 18.0)
	print("MISSION zone3 built (alley, rooftop run, yard)")

func _m3_start() -> void:
	_build_zone3()
	strip = 0.0
	set_phase("workshop", "روح ورشة نور وشوف أثر الحرامية")
	set_target(Vector3(-5.0, 0, -36.0))

func _m3(dt: float) -> void:
	match phase:
		"workshop":
			if d2(m.player.position, Vector3(-5.0, 0, -36.0)) < 4.0 and m.mode == "foot":
				clear_target()
				timer = BASE_TIME[2] * tscale()
				strip_total = timer
				m.toast("أثر كاوتش اتجاه الحواري... الحرامية فاتوا من هنا")
				set_phase("cut", "بتتبع الأثر...")
				cut_to(A_START, PI, Callable(self, "_m3_enter"))
		"chase":
			strip += dt
			_m3_thief(dt)
		"yard":
			strip += dt
			if foes_alive() == 0:
				var c := car
				if not m.parked.has(c) and m.drive_car != c:
					m.parked.append(c)
				set_phase("drive", "العربية رجعت! اركبها واطلع من الحوش")
				set_target(Vector3(134.0, 0, -278.0))
				snap("m3_recovered")
		"drive":
			strip += dt
			if car_dead(car):
				fail("العربية باظت")
			elif in_car(car) and d2(car.position, Vector3(134.0, 0, -278.0)) < 5.0:
				timer = -1.0
				set_phase("home", "رجّع العربية لنور")
				cut_to(Vector3(-5.0, 0, -42.0), PI, Callable(self, "_m3_home"))
		"home":
			if in_car(car) and d2(car.position, Vector3(-5.0, 0, -36.0)) < 6.0:
				succeed()

func _m3_enter() -> void:
	m.player.position = A_START
	car = spawn_car("hatch", Vector3(134.0, 0, -271.0), 0.0, Color(0.55, 0.1, 0.1))
	car.set_meta("hp", 100.0)
	# two thieves stripping it, one more runs
	var f1 := make_foe("worker", Vector3(131.0, 0.16, -268.0), 3.0, 3.4 + 0.3 * m.mission_idx, 4.0)
	f1["tag"] = "strip"
	var f2 := make_foe("casual_hoodie", Vector3(137.0, 0.16, -273.0), 3.0, 3.4 + 0.3 * m.mission_idx, 4.0)
	f2["tag"] = "strip"
	var tn := actor("punk", A_PATH[0] + Vector3(0, 0.16, -16.0))
	thief = {"node": tn, "wp": 1, "caught": false, "speed": 5.2 + 0.25 * m.mission_idx}
	tn.position = Vector3(100.0, 0.16, -226.0)
	anim_speed(tn, 2.2)
	strip = 0.0
	set_phase("chase", "الحق الحرامي! متسيبوش يوصل العربية")
	snap("m3_alley")

func _m3_thief(dt: float) -> void:
	if thief.is_empty():
		return
	var tn: Node3D = thief["node"]
	var pct := int(clampf(strip / maxf(strip_total, 1.0), 0.0, 1.0) * 100.0)
	obj = "الحق الحرامي — العربية اتفككت %s٪" % m.hud.ar_num(pct)
	if not thief["caught"]:
		var wi: int = thief["wp"]
		if wi < A_PATH.size():
			var tgt: Vector3 = A_PATH[wi] + Vector3(0, 0.16, 0)
			var dv := tgt - tn.position
			var flat := Vector3(dv.x, 0, dv.z)
			if flat.length() < 0.5:
				thief["wp"] = wi + 1
			else:
				var stp: float = thief["speed"] * dt
				var mv := flat.normalized() * minf(stp, flat.length())
				tn.position.x += mv.x
				tn.position.z += mv.z
				var seg_len := maxf(flat.length(), 0.01)
				tn.position.y = lerpf(tn.position.y, tgt.y, minf(1.0, stp / seg_len * 1.2))
				face(tn, flat)
		else:
			# reached the yard: he joins the strippers
			thief["caught"] = true
			var f := make_foe("punk", tn.position, 3.0, 3.6, 4.0)
			f["tag"] = "strip"
			f["node"].queue_free()
			f["node"] = tn
			print("MISSION M3 thief reached the yard and joined")
		set_target(tn.position)
		if d2(tn.position, m.player.position) < 2.3 and absf(tn.position.y - m.player.position.y) < 2.0:
			thief["caught"] = true
			anim_speed(tn, 0.0)
			var tw := create_tween()
			tw.tween_property(tn, "rotation:x", -PI / 2.0, 0.25)
			tw.parallel().tween_property(tn, "position:y", tn.position.y + 0.3, 0.25)
			m.toast("مسكت الحرامي! باقي العصابة في الحوش")
			print("MISSION M3 thief caught at %s" % tn.position)
			snap("m3_caught")
	if strip >= strip_total:
		fail("العربية اتفككت")
		return
	if phase == "chase" and d2(m.player.position, A_YARD) < 14.0:
		for f2 in foes:
			f2["active"] = true
		set_phase("yard", "اضرب الحرامية اللي بيفككوا العربية")
		set_target(car.position)
		snap("m3_yard")

func _m3_home() -> void:
	set_target(Vector3(-5.0, 0, -36.0))

# ================================================================ MISSION 4
const W_START := Vector3(190.0, 0.2, -284.0)
const W_LEDGER := Vector3(158.0, 0.55, -251.0)
const W_EXIT := Vector3(190.0, 0.0, -286.0)

func _build_zone4() -> void:
	if zone4_built:
		return
	zone4_built = true
	# the wedding lane: x 182..198, road in the middle, bunting and lamps overhead
	m._road(190.0, -250.0, 16.0, 76.0, "z")
	for z in range(-284, -214, 6):
		for xs in [-1, 1]:
			m.box(m, Vector3(190.0 + xs * 9.0, 3.0, float(z)), Vector3(0.14, 6.0, 0.14), Color(0.3, 0.3, 0.32))
		var col: Color = [Color(0.9, 0.2, 0.2), Color(0.95, 0.8, 0.2), Color(0.2, 0.7, 0.4), Color(0.9, 0.4, 0.7)][(z / 6) % 4]
		var bm: MeshInstance3D = m.box(m, Vector3(190.0, 5.8, float(z)), Vector3(18.0, 0.07, 0.07), Color(0.25, 0.2, 0.2))
		var lamp := MeshInstance3D.new()
		var sm := SphereMesh.new()
		sm.radius = 0.28
		sm.height = 0.56
		lamp.mesh = sm
		lamp.material_override = m.mat_emit(col, 2.2)
		lamp.position = Vector3(0.0, -0.3, 0.0)
		bm.add_child(lamp)
		if z % 12 == 0:
			m.add_night_light(Vector3(190.0, 5.0, float(z)), col, 2.2, 12.0)
	# kosha stage and tent
	m.box(m, Vector3(190.0, 0.4, -236.0), Vector3(9.0, 0.8, 5.0), Color(0.55, 0.12, 0.15), true)
	m.box(m, Vector3(190.0, 2.4, -238.4), Vector3(9.0, 4.0, 0.3), Color(0.9, 0.75, 0.25))
	m.label3d(m, "الفرح", Vector3(190.0, 3.6, -238.0), 0.0, 0.012, Color(1, 0.95, 0.7))
	for i in 5:
		m.box(m, Vector3(184.4 + i * 2.6, 0.42, -224.0), Vector3(1.3, 0.84, 1.3), Color(0.85, 0.82, 0.75), true)
	# Zaki's house: compound wall on the west side, storeroom at the back
	var wc := Color(0.62, 0.56, 0.46)
	m.box(m, Vector3(176.0, 1.7, -270.0), Vector3(0.5, 3.4, 40.0), wc, true)       # street wall (x=176) with gap below
	m.box(m, Vector3(160.0, 1.7, -290.0), Vector3(32.0, 3.4, 0.5), wc, true)
	m.box(m, Vector3(144.0, 1.7, -270.0), Vector3(0.5, 3.4, 40.0), wc, true)
	m.box(m, Vector3(160.0, 1.7, -250.0), Vector3(32.0, 3.4, 0.5), wc, true)
	m.car_walls.append(Rect2(143.5, -290.5, 33.0, 41.0))
	# storeroom (x 150..160, z -262..-252), open door on its east side
	m.box(m, Vector3(155.0, 1.6, -262.0), Vector3(10.0, 3.2, 0.4), Color(0.45, 0.4, 0.34), true)
	m.box(m, Vector3(155.0, 1.6, -252.0), Vector3(10.0, 3.2, 0.4), Color(0.45, 0.4, 0.34), true)
	m.box(m, Vector3(150.0, 1.6, -257.0), Vector3(0.4, 3.2, 10.0), Color(0.45, 0.4, 0.34), true)
	m.box(m, Vector3(160.0, 1.6, -259.5), Vector3(0.4, 3.2, 5.0), Color(0.45, 0.4, 0.34), true)
	m.box(m, Vector3(155.0, 3.3, -257.0), Vector3(10.4, 0.3, 10.4), Color(0.4, 0.36, 0.3))
	# sacks and shelves inside
	for p in [Vector3(152.5, 0.5, -259.0), Vector3(153.8, 0.5, -259.0), Vector3(152.5, 0.5, -254.0)]:
		m.box(m, p, Vector3(1.0, 1.0, 1.0), Color(0.7, 0.62, 0.45), true)
	# courtyard cover: crates and a fountain block
	for p2 in [Vector3(166.0, 0.7, -272.0), Vector3(168.0, 0.7, -272.0), Vector3(158.0, 0.7, -276.0), Vector3(150.0, 0.7, -268.0), Vector3(168.0, 0.7, -258.0)]:
		m.box(m, p2, Vector3(1.8, 1.4, 1.8), Color(0.48, 0.33, 0.2), true)
	# a side gap in the street wall, near the south end, the way in for a patient player
	# (the wall segment above leaves x=176, z -290..-250; open a doorway by lowering a gate slab)
	m.add_night_light(Vector3(158.0, 3.0, -256.0), Color(1, 0.8, 0.5), 1.4, 7.0)
	m.add_night_light(Vector3(162.0, 4.0, -272.0), Color(1, 0.85, 0.6), 1.8, 12.0)
	print("MISSION zone4 built (wedding lane, compound, storeroom)")

func _m4_start() -> void:
	_build_zone4()
	saved_tod = m.tod
	saved_tod_fixed = m.tod_fixed
	m.tod = 0.93
	m.tod_fixed = true
	m._tod_apply()
	have_item = false
	detect = 0.0
	set_phase("cut", "الفرح...")
	cut_to(W_START, PI, Callable(self, "_m4_enter"))

func _m4_enter() -> void:
	m.player.position = W_START
	# guests dancing in the lane, busy
	var models := ["Remy", "Kate", "Megan", "Alex", "worker", "casual_2"]
	for i in 16:
		var gx := 185.0 + fmod(float(i) * 2.9, 10.0)
		var gz := -262.0 + float(i / 4) * -0.0 - float(i % 8) * 3.2 + 6.0
		var g := actor(models[i % models.size()], Vector3(gx, 0.16, gz))
		g.rotation.y = float(i) * 1.1
		anim_speed(g, 1.0 + 0.4 * float(i % 3))
	# ledger glowing in the storeroom
	ledger = m.box(m, W_LEDGER, Vector3(0.5, 0.12, 0.7), Color(0.75, 0.1, 0.1))
	ledger.material_override = m.mat_emit(Color(1.0, 0.2, 0.15), 1.6)
	extras.append(ledger)
	var gl := marker(Vector3(W_LEDGER.x, 0.0, W_LEDGER.z), Color(1.0, 0.3, 0.2), 0.9)
	gl.name = "ledger_glow"
	# guards: patrol loops with a view cone
	var d := diff(m.mission_idx)
	var routes := [
		[Vector3(170.0, 0.16, -258.0), Vector3(170.0, 0.16, -280.0)],
		[Vector3(156.0, 0.16, -282.0), Vector3(168.0, 0.16, -282.0), Vector3(168.0, 0.16, -264.0), Vector3(156.0, 0.16, -264.0)],
		[Vector3(162.0, 0.16, -256.0), Vector3(172.0, 0.16, -256.0)],
	]
	var ng := 2 + (1 if m.mission_idx >= 3 else 0)
	for k in ng:
		var gn := actor("suit" if k % 2 == 0 else "punk", routes[k][0])
		anim_speed(gn, 1.0)
		guards.append({"node": gn, "route": routes[k], "wp": 1, "speed": 1.7 + 0.1 * float(m.mission_idx), "range": 10.0 + float(m.mission_idx) * 0.5})
	timer = BASE_TIME[3] * d["time"]
	set_phase("sneak", "ادخل بيت الباشا زكي من غير ما حد يشوفك")
	set_target(Vector3(176.0, 0, -266.0))
	snap("m4_wedding")

func _m4(dt: float) -> void:
	# guard patrol + vision
	var seen_by := 0.0
	for g in guards:
		var gn: Node3D = g["node"]
		var route: Array = g["route"]
		var tgt: Vector3 = route[int(g["wp"]) % route.size()]
		var dv := tgt - gn.position
		dv.y = 0
		if dv.length() < 0.4:
			g["wp"] = (int(g["wp"]) + 1) % route.size()
		else:
			gn.position += dv.normalized() * float(g["speed"]) * dt
			face(gn, dv)
		var to_p: Vector3 = m.player.position - gn.position
		to_p.y = 0
		var dist := to_p.length()
		var fwd := Vector3(sin(gn.rotation.y), 0, cos(gn.rotation.y))
		var rng_v: float = g["range"]
		if m.mode == "foot" and m.attack_t > 0.0:
			rng_v *= 1.6
		elif m.stick_vec.length() > 0.85 or m.run_toggle:
			rng_v *= 1.25
		if dist < rng_v and dist > 0.01 and fwd.dot(to_p.normalized()) > 0.5 and m.player.position.y < 3.0:
			var from := gn.position + Vector3(0, 1.55, 0)
			var to: Vector3 = m.player.position + Vector3(0, 1.1, 0)
			var q := PhysicsRayQueryParameters3D.create(from, to)
			var res: Dictionary = m.get_world_3d().direct_space_state.intersect_ray(q)
			if res.is_empty() or res["collider"] == m.player:
				seen_by = maxf(seen_by, clampf((rng_v - dist) / rng_v + 0.25, 0.2, 1.0))
	if seen_by > 0.0:
		detect = minf(1.0, detect + dt * 0.9 * seen_by)
	else:
		detect = maxf(0.0, detect - dt * 0.35)
	if detect >= 1.0:
		fail("اتشافت!")
		return
	match phase:
		"sneak":
			if d2(m.player.position, Vector3(176.0, 0, -266.0)) < 3.0 or m.player.position.x < 175.0:
				set_phase("ledger", "هات الدفتر من المخزن — العلامة الحمرا")
				set_target(W_LEDGER)
		"ledger":
			if d2(m.player.position, W_LEDGER) < 1.6:
				have_item = true
				if ledger != null:
					ledger.visible = false
				m.toast("خدت الدفتر!")
				print("MISSION M4 ledger taken detect=%.2f" % detect)
				snap("m4_ledger")
				set_phase("escape", "اخرج من البيت بالدفتر من غير ما حد يشوفك")
				set_target(W_EXIT)
		"escape":
			if m.player.position.x > 186.0 and d2(m.player.position, W_EXIT) < 4.0:
				print("MISSION M4 escaped unseen detect_max_end=%.2f" % detect)
				cut_to(Vector3(hub.x - 3.0, 0.16, hub.z + 2.0), 0.0, Callable(self, "_m4_done"))
				set_phase("cut", "")

func _m4_done() -> void:
	if m.tod_fixed and OS.get_environment("TOD") == "":
		m.tod_fixed = saved_tod_fixed
		m.tod = saved_tod
		m._tod_apply()
	succeed()

# ================================================================ MISSION 5
const CHASE_PTS := [Vector3(0, 0, 20.0), Vector3(0, 0, -30.0), Vector3(0, 0, -70.0), Vector3(0, 0, -82.0), Vector3(28.0, 0, -84.0), Vector3(6.0, 0, -86.0), Vector3(0, 0, -100.0), Vector3(0, 0, -116.0)]
var chase_i := 0
var zaki_down := false

func _m5_start() -> void:
	car = spawn_car("sedan", Vector3(3.0, 0, 52.0), PI, Color(0.16, 0.2, 0.3))
	car.set_meta("hp", 100.0)
	m.parked.append(car)
	chase_i = 0
	zaki_down = false
	set_phase("board", "اركب العربية بسرعة!")
	set_target(car.position)

func _m5(dt: float) -> void:
	if phase != "confront" and phase != "choice" and car_dead(car):
		fail("العربية باظت")
		return
	match phase:
		"board":
			if in_car(car):
				timer = BASE_TIME[4] * tscale()
				# Zaki's cars come in behind and block the avenue ahead
				var n_chase: int = 2 + int(m.mission_idx) / 2
				for i in n_chase:
					hostile_car(Vector3(-2.0 + float(i) * 3.5, 0, 66.0 + float(i) * 9.0), PI, "chase")
				hostile_car(Vector3(-3.0, 0, -40.0), 0.0, "block")
				m.heat = 2.0
				m.stars = 2
				m.toast("الباشا زكي بعت رجالته!")
				print("MISSION M5 chasers=%d speed=%.1f stars=%d" % [n_chase, diff(m.mission_idx)["chaser_spd"], m.stars])
				snap("m5_chase_start")
				_m5_next()
		"drive":
			if in_car(car) and d2(car.position, CHASE_PTS[chase_i]) < 9.0:
				print("MISSION M5 checkpoint %d/%d reached pos=(%.0f,%.0f) car_hp=%.0f" % [chase_i + 1, CHASE_PTS.size(), car.position.x, car.position.z, car.get_meta("hp", 100.0)])
				if chase_i == 3:
					snap("m5_corniche")
				if chase_i == 6:
					snap("m5_bridge")
				chase_i += 1
				if chase_i >= CHASE_PTS.size():
					_m5_confront()
				else:
					_m5_next()
		"confront":
			if zaki_down or foes_alive("zaki") == 0 and t_phase > 1.0:
				zaki_down = true
				timer = -1.0
				clear_target()
				set_phase("choice", "سيد، اختار: تفضل مع المعلم ولا تبدأ صفحة جديدة؟")
				state = "choice"
				print("MISSION M5 Zaki down, choice offered")
				snap("m5_choice")

func _m5_next() -> void:
	var labels := ["اخرج من الحارة بالعربية", "كمّل لآخر الشارع", "اوصل للميدان", "دخل في الكورنيش", "لف على الكورنيش", "ارجع ناحية الكوبري", "اطلع على الكوبري", "وسط الكوبري!"]
	set_phase("drive", "%s — اهرب من رجالة الباشا زكي" % labels[chase_i])
	set_target(CHASE_PTS[chase_i])

func _m5_confront() -> void:
	# chasers stop; Zaki's car blocks the deck; on foot from here
	for c in m.hostile:
		if is_instance_valid(c):
			c.set_meta("role", "idle")
	var zc := spawn_car("sedan", Vector3(0, 0, -128.0), PI * 0.5, Color(0.05, 0.05, 0.06), false)
	m.hostile.append(zc)
	zc.set_meta("role", "idle")
	var z := make_foe("suit", Vector3(2.0, 0.16, -124.0), 6.0 + float(m.mission_idx), 3.4, 5.0 + 0.5 * m.mission_idx)
	z["tag"] = "zaki"
	z["active"] = true
	var h := make_foe("punk", Vector3(-2.0, 0.16, -126.0), 3.0, 3.4, 3.0)
	h["tag"] = "zaki"
	h["active"] = true
	m.heat = 0.0
	m.stars = 0
	clear_target()
	set_phase("confront", "الباشا زكي قدامك على الكوبري! اضربه")
	m.toast("نزّل من العربية وواجه الباشا زكي!")
	print("MISSION M5 confrontation foes=%d" % foes.size())
	snap("m5_confront")

# ================================================================ HUD
func draw_hud(h: Control, s: Vector2) -> void:
	if state == "active" or state == "choice":
		h.panel(title, 92.0, 20, Color(1, 0.8, 0.35), s, 22.0, 34.0)
		h.panel(obj, 132.0, 24, Color(1, 0.96, 0.8), s, 26.0, 42.0)
		var y := 180.0
		if timer >= 0.0:
			var tc := Color(1, 0.88, 0.6) if timer > 20.0 else Color(1, 0.4, 0.3)
			h.panel("الوقت: " + h.ar_time(int(timer)), y, 22, tc, s, 22.0, 36.0)
			y += 40.0
		if meter_on:
			h.panel("العداد: %s ج" % h.ar_num(int(round(fare))), y, 24, Color(0.62, 1, 0.52), s, 24.0, 38.0)
			y += 42.0
		if cur == 3 and state == "active":
			var bw := 260.0
			var bx := s.x * 0.5 - bw * 0.5
			h.draw_rect(Rect2(bx, y, bw, 20), Color(0, 0, 0, 0.6), true)
			h.draw_rect(Rect2(bx + 2, y + 2, (bw - 4) * detect, 16), Color(1.0, 0.25 + 0.5 * (1.0 - detect), 0.1), true)
			h.draw_rect(Rect2(bx, y, bw, 20), Color(1, 1, 1, 0.5), false, 2.0)
			h.draw_string(h.font, Vector2(bx, y + 40), "الانتباه", HORIZONTAL_ALIGNMENT_CENTER, bw, 18, Color(1, 0.9, 0.7))
			y += 48.0
		if cur == 2 and strip_total > 0.0 and state == "active" and phase in ["chase", "yard", "drive"]:
			var bw2 := 260.0
			var bx2 := s.x * 0.5 - bw2 * 0.5
			h.draw_rect(Rect2(bx2, y, bw2, 20), Color(0, 0, 0, 0.6), true)
			h.draw_rect(Rect2(bx2 + 2, y + 2, (bw2 - 4) * clampf(strip / strip_total, 0, 1), 16), Color(0.85, 0.3, 0.1), true)
			h.draw_rect(Rect2(bx2, y, bw2, 20), Color(1, 1, 1, 0.5), false, 2.0)
		if cur >= 0 and msg_line != "" and t_phase < 6.0 and phase in ["board", "workshop", "cut", "sneak", "chase"] and m.msg_t <= 0.0:
			h.panel(msg_line, s.y - 120.0, 20, Color(1, 1, 1), s, 22.0, 36.0)
	if state == "choice":
		h.draw_rect(Rect2(0, 0, s.x, s.y), Color(0, 0, 0, 0.45), true)
		h.panel("سيد، اختار", s.y * 0.5 - 90.0, 34, Color(1, 0.85, 0.4), s, 40.0, 56.0)
		h.panel("تفضل مع المعلم ولا تبدأ صفحة جديدة؟", s.y * 0.5 - 28.0, 24, Color(1, 1, 1), s, 30.0, 40.0)
		var r := choice_rects(s)
		var labs := ["أفضل مع المعلم (١)", "صفحة جديدة (٢)"]
		for i in 2:
			h.draw_rect(r[i], Color(0.12, 0.12, 0.14, 0.92), true)
			h.draw_rect(r[i], Color(1, 0.8, 0.25), false, 3.0)
			h.draw_string(h.font, Vector2(r[i].position.x, r[i].position.y + 52), labs[i], HORIZONTAL_ALIGNMENT_CENTER, r[i].size.x, 28, Color(1, 0.95, 0.8))
	if state == "failed":
		h.draw_rect(Rect2(0, 0, s.x, s.y), Color(0.25, 0, 0, 0.5), true)
		h.panel("فشلت المهمة", s.y * 0.5 - 120.0, 40, Color(1, 0.4, 0.3), s, 50.0, 64.0)
		h.panel(fail_reason, s.y * 0.5 - 44.0, 26, Color(1, 1, 1), s, 30.0, 44.0)
		var rf := fail_rects(s)
		var lb := ["حاول تاني (تفاعل)", "اخرج"]
		for i in 2:
			h.draw_rect(rf[i], Color(0.12, 0.12, 0.14, 0.92), true)
			h.draw_rect(rf[i], Color(1, 0.8, 0.25), false, 3.0)
			h.draw_string(h.font, Vector2(rf[i].position.x, rf[i].position.y + 48), lb[i], HORIZONTAL_ALIGNMENT_CENTER, rf[i].size.x, 26, Color(1, 0.95, 0.8))
	if state == "success":
		h.draw_rect(Rect2(0, 0, s.x, s.y), Color(0, 0, 0, 0.35), true)
		h.panel(banner, s.y * 0.5 - 70.0, 40, Color(0.62, 1, 0.52), s, 50.0, 64.0)
		h.panel("المهمة: " + title, s.y * 0.5 + 2.0, 24, Color(1, 0.9, 0.6), s, 28.0, 40.0)
		if ending_text != "":
			h.panel(ending_text, s.y * 0.5 + 52.0, 22, Color(1, 1, 1), s, 28.0, 38.0)
	if fade > 0.0:
		h.draw_rect(Rect2(0, 0, s.x, s.y), Color(0, 0, 0, fade), true)

# ================================================================ autopilot (tests only, MTEST=...)
var bot_state := 0
var bot_fail_done := false
func _bot(dt: float) -> void:
	if state == "failed":
		if OS.get_environment("MFAILRETRY") != "" and not bot_fail_done:
			bot_fail_done = true
			get_tree().create_timer(1.0).timeout.connect(func(): consume_action())
		elif OS.get_environment("MFAILRETRY") == "":
			pass
		return
	if state == "success" or state == "ended":
		return
	if state == "choice":
		if t_phase > 1.0 and not has_meta("chosen"):
			set_meta("chosen", true)
			get_tree().create_timer(2.0).timeout.connect(func(): choose(1 if OS.get_environment("MCHOICE") == "2" else 0))
		return
	if state == "idle":
		var want := int(OS.get_environment("MTEST")) - 1
		if want == m.mission_idx and Time.get_ticks_msec() > 1500:
			# walk to the giver for real and interact through the prompt path
			var hp := Vector3(hub.x - 1.8, 0, hub.z + 0.4)
			if d2(m.player.position, hp) > 1.2:
				bot_walk(hp)
			else:
				m.stick_vec = Vector2.ZERO
				m.update_prompt()
				print("MBOT at giver prompt=[%s] kind=[%s]" % [m.prompt, m.prompt_kind])
				snap("m%d_giver" % (want + 1))
				m.do_action()
		return
	bot_log_t += dt
	if bot_log_t > (1.0 if OS.get_environment("MLOG1") != "" else 5.0):
		bot_log_t = 0.0
		print("MBOT n=%d phase=%s pos=(%.0f,%.1f,%.0f) timer=%.0f mode=%s car_hp=%.0f hp=%.0f" % [cur + 1, phase, m.player.position.x, m.player.position.y, m.player.position.z, timer, m.mode, (m.drive_car.get_meta("hp", 100.0) if m.drive_car != null else -1.0), m.health])
	if OS.get_environment("MFORCEFAIL") != "" and phase != "board" and phase != "cut" and timer > 3.0 and not has_meta("forced") and cur == int(OS.get_environment("MFORCEFAIL")) - 1 and t_phase > 4.0:
		set_meta("forced", true)
		timer = 1.0
		print("MBOT forcing a time-out to test the fail screen")
	match cur:
		0: _bot1()
		1: _bot2()
		2: _bot3()
		3: _bot4()
		4: _bot5()

func _bot1() -> void:
	match phase:
		"board": bot_enter(bus)
		"pickup":
			var tp: Vector3 = M1_FARES[cur_pax]["from"]
			bot_drive(tp, d2(bus.position, tp) < 14.0)
		"drop":
			var to: Vector3 = M1_FARES[cur_pax]["to"]
			bot_drive(to, d2(bus.position, to) < 14.0)

func _bot2() -> void:
	match phase:
		"board": bot_enter(car)
		"collect", "escape":
			var tp: Vector3 = M2_SHIP[shipments if phase == "collect" else 2]
			var wp := tp
			# keep to the lane, steer around the blockers by aiming at the open side
			bot_drive(wp, d2(car.position, tp) < 14.0)
		"return":
			bot_drive(Vector3(hub.x - 2.5, 0, hub.z), d2(car.position, hub) < 14.0)

func _bot3() -> void:
	match phase:
		"workshop": bot_walk(Vector3(-5.0, 0, -36.0))
		"chase":
			if not thief.is_empty() and not thief["caught"]:
				bot_walk(thief["node"].position)
				if d2(thief["node"].position, m.player.position) < 1.9:
					m.start_attack("Punch")
			else:
				# follow the thief's route to the yard
				var wi: int = clampi(int(thief.get("pi", 0)), 0, A_PATH.size() - 1)
				var tgt: Vector3 = A_PATH[wi]
				if d2(tgt, m.player.position) < 1.6:
					thief["pi"] = wi + 1
				bot_walk(tgt + Vector3(0, 0, 0))
		"yard":
			for f in foes:
				if f["alive"]:
					bot_punch_at(f["node"])
					return
		"drive":
			if not in_car(car):
				bot_enter(car)
			else:
				bot_drive(Vector3(134.0, 0, -278.0), true)
		"home":
			bot_drive(Vector3(-5.0, 0, -36.0), d2(car.position, Vector3(-5.0, 0, -36.0)) < 14.0)

func _bot4() -> void:
	match phase:
		"sneak":
			bot_walk(_bot4_route(0), false)
		"ledger":
			bot_walk(_bot4_route(1), false)
		"escape":
			bot_walk(_bot4_route(2), false)

var b4_i := 0
func _bot4_route(stage: int) -> Vector3:
	var routes := [
		[Vector3(186.0, 0, -262.0), Vector3(182.0, 0, -262.0), Vector3(174.0, 0, -262.0)],
		[Vector3(166.0, 0, -262.0), Vector3(162.0, 0, -258.0), Vector3(155.0, 0, -257.0), W_LEDGER],
		[Vector3(162.0, 0, -258.0), Vector3(174.0, 0, -262.0), Vector3(184.0, 0, -266.0), W_EXIT],
	]
	var r: Array = routes[stage]
	if b4_i >= r.size():
		b4_i = r.size() - 1
	if d2(m.player.position, r[b4_i]) < 1.2 and b4_i < r.size() - 1:
		b4_i += 1
	if stage != bot_state:
		bot_state = stage
		b4_i = 0
	return r[b4_i]

func _bot5() -> void:
	match phase:
		"board": bot_enter(car)
		"drive": bot_drive(CHASE_PTS[chase_i], d2(car.position, CHASE_PTS[chase_i]) < 16.0)
		"confront":
			if m.mode == "car":
				bot_stop()
				if absf(m.car_speed) < 3.0:
					m.exit_car()
			else:
				for f in foes:
					if f["alive"]:
						bot_punch_at(f["node"])
						return
