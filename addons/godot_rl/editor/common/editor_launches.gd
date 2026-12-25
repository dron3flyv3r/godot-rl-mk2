@tool
extends RefCounted
## The launches the editor starts, for every view that starts one (the Train menu, the Runs page's Resume, the Models
## page's Play): each request is made by the RLLaunchRequest factories and started through the hub, in a game window or
## without one. A run is written where the scene's Academy says (its Runs Folder); the editor's run library follows it
## there from the run's status. Every open scene is saved first, as the editor's Play does (its Save Before Running
## setting), so a launch runs the scenes as they are edited. Preloaded, no class_name.

const RenderingSensors := preload("res://addons/godot_rl/runtime/sensors/rendering_sensors.gd")
const RLTrainingProcess := preload("res://addons/godot_rl/editor/common/training_process.gd")


## Whether this editor can start a launch: the launcher scene runs the Academy, which trains in C#.
static func is_available() -> bool:
	return ClassDB.class_exists(&"CSharpScript") and ResourceLoader.exists(RLTrainingProcess.LAUNCHER_SCENE)


## Trains `scene`: in a game window to watch it, or `headless` as fast as the machine allows.
static func train(context: RLEditorContext, scene: String, headless := false) -> bool:
	return start(context, RLLaunchRequest.train(scene), headless)


## Goes on from `run_folder` in a game window: a run folder of the runs library continues from its newest checkpoint, a
## long-term checkpoint's folder starts a new run.
static func resume(context: RLEditorContext, scene: String, run_folder: String) -> bool:
	return start(context, RLLaunchRequest.resume(scene, run_folder), false)


## Plays `scene` with the models its behaviors name, in a game window; nothing is trained or written.
static func preview(context: RLEditorContext, scene: String) -> bool:
	return start(context, RLLaunchRequest.play(scene), false)


## Runs the scene check of `scene`: without a window, unless a sensor of the scene reads drawn pixels.
static func check(context: RLEditorContext, scene: String) -> bool:
	return start(context, RLLaunchRequest.preflight(scene), not needs_window(context, scene))


## Whether the game of `scene` draws nothing its sensors could see when it runs headless (a camera sensor is in it). The
## edited scene is read as it is in the editor, any other from its file.
static func needs_window(context: RLEditorContext, scene: String) -> bool:
	var edited := context.edited_scene_root()
	if edited != null and scene == context.edited_scene_path():
		return RenderingSensors.are_below(edited)
	return RenderingSensors.are_in_file(scene)


## Starts `request`, with the Train menu's Workers pick for a training launch (WorkersChoice, this launch only); false
## when it could not start.
static func start(context: RLEditorContext, request: RLLaunchRequest, headless: bool) -> bool:
	context.save_before_running()
	var picked := context.workers_choice.apply_to(request)
	var started := context.hub.start(request, headless)
	if started and picked:
		context.workers_choice.reset()
	return started
