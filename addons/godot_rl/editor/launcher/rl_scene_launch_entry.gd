@tool
@abstract
class_name RLSceneLaunchEntry
extends RLLauncherEntry
## A Train menu entry that starts a game for the scene to train (through EditorLaunches). The entry is listed only in an
## editor with .NET (the Academy trains in C#) and can run when a scene is named and nothing else runs.

const EditorLaunches := preload("res://addons/godot_rl/editor/common/editor_launches.gd")
const LaunchLabels := preload("res://addons/godot_rl/editor/launcher/launch_labels.gd")
const RLWorkersChoice := preload("res://addons/godot_rl/editor/launcher/workers_choice.gd")
const WorkersScene := preload("res://addons/godot_rl/editor/launcher/workers_scene.gd")

const BUSY := "A game is already running. Stop it first."
const NO_SCENE := "Open the scene to train, or pick one under Training scene."


func is_available(_context: RLEditorContext) -> bool:
	return EditorLaunches.is_available()


func disabled_reason(context: RLEditorContext) -> String:
	if context.hub.is_busy():
		return BUSY
	if context.scene_to_train().is_empty():
		return NO_SCENE
	return ""


## "this scene" while the open scene is the one to train, else the chosen scene's file name.
func scene_label(context: RLEditorContext) -> String:
	if context.training_scene.is_empty():
		return "this scene"
	return LaunchLabels.scene_name(context.training_scene)


## What the entry adds to its detail about the processes a launch uses: the Workers pick ("Auto workers", "4 workers") for a
## scene with an RLMultiProcess node, else empty.
func workers_detail(context: RLEditorContext) -> String:
	if not WorkersScene.has_node(context):
		return ""
	return RLWorkersChoice.of(context).detail(context.scene_to_train(), WorkersScene.node_to_train(context))
