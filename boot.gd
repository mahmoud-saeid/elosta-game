extends Node
# Boot autoload. Listed first in project.godot so it runs before any scene.
# It writes a stage trail to user://boot.log and draws that trail itself, so a stage
# is readable on screen even if the main scene never instantiates.

var prev := ""
var cur := "autoload"
var t0 := 0
var bar: Control = null
var frames := 0
var secs := 0.0
var path_txt := ""
var last_line := ""


class Bar extends Control:
	var b: Node = null

	func _draw() -> void:
		if b == null:
			return
		var s := get_viewport_rect().size
		draw_rect(Rect2(0, 0, s.x, 200), Color(0.10, 0.02, 0.02, 0.94), true)
		var f := ThemeDB.fallback_font
		draw_string(f, Vector2(16, 34), "STAGE: " + str(b.cur), HORIZONTAL_ALIGNMENT_LEFT, s.x - 32, 30, Color(1, 1, 1))
		draw_string(f, Vector2(16, 110), "FRAMES " + str(b.frames), HORIZONTAL_ALIGNMENT_LEFT, s.x - 32, 64, Color(0.4, 1.0, 0.4))
		draw_string(f, Vector2(s.x * 0.5, 110), "SECONDS " + str(snappedf(b.secs, 0.1)), HORIZONTAL_ALIGNMENT_LEFT, s.x * 0.5 - 16, 64, Color(1.0, 0.9, 0.3))
		draw_string(f, Vector2(16, 148), "user:// = " + str(b.path_txt), HORIZONTAL_ALIGNMENT_LEFT, s.x - 32, 16, Color(0.8, 0.85, 1.0))
		draw_string(f, Vector2(16, 172), "previous: " + (str(b.prev) if str(b.prev) != "" else "-"), HORIZONTAL_ALIGNMENT_LEFT, s.x - 32, 16, Color(1, 0.85, 0.6))
		draw_string(f, Vector2(16, 194), "log line: " + str(b.last_line), HORIZONTAL_ALIGNMENT_LEFT, s.x - 32, 14, Color(0.75, 0.75, 0.75))


func _ready() -> void:
	t0 = Time.get_ticks_msec()
	path_txt = ProjectSettings.globalize_path("user://")
	_read_prev()
	stage("autoload")
	var layer := CanvasLayer.new()
	layer.layer = 128
	add_child(layer)
	bar = Bar.new()
	bar.b = self
	layer.add_child(bar)
	bar.set_anchors_preset(Control.PRESET_FULL_RECT)
	bar.mouse_filter = Control.MOUSE_FILTER_IGNORE


func _process(_d: float) -> void:
	frames += 1
	secs = (Time.get_ticks_msec() - t0) / 1000.0
	if bar == null:
		return
	bar.visible = true
	bar.queue_redraw()


func _read_prev() -> void:
	prev = ""
	if not FileAccess.file_exists("user://boot.log"):
		return
	var f := FileAccess.open("user://boot.log", FileAccess.READ)
	if f == null:
		return
	var txt := f.get_as_text()
	f.close()
	var lines := txt.split("\n", false)
	if lines.size() == 0:
		return
	var last: String = lines[lines.size() - 1]
	if last.find("ready-done") < 0:
		prev = last


func stage(stage_name: String) -> void:
	# appended, flushed and closed on every line, so an OS kill still leaves the trail
	cur = stage_name
	var f := FileAccess.open("user://boot.log", FileAccess.READ_WRITE)
	if f == null:
		f = FileAccess.open("user://boot.log", FileAccess.WRITE)
	if f == null:
		return
	if f.get_length() > 8000:
		f.close()
		f = FileAccess.open("user://boot.log", FileAccess.WRITE)
		if f == null:
			return
	f.seek_end()
	last_line = "stage=%s t=%d" % [stage_name, Time.get_ticks_msec()]
	f.store_line(last_line)
	f.flush()
	f.close()
