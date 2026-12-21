@tool
@abstract
class_name RLRunModelAction
extends RLAction
## A button on a row of the Models card of a run's Overview tab (Use… on a model, Resume on a checkpoint; Analyze
## later). Every row has an ActionBar of every action found, by order(); an action shows on the rows it is_shown() for.
## A new action is one new class_name file. An action that changes what is on disk emits files_changed(), and every
## page reads again.

const ModelRow := preload("res://addons/godot_rl/editor/runs/model_row.gd")


## True when the action belongs on `row` (a model file, a checkpoint, or both).
func is_shown(_context: RLEditorContext, _row: ModelRow) -> bool:
	return true


func title_for(_context: RLEditorContext, _row: ModelRow) -> String:
	return title()


func icon_for(_context: RLEditorContext, _row: ModelRow) -> StringName:
	return icon_name()


func is_enabled(_context: RLEditorContext, _row: ModelRow) -> bool:
	return true


func tooltip(_context: RLEditorContext, _row: ModelRow) -> String:
	return ""


@abstract func activate(context: RLEditorContext, row: ModelRow) -> void
