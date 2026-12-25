@tool
class_name RLResumeCheckpointRowAction
extends RLRunModelAction
## Resume on a checkpoint row: continues the run in its own scene, as the run's Resume and Train > Resume from
## checkpoint do. A run continues from its newest checkpoint, so the older ones say so instead; a long-term one starts a
## new run. Needs .NET: the training engine is C#.

const EditorLaunches := preload("res://addons/godot_rl/editor/common/editor_launches.gd")
const RLRunCheckpoint := preload("res://addons/godot_rl/editor/common/run_checkpoint.gd")
const CheckpointWords := preload("res://addons/godot_rl/editor/runs/checkpoint_words.gd")

const NOT_NEWEST := "A run continues from its newest checkpoint (update %d)."
const HINT := "Continue this run from update %d in a game window."


func title() -> String:
	return CheckpointWords.RESUME


func title_for(_context: RLEditorContext, row: RLModelRow) -> String:
	return CheckpointWords.action(row.checkpoint)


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
	if not why.is_empty():
		return why
	return CheckpointWords.what_it_does(row.checkpoint) if row.checkpoint.is_long_term else HINT % row.checkpoint.update


## Why the run cannot be resumed from `row` now (the run's Resume rules, then: not its newest checkpoint); empty when
## it can.
func refusal(context: RLEditorContext, row: RLModelRow) -> String:
	var why := RLResumeRunAction.refusal(context, row.entry)
	if not why.is_empty():
		return why
	var newest: RLRunCheckpoint = RLRunCheckpoint.rolling_of(row.run()).back()
	if not row.checkpoint.is_long_term and row.checkpoint.path != newest.path:
		return NOT_NEWEST % newest.update
	return ""


func activate(context: RLEditorContext, row: RLModelRow) -> void:
	EditorLaunches.resume(context, row.run().scene, row.checkpoint.launch_folder)
