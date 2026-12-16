@tool
class_name RLExportRunAction
extends RLRunAction
## "Export...": opens the dialog that copies one of the run's models into the project and can save the whole run as an
## archive.

const RunExportDialog := preload("res://addons/godot_rl/editor/runs/export/run_export_dialog.gd")

## The project whose behavior resources "use it for the behavior" can set.
var project_root := "res://"


func title() -> String:
	return "Export…"


func order() -> int:
	return 10


func is_enabled(_context: RLEditorContext, run: RunFolder) -> bool:
	return not run.models().is_empty()


func tooltip(context: RLEditorContext, run: RunFolder) -> String:
	return "Put one of the run's models in the project." if is_enabled(context, run) else "The run has saved no model yet."


func activate(context: RLEditorContext, run: RunFolder, anchor: Node) -> void:
	open_dialog(context, run, anchor, false)


## Makes and shows the export dialog, with "use it for the behavior" ticked or not.
func open_dialog(context: RLEditorContext, run: RunFolder, anchor: Node, use_it: bool) -> RunExportDialog:
	var dialog := RunExportDialog.new(context, run, use_it, project_root)
	anchor.add_child(dialog)
	dialog.fit_to_theme()
	dialog.popup_centered(Vector2i(dialog.get_contents_minimum_size()))
	return dialog
