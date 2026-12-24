@tool
class_name RLUseModelForBehaviorAction
extends RLModelAction
## "Use for behavior…": opens the Use Model dialog on the chosen model: a model of a run is copied into the project, and
## a behavior of the project plays it.

const TOOLTIP := "Set this model on a behavior of the project (a model of a run is copied into the project first)."


func title() -> String:
	return "Use for behavior…"


func order() -> int:
	return 10


func tooltip(_context: RLEditorContext, _details: RLModelDetails) -> String:
	return TOOLTIP


func activate(context: RLEditorContext, details: RLModelDetails) -> void:
	var entry := details.entry
	var dialog: RLUseModelDialog
	if entry.is_in_project():
		dialog = RLUseModelDialog.open_for_project_model(context, entry.path, details.info.origin_behavior, context.project_root)
	else:
		dialog = RLUseModelDialog.open_for_run(context, entry.run, entry.run_model, context.project_root)
	dialog.performed.connect(func(_plan: RefCounted) -> void: files_changed.emit())
