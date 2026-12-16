@tool
class_name RLExportRunAction
extends RLRunAction
## "Export...": opens the Export dialog (RLExportModelDialog) on the run: one of its models goes into the project, a
## behavior can play it, and the whole run can be saved as an archive.

## The project whose behavior files the dialog offers.
var project_root := "res://"


func title() -> String:
	return "Export…"


func order() -> int:
	return 10


func is_enabled(_context: RLEditorContext, run: RunFolder) -> bool:
	return not run.models().is_empty()


func tooltip(context: RLEditorContext, run: RunFolder) -> String:
	return "Put one of the run's models in the project." if is_enabled(context, run) else "The run has saved no model yet."


func activate(context: RLEditorContext, run: RunFolder, _anchor: Node) -> void:
	open_dialog(context, run)


## Opens the Export dialog on `run`; the page reads the runs again when the dialog exported.
func open_dialog(context: RLEditorContext, run: RunFolder) -> RLExportModelDialog:
	var dialog := RLExportModelDialog.open_for_run(context, run, null, project_root)
	dialog.exported.connect(func(_plan: RefCounted) -> void: runs_changed.emit())
	return dialog
