@tool
class_name RLExportRunAction
extends RLRunAction
## "Export...": opens the Export dialog (RLExportDialog) on the run: one of its models, or the whole run, is saved as a
## file outside the project.


func title() -> String:
	return "Export…"


func order() -> int:
	return 20


func is_enabled(_context: RLEditorContext, run: RunFolder) -> bool:
	return not run.models().is_empty()


func tooltip(context: RLEditorContext, run: RunFolder) -> String:
	return "Save a model of the run, or the whole run, outside the project." if is_enabled(context, run) else "The run has saved no model yet."


func activate(context: RLEditorContext, run: RunFolder, _anchor: Node) -> void:
	RLExportDialog.open_for_run(context, run)
