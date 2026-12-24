@tool
class_name RLUseModelRowAction
extends RLRunModelAction
## "Use…" on a model row of the Models card: opens the Use Model dialog with that model chosen. Checkpoints are not
## models to use, so they have no such button.


func title() -> String:
	return "Use…"


func order() -> int:
	return 10


func is_shown(_context: RLEditorContext, row: RLModelRow) -> bool:
	return not row.is_checkpoint()


func tooltip(_context: RLEditorContext, _row: RLModelRow) -> String:
	return "Put this model in the project and set it on a behavior."


func activate(context: RLEditorContext, row: RLModelRow) -> void:
	var dialog := RLUseModelDialog.open_for_run(context, row.run(), row.model, context.project_root)
	dialog.performed.connect(func(_plan: RefCounted) -> void: files_changed.emit())
