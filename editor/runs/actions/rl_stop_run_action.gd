@tool
class_name RLStopRunAction
extends RLRunAction
## "Stop": stops the game that trains the chosen run; the run keeps what it wrote and can be resumed. Shown while the run
## trains; enabled when the game the editor follows trains it (a run trained elsewhere is stopped where it runs).

const TrainingGame := preload("res://addons/godot_rl/editor/runs/actions/training_game.gd")


func title() -> String:
	return "Stop"


func order() -> int:
	return 50


func icon_name() -> StringName:
	return &"Stop"


func is_shown(_context: RLEditorContext, run: RunFolder) -> bool:
	return run.is_live()


func is_enabled(context: RLEditorContext, run: RunFolder) -> bool:
	return TrainingGame.trains(context, run)


func tooltip(context: RLEditorContext, run: RunFolder) -> String:
	return "Stop the training; the run can be resumed." if is_enabled(context, run) \
			else "The run trains outside this editor: stop it where it runs."


func activate(context: RLEditorContext, _run: RunFolder, _anchor: Node) -> void:
	context.hub.stop()
