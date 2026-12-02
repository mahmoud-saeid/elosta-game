extends Node
# Counter scene. Counts frames and seconds on screen for 15 s, then loads the real
# game by hand. It never touches main.tscn before that.

var t := 0.0
var done := false
var shot_done := false

func _ready() -> void:
	Boot.stage("counter")

func _process(d: float) -> void:
	if done:
		return
	t += d
	if OS.get_environment("SHOTCNT") != "" and t > 2.0 and not shot_done:
		shot_done = true
		get_viewport().get_texture().get_image().save_png("/tmp/counter_bar.png")
	if t > 15.0:
		done = true
		Boot.stage("counter-load-main")
		var err := get_tree().change_scene_to_file("res://main.tscn")
		Boot.stage("counter-call-%d" % err)
