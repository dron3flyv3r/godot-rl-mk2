@tool
class_name RLPreviewModelEntry
extends RLSceneLaunchEntry
## Preview model: plays the scene with the models its behaviors name, in a game window; nothing is trained or written.

const LaunchRequests := preload("res://addons/godot_rl/editor/launcher/launch_requests.gd")


func title() -> String:
	return "Preview model"


func group() -> int:
	return 1


func icon_name() -> StringName:
	return &"PlayScene"


func detail(_context: RLEditorContext) -> String:
	return "play a model in this scene"


func activate(context: RLEditorContext) -> void:
	launch(context, LaunchRequests.play(context, context.scene_to_train()))
