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


## The launch that records the agents of `scene` that `model` plays, as `options` say, into a new file below `runs_folder`.
static func recording(scene: String, model: String, options: RLRecordOptions, runs_folder: String) -> RLLaunchRequest:
	options.file = RLRecordMode.new_file(runs_folder, scene)
	var request := RLLaunchRequest.record(scene, options)
	request.model = model
	return request


## The file a launch of recording() writes.
static func file_of(request: RLLaunchRequest) -> String:
	return (request.options as RLRecordOptions).file
