@tool
class_name RLTrainEntry
extends RLSceneLaunchEntry
## Train: trains the scene in a game process of its own with its window, to watch it.


func title() -> String:
	return "Train"


func is_default() -> bool:
	return true


func icon_name() -> StringName:
	return &"Play"


func detail(context: RLEditorContext) -> String:
	var workers := workers_detail(context)
	return "%s · %s" % [scene_label(context), "single process" if workers.is_empty() else workers]


func activate(context: RLEditorContext) -> void:
	EditorLaunches.train(context, context.scene_to_train())
