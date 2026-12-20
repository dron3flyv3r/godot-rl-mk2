@tool
@abstract
class_name RLRunModelAction
extends RLEditorView
## A button on a row of the Models card of a run's Overview tab (Use… on a model, Resume on a checkpoint; Analyze
## later). The card shows every action that applies to a row, by order(). A new action is one new class_name file.
## An action that changes what is on disk emits runs_changed() so the page reads the runs again.

const ModelRow := preload("res://addons/godot_rl/editor/runs/model_row.gd")

@warning_ignore("unused_signal")
signal runs_changed()


## True when the action belongs on `row` (a model file, a checkpoint, or both).
@abstract func applies_to(row: ModelRow) -> bool


## Whether it can run on `row` now; a disabled button shows tooltip() as the reason.
func is_enabled(_context: RLEditorContext, _row: ModelRow) -> bool:
	return true


func tooltip(_context: RLEditorContext, _row: ModelRow) -> String:
	return ""


@abstract func activate(context: RLEditorContext, row: ModelRow) -> void
