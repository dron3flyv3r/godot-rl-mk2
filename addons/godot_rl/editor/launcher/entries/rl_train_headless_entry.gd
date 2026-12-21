@tool
class_name RLTrainHeadlessEntry
extends RLSceneLaunchEntry
## Train headless: trains the scene in a game process without a window, as fast as the machine allows.


func title() -> String:
	return "Train headless"


func order() -> int:
	return 1


func icon_name() -> StringName:
	return &"Time"


func detail(context: RLEditorContext) -> String:
	var workers := workers_detail(context)
	return "no window, fastest" if workers.is_empty() else "no window, fastest · %s" % workers


func activate(context: RLEditorContext) -> void:
	EditorLaunches.train(context, context.scene_to_train(), true)
