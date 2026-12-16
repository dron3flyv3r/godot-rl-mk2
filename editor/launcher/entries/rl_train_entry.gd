@tool
class_name RLTrainEntry
extends RLSceneLaunchEntry
## Train: trains the scene in a game process of its own with its window, to watch it.

const LaunchRequests := preload("res://addons/godot_rl/editor/launcher/launch_requests.gd")


func title() -> String:
	return "Train"


func icon_name() -> StringName:
	return &"Play"


func detail(context: RLEditorContext) -> String:
	return "%s · single process" % scene_label(context)


func activate(context: RLEditorContext) -> void:
	launch(context, LaunchRequests.train(context, context.scene_to_train()))
