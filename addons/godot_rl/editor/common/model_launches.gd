@tool
extends RefCounted
## Launches with a model that need not be the one the scene's behaviors name: play it, or record what its agents see. The one place that
## knows how a launch request says so and what a recording game reports. Preloaded, no class_name.

const EditorLaunches := preload("res://addons/godot_rl/editor/common/editor_launches.gd")
const LaunchModes := preload("res://addons/godot_rl/runtime/launch/launch_modes.gd")

const RECORD_MODE := &"record"
const PROGRESS_REPORT := &"recording_progress"


## What a recording game did so far.
class RLRecorded:
	var steps := 0
	var episodes := 0


## Plays `scene` in a game window, `model` (a file) for every agent it fits.
static func play(context: RLEditorContext, scene: String, model: String) -> bool:
	var request := RLLaunchRequest.play(scene)
	_give_model(request, model)
	return EditorLaunches.start(context, request, false)


## The launch that records `steps` steps of the agents of `scene` that `model` plays into `file` (absolute paths). `behavior`: only the
## agents with this behavior; empty: all.
static func recording(scene: String, model: String, behavior: String, steps: int, file: String, is_slow: bool) -> RLLaunchRequest:
	var request := RLLaunchRequest.play(scene)
	request.mode = LaunchModes.create(RECORD_MODE)
	_give_model(request, model)
	var options: RefCounted = request.get(&"options")
	options.set(&"steps", steps)
	options.set(&"file", file)
	options.set(&"real_time", is_slow)
	options.set(&"behavior", behavior)
	return request


## What `message` says about the recording; null for another message.
static func recorded_in(message: RLDebugMessage) -> RLRecorded:
	if message.id() != PROGRESS_REPORT:
		return null
	var recorded := RLRecorded.new()
	recorded.steps = message.get(&"steps")
	recorded.episodes = message.get(&"episodes")
	return recorded


static func _give_model(request: RLLaunchRequest, model: String) -> void:
	request.set(&"model", model)
