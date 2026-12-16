@tool
extends RefCounted
## The launches the editor starts, for every view that starts one (the Train menu, the Runs page's Resume, the Models
## page's Play): each request is made by the RLLaunchRequest factories, given the runs folder the Runs page reads (so a
## run that is started shows up there) and started through the hub, in a game window or without one. Preloaded, no
## class_name.

const TrainingProcess := preload("res://addons/godot_rl/editor/common/training_process.gd")


## Whether this editor can start a launch: the launcher scene runs the Academy, which trains in C#.
static func is_available() -> bool:
	return ClassDB.class_exists(&"CSharpScript") and ResourceLoader.exists(TrainingProcess.LAUNCHER_SCENE)


## Trains `scene`: in a game window to watch it, or `headless` as fast as the machine allows.
static func train(context: RLEditorContext, scene: String, headless := false) -> bool:
	return start(context, RLLaunchRequest.train(scene), headless)


## Continues the run in `run_folder` (a run folder of the runs library) from its newest checkpoint, in a game window.
static func resume(context: RLEditorContext, scene: String, run_folder: String) -> bool:
	return start(context, RLLaunchRequest.resume(scene, run_folder), false)


## Plays `scene` with the models its behaviors name, in a game window; nothing is trained or written.
static func preview(context: RLEditorContext, scene: String) -> bool:
	return start(context, RLLaunchRequest.play(scene), false)


## Runs the scene check of `scene` without a window.
static func check(context: RLEditorContext, scene: String) -> bool:
	return start(context, RLLaunchRequest.preflight(scene), true)


## Starts `request` with the runs folder of the editor's run library; false when it could not start.
static func start(context: RLEditorContext, request: RLLaunchRequest, headless: bool) -> bool:
	request.runs_folder = ProjectSettings.globalize_path(context.runs.root)
	return context.hub.start(request, headless)
