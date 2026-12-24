@tool
class_name RLUseModelAction
extends RLRunAction
## "Use Model...": opens the Use Model dialog (RLUseModelDialog) on the run: the chosen model goes into the project and a
## behavior plays it.


func title() -> String:
	return "Use Model…"


func order() -> int:
	return 10


func is_enabled(_context: RLEditorContext, entry: RLRunEntry) -> bool:
	return not entry.run.models().is_empty()


func tooltip(context: RLEditorContext, entry: RLRunEntry) -> String:
	return "Put a model in the project and set it on a behavior." if is_enabled(context, entry) else "The run has saved no model yet."


func activate(context: RLEditorContext, entry: RLRunEntry) -> void:
	var dialog := RLUseModelDialog.open_for_run(context, entry.run, null, context.project_root)
	dialog.performed.connect(func(_plan: RefCounted) -> void: files_changed.emit())
