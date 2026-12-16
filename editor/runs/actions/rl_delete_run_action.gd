@tool
class_name RLDeleteRunAction
extends RLRunAction
## "Delete run...": removes a run's behavior folder (its models, checkpoints and metrics) after the user confirms, and
## its run folder too when no other behavior of it is left. A run that is still training cannot be deleted.

const ConfirmDialog := preload("res://addons/godot_rl/editor/runs/confirm_dialog.gd")
const RunEntry := preload("res://addons/godot_rl/editor/runs/run_entry.gd")


func title() -> String:
	return "Delete run…"


func order() -> int:
	return 90


func in_menu() -> bool:
	return true


func is_enabled(_context: RLEditorContext, run: RunFolder) -> bool:
	return not (run.is_running() and run.seconds_since_update() < RunEntry.LIVE_SILENCE_SECONDS)


func tooltip(context: RLEditorContext, run: RunFolder) -> String:
	return "Remove the run's files from disk." if is_enabled(context, run) else "The run is still training."


func activate(_context: RLEditorContext, run: RunFolder, anchor: Node) -> void:
	ConfirmDialog.ask(anchor, "Delete run",
			"Delete run \"%s\" (%s) from disk? Its models, checkpoints and metrics are removed for good." % [run.run_name, run.behavior],
			"Delete", func() -> void:
				delete(run)
				runs_changed.emit())


## Removes the behavior folder, then the run folder when no other behavior's run is left in it.
func delete(run: RunFolder) -> void:
	_remove_tree(run.path)
	var run_folder := run.run_path()
	for sub in DirAccess.get_directories_at(run_folder):
		if FileAccess.file_exists(run_folder.path_join(sub).path_join(RunFolder.RUN_JSON)):
			return
	_remove_tree(run_folder)


static func _remove_tree(folder: String) -> void:
	for file in DirAccess.get_files_at(folder):
		DirAccess.remove_absolute(folder.path_join(file))
	for sub in DirAccess.get_directories_at(folder):
		_remove_tree(folder.path_join(sub))
	DirAccess.remove_absolute(folder)
