@tool
class_name RLResumeCheckpointRowAction
extends RLRunModelAction
## Resume on a checkpoint row: continues the run in its own scene, as the run's Resume and Train > Resume from
## checkpoint do. A run continues from its newest checkpoint, so the older ones say so instead. Needs .NET: the
## training engine is C#.

const EditorLaunches := preload("res://addons/godot_rl/editor/common/editor_launches.gd")
const RLRunFolder := preload("res://addons/godot_rl/editor/common/run_folder.gd")

const NOT_NEWEST := "A run continues from its newest checkpoint (update %d)."
const HINT := "Continue this run from update %d in a game window."


func title() -> String:
	return "Resume"


func order() -> int:
	return 20


func is_available(_context: RLEditorContext) -> bool:
	return EditorLaunches.is_available()


func is_shown(_context: RLEditorContext, row: RLModelRow) -> bool:
	return row.is_checkpoint()


func is_enabled(context: RLEditorContext, row: RLModelRow) -> bool:
	return refusal(context, row).is_empty()


func tooltip(context: RLEditorContext, row: RLModelRow) -> String:
	var why := refusal(context, row)
	return why if not why.is_empty() else HINT % row.update


## Why the run cannot be resumed from `row` now (the run's Resume rules, then: not its newest checkpoint); empty when
## it can.
func refusal(context: RLEditorContext, row: RLModelRow) -> String:
	var why := RLResumeRunAction.refusal(context, row.entry)
	if not why.is_empty():
		return why
	var newest := row.run().newest_checkpoint()
	if row.checkpoint != newest:
		return NOT_NEWEST % int(RLRunFolder.number_between(newest.get_file(), RLRunFolder.CHECKPOINT_PREFIX, RLRunFolder.CHECKPOINT_EXTENSION))
	return ""


func activate(context: RLEditorContext, row: RLModelRow) -> void:
	EditorLaunches.resume(context, row.run().scene, row.run().run_path())
