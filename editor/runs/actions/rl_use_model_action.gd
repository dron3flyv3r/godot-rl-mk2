@tool
class_name RLUseModelAction
extends RLRunAction
## "Use Model...": opens the Use Model dialog (RLUseModelDialog) on the run: the chosen model goes into the project and a
## behavior plays it.

## The project whose behavior files the dialog offers.
var project_root := "res://"


func title() -> String:
	return "Use Model…"


func order() -> int:
	return 10


func is_enabled(_context: RLEditorContext, run: RunFolder) -> bool:
	return not run.models().is_empty()


func tooltip(context: RLEditorContext, run: RunFolder) -> String:
	return "Put a model in the project and set it on a behavior." if is_enabled(context, run) else "The run has saved no model yet."


func activate(context: RLEditorContext, run: RunFolder, _anchor: Node) -> void:
	var dialog := RLUseModelDialog.open_for_run(context, run, null, project_root)
	dialog.performed.connect(func(_plan: RefCounted) -> void: runs_changed.emit())
