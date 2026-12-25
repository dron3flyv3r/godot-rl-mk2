@tool
class_name RLExportWithoutDotnetAction
extends RLEditorAction
## Project > Tools > "GodotRL: Export without .NET…": exports a game that plays its models to any preset, also Web, from the
## .NET editor. In the standard editor Godot's own Export does it.

const ExportDialog := preload("res://addons/godot_rl/editor/export/export_dialog.gd")
const RLProgressDialog := preload("res://addons/godot_rl/editor/export/export_progress_dialog.gd")

## The export that runs or ended last, while its dialog is open.
var progress: RLProgressDialog


func title() -> String:
	return "Export without .NET…"


func is_available(_context: RLEditorContext) -> bool:
	return ClassDB.class_exists(&"CSharpScript")


## One export at a time: while one runs, its dialog comes forward instead.
func activate(context: RLEditorContext) -> void:
	if is_instance_valid(progress) and progress.visible:
		progress.grab_focus()
		return
	var dialog := ExportDialog.new(context)
	dialog.performed.connect(func(plan: RLPlan) -> void:
		progress = RLProgressDialog.new(context, plan.job, plan.report)
		progress.open())
	dialog.open()
