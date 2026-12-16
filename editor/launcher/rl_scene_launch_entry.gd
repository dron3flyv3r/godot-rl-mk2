@tool
@abstract
class_name RLSceneLaunchEntry
extends RLLauncherEntry
## A Train menu entry that starts a game for the scene to train (through EditorLaunches). The entry is listed only in an
## editor with .NET (the Academy trains in C#) and can run when a scene is named and nothing else runs.

const EditorLaunches := preload("res://addons/godot_rl/editor/common/editor_launches.gd")
const LaunchLabels := preload("res://addons/godot_rl/editor/launcher/launch_labels.gd")


func is_available(_context: RLEditorContext) -> bool:
	return EditorLaunches.is_available()


func is_enabled(context: RLEditorContext) -> bool:
	return not context.scene_to_train().is_empty() and not context.hub.is_busy()


## "this scene" while the open scene is the one to train, else the chosen scene's file name.
func scene_label(context: RLEditorContext) -> String:
	if context.training_scene.is_empty():
		return "this scene"
	return LaunchLabels.scene_name(context.training_scene)
