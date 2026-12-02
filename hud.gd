extends Control
var m
var font: Font
var shade: GradientTexture2D
func _ready() -> void:
	mouse_filter = Control.MOUSE_FILTER_IGNORE
	var g := Gradient.new()
	g.set_color(0, Color(0.02, 0.01, 0.0, 0.0))
	g.set_color(1, Color(0.02, 0.01, 0.0, 0.90))
	g.add_point(0.35, Color(0.02, 0.01, 0.0, 0.35))
	g.add_point(0.70, Color(0.02, 0.01, 0.0, 0.70))
	shade = GradientTexture2D.new()
	shade.gradient = g
	shade.fill_from = Vector2(0, 0)
	shade.fill_to = Vector2(0, 1)
	shade.width = 8
	shade.height = 256
var boot_t := 0.0
func _process(_d: float) -> void:
	boot_t += _d
	queue_redraw()

func ar_num(n: int) -> String:
	var d := ["٠", "١", "٢", "٣", "٤", "٥", "٦", "٧", "٨", "٩"]
	var v := n
	if v < 0:
		v = -v
	if v == 0:
		return "٠"
	var out := ""
	while v > 0:
		out = d[v % 10] + out
		v = v / 10
	return out

func ar_time(sec: int) -> String:
	var mm: int = max(0, sec) / 60
	var ss: int = max(0, sec) % 60
	var sss: String = ar_num(ss)
	if ss < 10:
		sss = "٠" + sss
	return ar_num(mm) + ":" + sss

func panel(text: String, y: float, fsz: int, fg: Color, s: Vector2, pad: float, hgt: float) -> void:
	var tw: float = font.get_string_size(text, HORIZONTAL_ALIGNMENT_RIGHT, -1, fsz).x
	var w: float = tw + pad * 2.0
	var x: float = s.x * 0.5 - w * 0.5
	draw_rect(Rect2(x, y, w, hgt), Color(0, 0, 0, 0.58), true)
	draw_rect(Rect2(x, y, w, 3), Color(1, 0.78, 0.2), true)
	draw_string(font, Vector2(x + pad, y + hgt * 0.5 + fsz * 0.36), text, HORIZONTAL_ALIGNMENT_RIGHT, w - pad * 2.0, fsz, fg)

func centers() -> Dictionary:
	var s := get_viewport_rect().size
	var d := {}
	if m != null and m.mode == "seated":
		d["tea"] = [Vector2(s.x / 2.0 - 150, s.y - 110), 60.0]
		d["shisha"] = [Vector2(s.x / 2.0, s.y - 110), 60.0]
		d["stand"] = [Vector2(s.x / 2.0 + 150, s.y - 110), 60.0]
		d["phone"] = [Vector2(70, 300), 52.0]
		d["punch"] = [Vector2(s.x - 140, s.y - 150), 72.0]
		return d
	if m != null and m.mode == "car":
		if m.prompt != "":
			d["act"] = [Vector2(s.x - 140, s.y - 150), 72.0]
		return d
	d["punch"] = [Vector2(s.x - 140, s.y - 150), 72.0]
	d["kick"] = [Vector2(s.x - 290, s.y - 100), 58.0]
	d["run"] = [Vector2(s.x - 110, s.y - 310), 50.0]
	d["phone"] = [Vector2(70, 300), 52.0]
	if m != null and m.prompt != "":
		d["act"] = [Vector2(s.x - 300, s.y - 240), 62.0]
	return d
func button_at(p: Vector2) -> String:
	var c := centers()
	for k in c:
		if p.distance_to(c[k][0]) < c[k][1] + 14.0:
			return k
	return ""
func star(c: Vector2, r: float, col: Color) -> void:
	var pts := PackedVector2Array()
	for i in 10:
		var a := -PI / 2.0 + i * PI / 5.0
		var rr := r if i % 2 == 0 else r * 0.42
		pts.append(c + Vector2(cos(a), sin(a)) * rr)
	draw_colored_polygon(pts, col)
func start_rect(s: Vector2) -> Rect2:
	return Rect2(s.x / 2.0 - 170, s.y * 0.62, 340, 88)

func draw_title_screen(s: Vector2) -> void:
	draw_texture_rect(shade, Rect2(0, 0, s.x, s.y), false)
	draw_rect(Rect2(0, 0, s.x, s.y * 0.14), Color(0, 0, 0, 0.35), true)
	var ty: float = s.y * 0.30
	draw_string(font, Vector2(2, ty + 2), "جاتا6 المصرية", HORIZONTAL_ALIGNMENT_CENTER, s.x, 88, Color(0.12, 0.04, 0.0, 0.65))
	draw_string(font, Vector2(0, ty), "جاتا6 المصرية", HORIZONTAL_ALIGNMENT_CENTER, s.x, 88, Color(1, 0.84, 0.34))
	draw_rect(Rect2(s.x * 0.28, ty + 22, s.x * 0.44, 4), Color(1, 0.82, 0.45))
	draw_string(font, Vector2(0, ty + 66), "حي الباشوات — الجيزة", HORIZONTAL_ALIGNMENT_CENTER, s.x, 30, Color(1, 1, 1, 0.9))
	var b := start_rect(s)
	draw_rect(Rect2(b.position.x + 4, b.position.y + 5, b.size.x, b.size.y), Color(0, 0, 0, 0.5), true)
	draw_rect(b, Color(0.98, 0.78, 0.24), true)
	draw_rect(Rect2(b.position.x, b.position.y, b.size.x, 5), Color(1, 0.92, 0.62), true)
	draw_string(font, Vector2(b.position.x, b.position.y + 60), "ابدأ", HORIZONTAL_ALIGNMENT_CENTER, b.size.x, 42, Color(0.12, 0.06, 0.02))
	draw_string(font, Vector2(0, s.y - 34), "نسخة تجريبية — ٢٠٢٦", HORIZONTAL_ALIGNMENT_CENTER, s.x, 20, Color(1, 1, 1, 0.55))


func top_box(y: float, hgt: float) -> Rect2:
	var r := Rect2(20, y, 264, hgt)
	draw_rect(r, Color(0, 0, 0, 0.72), true)
	draw_rect(r, Color(1, 1, 1, 0.16), false, 2.0)
	return r

func _draw() -> void:
	if m == null: return
	var s := get_viewport_rect().size
	if m.title_on:
		draw_title_screen(s)
		return
	# title
	top_box(12.0, 46.0)
	draw_string(font, Vector2(20, 45), "حي الباشوات", HORIZONTAL_ALIGNMENT_CENTER, 264, 27, Color(1, 0.85, 0.4))
	# stars: dark backing plate, bigger stars, flash pulse when the level goes up
	var fl: float = clampf(m.stars_flash_t / 0.4, 0.0, 1.0)
	var plate := Rect2(s.x - 40 - 4 * 52 - 30, 22, 4 * 52 + 60, 58)
	draw_rect(plate, Color(0, 0, 0, 0.55), true)
	draw_rect(plate, Color(1, 1, 1, 0.18), false, 1.5)
	if fl > 0.0 and m.stars > 0:
		draw_circle(Vector2(s.x - 40 - (m.stars - 1) * 52, 52), 38.0 * fl, Color(1.0, 0.55, 0.1, 0.4 * fl))
	for i in 5:
		var rr: float = 22.0 * (1.0 + 0.5 * fl) if (i < m.stars and fl > 0.0) else 22.0
		var on: bool = i < m.stars
		if on:
			star(Vector2(s.x - 40 - i * 52, 52), rr + 3.0, Color(0, 0, 0, 0.8))
		star(Vector2(s.x - 40 - i * 52, 52), rr, Color(1, 0.85, 0.1) if on else Color(1, 1, 1, 0.28))
	# health
	top_box(68.0, 30.0)
	draw_rect(Rect2(26, 74, 252.0 * clamp(m.health / 100.0, 0, 1), 18), Color(0.85, 0.2, 0.15), true)
	draw_rect(Rect2(26, 74, 252, 18), Color(0, 0, 0, 0.35), false, 1.5)
	# delivery job: measured RTL panels, then an edge indicator only when the target is off camera
	var tgt_on: bool = false
	var tgt_pos := Vector3.ZERO
	var tgt_dist := 0
	if m.missions != null and m.missions.has_target and m.missions.state == "active":
		tgt_on = true
		tgt_pos = m.missions.target
		tgt_dist = int(Vector2(tgt_pos.x - m.player.position.x, tgt_pos.z - m.player.position.z).length())
	if m.job_stage == 1:
		tgt_on = true
		tgt_pos = m.job_target
		tgt_dist = m.job_dist
		panel(m.job_label, 96.0, 22, Color(1, 0.93, 0.62), s, 22.0, 38.0)
		panel("%s م — %s" % [ar_num(m.job_dist), ar_time(m.job_left)], 144.0, 18, Color(1, 0.88, 0.6), s, 18.0, 32.0)
	if tgt_on:
		var tp: Vector3 = tgt_pos + Vector3(0, 1.0, 0)
		var sp: Vector2 = m.cam.unproject_position(tp)
		var behind: bool = m.cam.is_position_behind(tp)
		var margin := Rect2(Vector2(48, 48), s - Vector2(96, 96))
		if behind or not margin.has_point(sp):
			var ctr2 := s * 0.5
			var dv := sp - ctr2
			if behind:
				dv = -dv
			if dv.length() < 1.0:
				dv = Vector2(0, 1)
			dv = dv.normalized()
			var inset := 62.0
			var tx: float = (s.x * 0.5 - inset) / maxf(absf(dv.x), 0.0001)
			var ty: float = (s.y * 0.5 - inset) / maxf(absf(dv.y), 0.0001)
			var ap: Vector2 = ctr2 + dv * minf(tx, ty)
			var perp := Vector2(-dv.y, dv.x)
			draw_circle(ap, 32.0, Color(0, 0, 0, 0.42))
			draw_arc(ap, 32.0, 0, TAU, 28, Color(1, 0.82, 0.25, 0.75), 3.0)
			draw_colored_polygon(PackedVector2Array([ap + dv * 26.0, ap + perp * 16.0 - dv * 7.0, ap - perp * 16.0 - dv * 7.0]), Color(1, 0.82, 0.25, 0.96))
			var lab := "%s م" % ar_num(tgt_dist)
			var lw: float = font.get_string_size(lab, HORIZONTAL_ALIGNMENT_CENTER, -1, 20).x
			var lp: Vector2 = ap - dv * 58.0
			draw_rect(Rect2(lp.x - lw * 0.5 - 10.0, lp.y - 17.0, lw + 20.0, 28.0), Color(0, 0, 0, 0.55), true)
			draw_string(font, Vector2(lp.x - lw * 0.5, lp.y + 5.0), lab, HORIZONTAL_ALIGNMENT_CENTER, lw, 20, Color(1, 0.93, 0.7))
	# stick
	if m.stick_id != -1:
		draw_circle(m.stick_origin, 70, Color(1, 1, 1, 0.14))
		draw_circle(m.stick_origin + (m.stick_pos - m.stick_origin).limit_length(70), 32, Color(1, 1, 1, 0.4))
	else:
		draw_circle(Vector2(150, s.y - 140), 70, Color(1, 1, 1, 0.1))
	# buttons
	var c := centers()
	var labels := {"punch": "ضرب", "kick": "ركل", "run": "جري", "act": "تفاعل", "tea": "شاي", "shisha": "شيشة", "stand": "قوم", "phone": "موبايل"}
	if m.mode == "car": labels["act"] = "انزل"
	for k in c:
		var col := Color(0.8, 0.15, 0.1, 0.55)
		if k == "kick": col = Color(0.9, 0.55, 0.1, 0.55)
		elif k == "run": col = Color(0.15, 0.5, 0.7, 0.55)
		elif k == "act": col = Color(0.15, 0.65, 0.3, 0.7)
		elif k in ["tea", "shisha", "stand"]: col = Color(0.5, 0.3, 0.1, 0.75)
		if k == "run" and m.run_toggle: col = Color(0.2, 0.8, 0.4, 0.8)
		draw_circle(c[k][0], c[k][1], col)
		draw_arc(c[k][0], c[k][1], 0, TAU, 40, Color(1, 1, 1, 0.6), 3.0)
		draw_string(font, c[k][0] + Vector2(-c[k][1], 11), labels[k], HORIZONTAL_ALIGNMENT_CENTER, c[k][1] * 2, 30, Color.WHITE)
	# cash
	top_box(108.0, 40.0)
	draw_string(font, Vector2(20, 137), "%s ج" % ar_num(m.cash), HORIZONTAL_ALIGNMENT_CENTER, 264, 26, Color(0.62, 1, 0.52))
	if m.mode == "car" and m.drive_car != null:
		top_box(158.0, 30.0)
		draw_rect(Rect2(26, 164, 252.0 * clamp(m.drive_car.get_meta("hp", 100.0) / 100.0, 0, 1), 18), Color(0.9, 0.7, 0.1), true)
		draw_rect(Rect2(26, 164, 252, 18), Color(0, 0, 0, 0.35), false, 1.5)
		top_box(198.0, 40.0)
		draw_string(font, Vector2(20, 227), "%s كم/س" % ar_num(int(abs(m.car_speed) * 3.6)), HORIZONTAL_ALIGNMENT_CENTER, 264, 24, Color.WHITE)
	if m.prompt != "":
		draw_rect(Rect2(s.x / 2.0 - 190, s.y - 250, 380, 46), Color(0, 0, 0, 0.6), true)
		draw_string(font, Vector2(s.x / 2.0 - 190, s.y - 217), m.prompt, HORIZONTAL_ALIGNMENT_CENTER, 380, 28, Color(1, 0.9, 0.5))
	if m.msg_t > 0.0:
		var tw2: float = font.get_string_size(m.msg, HORIZONTAL_ALIGNMENT_CENTER, -1, 24).x
		var ww2: float = tw2 + 44.0
		draw_rect(Rect2(s.x * 0.5 - ww2 * 0.5, s.y - 386, ww2, 42), Color(0, 0, 0, 0.62), true)
		draw_string(font, Vector2(s.x * 0.5 - ww2 * 0.5 + 22, s.y - 357), m.msg, HORIZONTAL_ALIGNMENT_RIGHT, ww2 - 44.0, 24, Color.WHITE)
	if m.missions != null:
		m.missions.draw_hud(self, s)
	if m.dead_t > 0.0:
		draw_rect(Rect2(0, 0, s.x, s.y), Color(0.3, 0, 0, 0.6), true)
		draw_string(font, Vector2(0, s.y / 2.0), "مُتّ!", HORIZONTAL_ALIGNMENT_CENTER, s.x, 80, Color(1, 0.3, 0.2))
	if m.arrested:
		draw_arrest(s)
	if m.phone_open:
		draw_phone(s)
		return

func draw_arrest(s: Vector2) -> void:
	draw_rect(Rect2(0, 0, s.x, s.y), Color(0.02, 0.05, 0.14, 0.5), true)
	var ty: float = s.y * 0.30
	draw_rect(Rect2(0, ty - 120, s.x, 250), Color(0, 0, 0, 0.5), true)
	draw_string(font, Vector2(0, ty), "اتقبض عليك", HORIZONTAL_ALIGNMENT_CENTER, s.x, 84, Color(1, 0.86, 0.25))
	draw_string(font, Vector2(0, ty + 54), "النجوم اللي عليك ودّوك القسم", HORIZONTAL_ALIGNMENT_CENTER, s.x, 32, Color(1, 1, 1, 0.9))
	draw_string(font, Vector2(0, ty + 98), "بتطلع بكفالة... وخسرت نص فلوسك", HORIZONTAL_ALIGNMENT_CENTER, s.x, 26, Color(1, 1, 1, 0.65))

func pf(s: Vector2) -> Rect2:
	var w: float = 380.0
	var h: float = minf(s.y - 80.0, 620.0)
	return Rect2(s.x / 2.0 - w / 2.0, s.y / 2.0 - h / 2.0, w, h)

func phead(s: Vector2, title: String, sub: String) -> Rect2:
	var r := pf(s)
	draw_rect(Rect2(r.position.x - 8, r.position.y - 8, r.size.x + 16, r.size.y + 16), Color(0.05, 0.05, 0.06), true)
	draw_rect(r, Color(0.10, 0.11, 0.14), true)
	draw_rect(Rect2(r.position.x, r.position.y, r.size.x, 92), Color(0.16, 0.42, 0.38), true)
	draw_string(font, Vector2(r.position.x, r.position.y + 42), title, HORIZONTAL_ALIGNMENT_CENTER, r.size.x, 34, Color(1, 1, 1))
	if sub != "":
		draw_string(font, Vector2(r.position.x, r.position.y + 78), sub, HORIZONTAL_ALIGNMENT_CENTER, r.size.x, 21, Color(1, 1, 1, 0.82))
	if String(m.phone_page) != "":
		var br := Rect2(r.position.x + 12, r.position.y + 12, 76, 34)
		draw_rect(br, Color(1, 1, 1, 0.18), true)
		draw_string(font, br.position + Vector2(0, 25), "رجوع", HORIZONTAL_ALIGNMENT_CENTER, br.size.x, 20, Color(1, 1, 1, 0.95))
	return r

func draw_phone(s: Vector2) -> void:
	draw_rect(Rect2(0, 0, s.x, s.y), Color(0, 0, 0, 0.55), true)
	match String(m.phone_page):
		"map": draw_map(s)
		"camera": draw_cam(s)
		"taxi": draw_taxi(s)
		"photo": draw_photo(s)
		"msgs": draw_msgs(s)
		"set": draw_set(s)
		_: draw_home(s)

func draw_home(s: Vector2) -> void:
	var r := phead(s, "الموبايل", "حي الباشوات — ٤ جيجا")
	for row in phone_rows(s):
		var rc: Rect2 = row[0]
		draw_rect(rc, Color(1, 1, 1, 0.07), true)
		draw_rect(Rect2(rc.position.x, rc.position.y, 6, rc.size.y), Color(0.3, 0.75, 0.62), true)
		draw_string(font, Vector2(rc.position.x + 22, rc.position.y + 41), String(row[2]), HORIZONTAL_ALIGNMENT_RIGHT, rc.size.x - 40, 27, Color(1, 1, 1))
		if String(row[3]) != "":
			draw_string(font, Vector2(rc.position.x + 18, rc.position.y + 40), String(row[3]), HORIZONTAL_ALIGNMENT_LEFT, rc.size.x - 70, 20, Color(1, 1, 1, 0.62))
	draw_string(font, Vector2(r.position.x, r.position.y + r.size.y - 22), "اضغط موبايل تاني عشان تقفل", HORIZONTAL_ALIGNMENT_CENTER, r.size.x, 19, Color(1, 1, 1, 0.6))

func phone_rows(s: Vector2) -> Array:
	var r := pf(s)
	var out: Array = []
	var rows: Array = [["الرسايل", "٢ جديدة", "p:msgs"], ["الخرايط", "الجيزة", "p:map"],
		["تاكسي البلد", "اطلب عربية", "p:taxi"], ["الكاميرا", "صوّر", "p:camera"], ["الإعدادات", "", "p:set"]]
	var ry: float = r.position.y + 108.0
	for row in rows:
		out.append([Rect2(r.position.x + 14, ry, r.size.x - 28, 60), row[2], row[0], row[1]])
		ry += 70.0
	return out

func map_area(s: Vector2) -> Rect2:
	var r := pf(s)
	return Rect2(r.position.x + 12, r.position.y + 102, r.size.x - 24, r.size.y - 144)

func draw_map(s: Vector2) -> void:
	phead(s, "الخرايط", "القاهرة — الجيزة")
	var a := map_area(s)
	draw_rect(a, Color(0.10, 0.12, 0.11), true)
	var bx0 := -236.0
	var bz0 := -296.0
	var bw := 472.0
	var bd := 376.0
	var sc: float = minf(a.size.x / bw, a.size.y / bd)
	var ox: float = a.position.x + (a.size.x - bw * sc) * 0.5
	var oy: float = a.position.y + (a.size.y - bd * sc) * 0.5
	var mp_of := func(x: float, z: float) -> Vector2:
		return Vector2(ox + (x - bx0) * sc, oy + (z - bz0) * sc)
	for w in m.city_map["water"]:
		var p0: Vector2 = mp_of.call(float(w[0]), float(w[1]))
		draw_rect(Rect2(p0, Vector2(float(w[2]) * sc, float(w[3]) * sc)), Color(0.14, 0.27, 0.34), true)
	for b in m.city_map["blocks"]:
		var p1: Vector2 = mp_of.call(float(b[0]), float(b[1]))
		draw_rect(Rect2(p1, Vector2(float(b[2]) * sc, float(b[3]) * sc)), Color(0.21, 0.26, 0.22), true)
	for r in m.city_map["roads"]:
		var p2: Vector2 = mp_of.call(float(r[0]), float(r[1]))
		draw_rect(Rect2(p2, Vector2(float(r[2]) * sc, float(r[3]) * sc)), Color(0.52, 0.52, 0.54), true)
	# pins
	for pin in m.map_pins:
		var p: Vector3 = pin["pos"]
		var mp: Vector2 = mp_of.call(p.x, p.z)
		var col: Color = pin["col"]
		var big: bool = pin.get("big", false)
		if big:
			draw_circle(mp, 10.0, Color(0, 0, 0, 0.6))
			draw_circle(mp, 6.5, col)
			if p.x >= 0.0:
				draw_string(font, mp + Vector2(12, 6), String(pin["name"]), HORIZONTAL_ALIGNMENT_LEFT, 130, 16, Color(1, 1, 1, 0.95))
			else:
				draw_string(font, mp + Vector2(-142, 6), String(pin["name"]), HORIZONTAL_ALIGNMENT_RIGHT, 130, 16, Color(1, 1, 1, 0.95))
		else:
			draw_circle(mp, 4.0, col)
	# player marker
	var pp: Vector3 = m.player.position
	var ry: float = m.pmodel.rotation.y
	if m.mode == "car" and m.drive_car != null:
		pp = m.drive_car.position
		ry = m.drive_car.rotation.y
	var mp2: Vector2 = mp_of.call(pp.x, pp.z)
	draw_circle(mp2, 13.0, Color(1, 0.85, 0.2, 0.22))
	var dirv := Vector2(sin(ry), cos(ry))
	var perp := Vector2(-dirv.y, dirv.x)
	var tri := PackedVector2Array([mp2 + dirv * 11.0, mp2 - dirv * 6.0 + perp * 6.0, mp2 - dirv * 6.0 - perp * 6.0])
	draw_colored_polygon(tri, Color(1, 0.86, 0.2))
	draw_string(font, Vector2(a.position.x + 8, a.position.y + 22), "انت هنا", HORIZONTAL_ALIGNMENT_LEFT, 120, 16, Color(1, 0.86, 0.2, 0.95))
	draw_string(font, Vector2(a.position.x + 30, a.position.y + a.size.y - 26), "شمال", HORIZONTAL_ALIGNMENT_LEFT, 60, 16, Color(1, 1, 1, 0.75))
	draw_line(Vector2(a.position.x + 22, a.position.y + a.size.y - 22), Vector2(a.position.x + 22, a.position.y + a.size.y - 44), Color(1, 1, 1, 0.75), 2.0)
	draw_line(Vector2(a.position.x + 22, a.position.y + a.size.y - 44), Vector2(a.position.x + 18, a.position.y + a.size.y - 38), Color(1, 1, 1, 0.75), 2.0)
	draw_line(Vector2(a.position.x + 22, a.position.y + a.size.y - 44), Vector2(a.position.x + 26, a.position.y + a.size.y - 38), Color(1, 1, 1, 0.75), 2.0)
	draw_string(font, Vector2(a.position.x, a.position.y + a.size.y + 26), "برج القاهرة · باب زويلة · القلعة · الأهرامات", HORIZONTAL_ALIGNMENT_CENTER, a.size.x, 17, Color(1, 1, 1, 0.7))

func cam_view(s: Vector2) -> Rect2:
	return Rect2(s.x * 0.17, 118, s.x * 0.66, s.y - 262)

func shutter_rect(s: Vector2) -> Rect2:
	return Rect2(s.x / 2.0 - 46, s.y - 128, 92, 92)

func draw_cam(s: Vector2) -> void:
	var v := cam_view(s)
	var bar := Color(0.03, 0.05, 0.06, 0.94)
	draw_rect(Rect2(0, 0, s.x, v.position.y), bar, true)
	draw_rect(Rect2(0, v.position.y + v.size.y, s.x, s.y - v.position.y - v.size.y), bar, true)
	draw_rect(Rect2(0, v.position.y, v.position.x, v.size.y), bar, true)
	draw_rect(Rect2(v.position.x + v.size.x, v.position.y, s.x - v.position.x - v.size.x, v.size.y), bar, true)
	draw_string(font, Vector2(0, 62), "الكاميرا", HORIZONTAL_ALIGNMENT_CENTER, s.x, 40, Color(1, 1, 1))
	draw_string(font, Vector2(0, 96), "صوّر اللي حواليك", HORIZONTAL_ALIGNMENT_CENTER, s.x, 21, Color(1, 1, 1, 0.75))
	var br := Rect2(24, 26, 96, 40)
	draw_rect(br, Color(1, 1, 1, 0.14), true)
	draw_string(font, br.position + Vector2(0, 29), "رجوع", HORIZONTAL_ALIGNMENT_CENTER, br.size.x, 22, Color(1, 1, 1, 0.95))
	var k: float = 30.0
	for corner in [[v.position, 1, 1], [Vector2(v.position.x + v.size.x, v.position.y), -1, 1],
			[Vector2(v.position.x, v.position.y + v.size.y), 1, -1],
			[Vector2(v.position.x + v.size.x, v.position.y + v.size.y), -1, -1]]:
		var p: Vector2 = corner[0]
		draw_line(p, p + Vector2(k * corner[1], 0), Color(1, 1, 1, 0.9), 3.0)
		draw_line(p, p + Vector2(0, k * corner[2]), Color(1, 1, 1, 0.9), 3.0)
	var mc := v.position + v.size / 2.0
	draw_line(Vector2(mc.x - 16, mc.y), Vector2(mc.x + 16, mc.y), Color(1, 1, 1, 0.55), 2.0)
	draw_line(Vector2(mc.x, mc.y - 16), Vector2(mc.x, mc.y + 16), Color(1, 1, 1, 0.55), 2.0)
	var sh := shutter_rect(s)
	draw_circle(sh.position + sh.size / 2.0, 46.0, Color(1, 1, 1, 0.18))
	draw_circle(sh.position + sh.size / 2.0, 36.0, Color(1, 1, 1, 0.92))
	draw_circle(sh.position + sh.size / 2.0, 28.0, Color(0.88, 0.89, 0.9))
	draw_string(font, Vector2(0, s.y - 16), "الصور: %d" % int(m.photo_n), HORIZONTAL_ALIGNMENT_CENTER, s.x, 19, Color(1, 1, 1, 0.7))

func taxi_rows(s: Vector2) -> Array:
	var r := pf(s)
	var out: Array = []
	var n: int = mini(m.map_pins.size(), 10)
	var avail: float = r.size.y - 118.0
	var rh: float = clampf(avail / float(n) - 8.0, 38.0, 54.0)
	var ry: float = r.position.y + 104.0
	for i in n:
		out.append([Rect2(r.position.x + 14, ry, r.size.x - 28, rh), "taxi:%d" % i, String(m.map_pins[i]["name"])])
		ry += rh + 8.0
	return out

func draw_taxi(s: Vector2) -> void:
	var st: String = String(m.taxi_state)
	var sub := "العربية في السكة" if st == "coming" else ("العربية مستنياك" if st == "arrived" else "اطلب عربية توصلّك")
	phead(s, "تاكسي البلد", sub)
	var rows := taxi_rows(s)
	for row in rows:
		var rc: Rect2 = row[0]
		draw_rect(rc, Color(1, 1, 1, 0.07), true)
		draw_rect(Rect2(rc.position.x + rc.size.x - 6, rc.position.y, 6, rc.size.y), Color(0.95, 0.78, 0.2), true)
		draw_string(font, Vector2(rc.position.x + 18, rc.position.y + rc.size.y * 0.66), String(row[2]), HORIZONTAL_ALIGNMENT_RIGHT, rc.size.x - 40, 23, Color(1, 1, 1))
		draw_string(font, Vector2(rc.position.x + 14, rc.position.y + rc.size.y * 0.64), "١٥ ج", HORIZONTAL_ALIGNMENT_LEFT, 80, 18, Color(1, 1, 1, 0.6))
	var r := pf(s)
	draw_string(font, Vector2(r.position.x, r.position.y + r.size.y - 22), "التاكسي بيوقف جانب الطريق", HORIZONTAL_ALIGNMENT_CENTER, r.size.x, 18, Color(1, 1, 1, 0.6))

func draw_photo(s: Vector2) -> void:
	phead(s, "الألبوم", "آخر صورة")
	var r := pf(s)
	var a := Rect2(r.position.x + 16, r.position.y + 108, r.size.x - 32, r.size.y - 190)
	draw_rect(a, Color(0.04, 0.04, 0.05), true)
	if m.photo_tex != null:
		var tex: Texture2D = m.photo_tex
		var th: float = a.size.x * float(tex.get_height()) / float(tex.get_width())
		var pr := Rect2(a.position.x, a.position.y + (a.size.y - th) / 2.0, a.size.x, th)
		draw_texture_rect(tex, pr, false)
	draw_string(font, Vector2(r.position.x, r.position.y + r.size.y - 60), "اتخزنت في موبايلك — %d صورة" % int(m.photo_n), HORIZONTAL_ALIGNMENT_CENTER, r.size.x, 19, Color(1, 1, 1, 0.75))

func draw_msgs(s: Vector2) -> void:
	phead(s, "الرسايل", "٢ جديدة")
	var r := pf(s)
	var msgs: Array = [["الست أم خالد", "ابني رجع البيت امتى؟"], ["محمود الميكانيكي", "العربية جاهزة بكرة الصبح"],
		["قهوة البلد", "الشيشة وصلت، تعالى"], ["شركة التاكسي", "فاتورتك الشهرية ٤٠ ج"]]
	var ry: float = r.position.y + 108.0
	for msg in msgs:
		draw_rect(Rect2(r.position.x + 14, ry, r.size.x - 28, 76), Color(1, 1, 1, 0.07), true)
		draw_string(font, Vector2(r.position.x + 22, ry + 30), String(msg[0]), HORIZONTAL_ALIGNMENT_RIGHT, r.size.x - 44, 22, Color(0.4, 0.85, 0.7))
		draw_string(font, Vector2(r.position.x + 22, ry + 60), String(msg[1]), HORIZONTAL_ALIGNMENT_RIGHT, r.size.x - 44, 19, Color(1, 1, 1, 0.8))
		ry += 86.0

func draw_set(s: Vector2) -> void:
	phead(s, "الإعدادات", "")
	var r := pf(s)
	var items: Array = [["الصوت", "مفتوح"], ["الجرافيك", "عالي"], ["اللغة", "عربي"], ["عن اللعبة", "الأسطى ١.٠"]]
	var ry: float = r.position.y + 108.0
	for it in items:
		draw_rect(Rect2(r.position.x + 14, ry, r.size.x - 28, 58), Color(1, 1, 1, 0.07), true)
		draw_string(font, Vector2(r.position.x + 22, ry + 38), String(it[0]), HORIZONTAL_ALIGNMENT_RIGHT, r.size.x - 44, 23, Color(1, 1, 1))
		draw_string(font, Vector2(r.position.x + 22, ry + 37), String(it[1]), HORIZONTAL_ALIGNMENT_LEFT, 120, 19, Color(1, 1, 1, 0.6))
		ry += 68.0

func phone_tap(p: Vector2) -> String:
	if m == null:
		return ""
	var s := get_viewport_rect().size
	var page := String(m.phone_page)
	var r := pf(s)
	if page != "" and Rect2(r.position.x + 12, r.position.y + 12, 76, 34).has_point(p):
		return "back"
	match page:
		"":
			for row in phone_rows(s):
				if row[0].has_point(p):
					return String(row[1])
		"camera":
			if shutter_rect(s).has_point(p):
				return "shutter"
		"taxi":
			for row in taxi_rows(s):
				if row[0].has_point(p):
					return String(row[1])
		"photo":
			if Rect2(r.position.x + 16, r.position.y + 108, r.size.x - 32, r.size.y - 190).has_point(p):
				return "p:camera"
		"map", "msgs", "set":
			pass
	if r.has_point(p):
		return "noop"
	return "close"
