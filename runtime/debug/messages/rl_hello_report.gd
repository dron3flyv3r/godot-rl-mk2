@tool
class_name RLHelloReport
extends RLDebugReport
## The game's first message once its link is up: the process, its main scene, and the launch that started it
## (launched is false for a game played from the editor).

var pid := 0
var scene := ""
var launched := false
## The id of the launch's mode (RLLaunchMode.id()) when launched.
var mode := &""
var has_academy := false


func id() -> StringName:
	return &"hello"


func collect(link: RLGameLink) -> bool:
	pid = OS.get_process_id()
	var main := link.get_tree().current_scene
	scene = main.scene_file_path if main != null else ""
	launched = link.launch != null
	mode = link.launch.mode.id() if launched else &""
	has_academy = link.academy() != null
	return true
