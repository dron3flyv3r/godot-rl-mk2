@tool
extends RefCounted
## Launches with a model that need not be the one the scene's behaviors name: play it, or record what its agents see. The one place in the
## editor that knows how a launch request says so and what a recording game reports. Preloaded, no class_name.

const EditorLaunches := preload("res://addons/godot_rl/editor/common/editor_launches.gd")

## Below a runs folder.
const RECORDINGS_FOLDER := RLRecordMode.FOLDER


## Plays `scene` in a game window, `model` (a file) for every agent it fits.
static func play(context: RLEditorContext, scene: String, model: String) -> bool:
	var request := RLLaunchRequest.play(scene)
	request.model = model
	return EditorLaunches.start(context, request, false)


## The launch that records `steps` steps of the agents of `scene` that `model` plays into a new file below `runs_folder`. `behavior`: only
## the agents with this behavior; empty: all.
static func recording(scene: String, model: String, behavior: String, steps: int, runs_folder: String, is_slow: bool) -> RLLaunchRequest:
	var options := RLRecordOptions.new()
	options.steps = steps
	options.file = RLRecordMode.new_file(runs_folder, scene)
	options.behavior = behavior
	options.real_time = is_slow
	var request := RLLaunchRequest.record(scene, options)
	request.model = model
	return request


## The file a launch of recording() writes.
static func file_of(request: RLLaunchRequest) -> String:
	return (request.options as RLRecordOptions).file
