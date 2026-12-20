@tool
class_name RLUseModelRowAction
extends RLRunModelAction
## "Use…" on a model row of the Models card: opens the Use Model dialog with that model chosen. Checkpoints are not
## models to use, so they have no such button.

## The project whose behavior files the dialog offers.
var project_root := "res://"


func title() -> String:
	return "Use…"


func order() -> int:
	return 10


func applies_to(row: ModelRow) -> bool:
	return not row.is_checkpoint()


func tooltip(_context: RLEditorContext, _row: ModelRow) -> String:
	return "Put this model in the project and set it on a behavior."


func activate(context: RLEditorContext, row: ModelRow) -> void:
	var dialog := RLUseModelDialog.open_for_run(context, row.run, row.model, project_root)
	dialog.performed.connect(func(_plan: RefCounted) -> void: runs_changed.emit())
