@tool
class_name RLCheckSceneEntry
extends RLSceneLaunchEntry
## Check scene: runs the scene's preflight, a few hundred ticks of random actions, and shows what it found.


func title() -> String:
	return "Check scene"


func group() -> int:
	return 1


func order() -> int:
	return 1


func icon_name() -> StringName:
	return &"StatusSuccess"


func detail(_context: RLEditorContext) -> String:
	return "preflight only, no training"


func activate(context: RLEditorContext) -> void:
	EditorLaunches.check(context, context.scene_to_train())
