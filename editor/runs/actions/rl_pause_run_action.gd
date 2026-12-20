@tool
class_name RLPauseRunAction
extends RLRunAction
## "Pause" / "Continue": pauses the game that trains the chosen run, or lets it go on. Shown while the game the editor
## follows trains the run (RunEntry.is_trained_here(); a run trained elsewhere cannot be paused from here).

const PAUSE := "Pause"
const CONTINUE := "Continue"


func title() -> String:
	return PAUSE


func order() -> int:
	return 40


func is_shown(_context: RLEditorContext, entry: RunEntry) -> bool:
	return entry.is_trained_here()


func title_for(_context: RLEditorContext, entry: RunEntry) -> String:
	return CONTINUE if entry.is_paused() else PAUSE


func icon_for(_context: RLEditorContext, entry: RunEntry) -> StringName:
	return &"Play" if entry.is_paused() else &"Pause"


func tooltip(_context: RLEditorContext, entry: RunEntry) -> String:
	return "Let the training go on." if entry.is_paused() else "Pause the game that trains this run."


func activate(context: RLEditorContext, entry: RunEntry, _anchor: Node) -> void:
	var command := RLPauseCommand.new()
	command.paused = not entry.is_paused()
	context.hub.send(command)
