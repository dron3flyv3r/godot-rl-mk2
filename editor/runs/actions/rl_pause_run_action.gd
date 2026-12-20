@tool
class_name RLPauseRunAction
extends RLRunAction
## "Pause" / "Continue": pauses the game that trains the chosen run, or lets it go on. Shown while the run trains in the
## game the editor follows (a run trained elsewhere cannot be paused from here).

const TrainingGame := preload("res://addons/godot_rl/editor/runs/actions/training_game.gd")

const PAUSE := "Pause"
const CONTINUE := "Continue"


func title() -> String:
	return PAUSE


func order() -> int:
	return 40


func is_shown(context: RLEditorContext, run: RunFolder) -> bool:
	return run.is_live() and TrainingGame.trains(context, run)


func title_for(context: RLEditorContext, run: RunFolder) -> String:
	return CONTINUE if TrainingGame.is_paused(context, run) else PAUSE


func icon_for(context: RLEditorContext, run: RunFolder) -> StringName:
	return &"Play" if TrainingGame.is_paused(context, run) else &"Pause"


func tooltip(context: RLEditorContext, run: RunFolder) -> String:
	return "Let the training go on." if TrainingGame.is_paused(context, run) else "Pause the game that trains this run."


func activate(context: RLEditorContext, run: RunFolder, _anchor: Node) -> void:
	var command := RLPauseCommand.new()
	command.paused = not TrainingGame.is_paused(context, run)
	context.hub.send(command)
