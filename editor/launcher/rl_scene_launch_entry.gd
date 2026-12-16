@tool
@abstract
class_name RLSceneLaunchEntry
extends RLLauncherEntry
## A Train menu entry that starts a launch request for the scene to train in a game process of its own: launch() starts
## it, with the game's window or without (headless()). The entry is listed only in an editor with .NET (the Academy
## trains in C#) and can run when a scene is named and nothing else runs.

const LaunchLabels := preload("res://addons/godot_rl/editor/launcher/launch_labels.gd")


## True runs the game without a window (as fast as the machine allows); false shows its window.
func headless() -> bool:
	return false


func is_available(_context: RLEditorContext) -> bool:
	return ClassDB.class_exists(&"CSharpScript")


func is_enabled(context: RLEditorContext) -> bool:
	return not context.scene_to_train().is_empty() and not context.hub.is_busy()


## Starts `request` in a game process of its own; false when it could not start.
func launch(context: RLEditorContext, request: RLLaunchRequest) -> bool:
	return context.hub.start(request, headless())


## "this scene" while the open scene is the one to train, else the chosen scene's file name.
func scene_label(context: RLEditorContext) -> String:
	if context.training_scene.is_empty():
		return "this scene"
	return LaunchLabels.scene_name(context.training_scene)
