@tool
class_name RLStopRunAction
extends RLRunAction
## "Stop": stops the game that trains the chosen run; the run keeps what it wrote and can be resumed. Shown while the run
## trains; enabled when the game the editor follows trains it (RunEntry.is_trained_here(); a run trained elsewhere is
## stopped where it runs).


func title() -> String:
	return "Stop"


func order() -> int:
	return 50


func icon_name() -> StringName:
	return &"Stop"


func is_shown(_context: RLEditorContext, entry: RunEntry) -> bool:
	return entry.is_live()


func is_enabled(_context: RLEditorContext, entry: RunEntry) -> bool:
	return entry.is_trained_here()


func tooltip(context: RLEditorContext, entry: RunEntry) -> String:
	return "Stop the training; the run can be resumed." if is_enabled(context, entry) \
			else "The run trains outside this editor: stop it where it runs."


func activate(context: RLEditorContext, _entry: RunEntry, _anchor: Node) -> void:
	context.hub.stop()
