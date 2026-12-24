@tool
@abstract
class_name RLRunAction
extends RLAction
## Something a user can do with the run chosen on the Runs page: Use Model, Export, Resume, Pause, Stop, Delete. The run
## header shows each in its ActionBar (a button, or the "⋯" menu when in_menu()), while it is_shown() for the run,
## ordered by order(); a new action is one new class_name file. An action gets the run as the page tracks it (a
## RunEntry: its folder, whether it trains and where). An action that changes what is on disk emits files_changed(), and
## every page reads again.

const RLRunEntry := preload("res://addons/godot_rl/editor/runs/run_entry.gd")
const RLRunFolder := preload("res://addons/godot_rl/editor/common/run_folder.gd")


func is_shown(_context: RLEditorContext, _entry: RLRunEntry) -> bool:
	return true


func title_for(_context: RLEditorContext, _entry: RLRunEntry) -> String:
	return title()


func icon_for(_context: RLEditorContext, _entry: RLRunEntry) -> StringName:
	return icon_name()


func is_enabled(_context: RLEditorContext, _entry: RLRunEntry) -> bool:
	return true


func tooltip(_context: RLEditorContext, _entry: RLRunEntry) -> String:
	return ""


@abstract func activate(context: RLEditorContext, entry: RLRunEntry) -> void
