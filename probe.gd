extends Node
# Tiny probe scene: proves the engine loaded a scene and drew a frame before the
# game world is built, then starts the game by hand.

func _ready() -> void:
	Boot.stage("probe")
	await get_tree().process_frame
	await get_tree().process_frame
	Boot.stage("probe-ok")
	var err := get_tree().change_scene_to_file("res://main.tscn")
	if err != OK:
		Boot.stage("probe-main-failed-%d" % err)
