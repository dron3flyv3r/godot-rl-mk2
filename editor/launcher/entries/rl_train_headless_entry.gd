@tool
class_name RLTrainHeadlessEntry
extends RLSceneLaunchEntry
## Train headless: trains the scene in a game process without a window, as fast as the machine allows.

const LaunchRequests := preload("res://addons/godot_rl/editor/launcher/launch_requests.gd")


func title() -> String:
	return "Train headless"


func order() -> int:
	return 1


func icon_name() -> StringName:
	return &"Time"


func detail(_context: RLEditorContext) -> String:
	return "no window, fastest"


func headless() -> bool:
	return true


func activate(context: RLEditorContext) -> void:
	launch(context, LaunchRequests.train(context, context.scene_to_train()))
