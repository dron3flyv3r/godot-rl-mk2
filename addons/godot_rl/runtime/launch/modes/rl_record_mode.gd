@tool
class_name RLRecordMode
extends RLLaunchMode
## Plays the scene and records what its agents saw and did, as input for the tools on the Tools page. Nothing trains, and
## the game ends when it has recorded enough steps.
##
## What to record is in the request's `options`, an RLRecordOptions.


# docs: internal
## Where recordings are, below a runs folder.
const FOLDER := "_recordings"
const EXTENSION := "rlrec"
const DEFAULT_RUNS_FOLDER := "user://runs"


## A request that records `scene`. Without `options` it records with the defaults of RLRecordOptions.
static func record(scene: String, options := RLRecordOptions.new()) -> RLLaunchRequest:
	var request := RLLaunchRequest.play(scene)
	request.mode = RLRecordMode.new()
	request.options = options
	return request


# docs: internal
## A new file for a recording of `scene`: `<runs folder>/_recordings/<scene>_<time>.rlrec`.
static func new_file(runs_folder: String, scene: String) -> String:
	var time := Time.get_datetime_string_from_system().replace("-", "").replace(":", "").replace("T", "_")
	return runs_folder.path_join(FOLDER).path_join("%s_%s.%s" % [scene.get_file().get_basename(), time, EXTENSION])


func id() -> StringName:
	return &"record"


func label() -> String:
	return "Recording"


func builds_sessions() -> bool:
	return false


func needs_academy() -> bool:
	return false


func new_options() -> RLLaunchOptions:
	return RLRecordOptions.new()


func prepare(scene_root: Node, request: RLLaunchRequest) -> void:
	var options: RLRecordOptions = request.options
	if options.file.is_empty():
		options.file = new_file(_runs_folder(scene_root, request), request.scene)
	scene_root.add_child(RLObservationRecorder.new(request), false, Node.INTERNAL_MODE_BACK)


## The request's, else that of the scene's Academy.
static func _runs_folder(scene_root: Node, request: RLLaunchRequest) -> String:
	if not request.runs_folder.is_empty():
		return request.runs_folder
	var academies := [scene_root] + scene_root.find_children("*", "Node", true, false)
	for node: Node in academies:
		if node is RLAcademy:
			return (node as RLAcademy).runs_folder
	return DEFAULT_RUNS_FOLDER
