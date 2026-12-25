@tool
class_name RLTrainHeadlessEntry
extends RLSceneLaunchEntry
## Train headless: trains the scene in a game process without a window, as fast as the machine allows. A scene
## with a camera sensor cannot: nothing is drawn without a window.

const NEEDS_WINDOW := "A camera sensor sees nothing without a window. Use Train."


func title() -> String:
	return "Train headless"


func order() -> int:
	return 1


func icon_name() -> StringName:
	return &"Time"


func detail(context: RLEditorContext) -> String:
	var workers := workers_detail(context)
	return "no window, fastest" if workers.is_empty() else "no window, fastest · %s" % workers


func disabled_reason(context: RLEditorContext) -> String:
	var reason := super.disabled_reason(context)
	if reason.is_empty() and EditorLaunches.needs_window(context, context.scene_to_train()):
		return NEEDS_WINDOW
	return reason


func activate(context: RLEditorContext) -> void:
	EditorLaunches.train(context, context.scene_to_train(), true)
