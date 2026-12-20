@tool
class_name RLResumeRunAction
extends RLRunAction
## Continues a run from its newest checkpoint in its own scene, as Train > Resume does for the latest run of the scene
## being trained. Shown for a run that does not train (Pause and Stop take its place then). Needs .NET: the training
## engine is C#.

const EditorLaunches := preload("res://addons/godot_rl/editor/common/editor_launches.gd")


func title() -> String:
	return "Resume"


func order() -> int:
	return 30


func is_available(_context: RLEditorContext) -> bool:
	return EditorLaunches.is_available()


func is_shown(_context: RLEditorContext, entry: RunEntry) -> bool:
	return not entry.is_live()


func is_enabled(context: RLEditorContext, entry: RunEntry) -> bool:
	return refusal(context, entry).is_empty()


func tooltip(context: RLEditorContext, entry: RunEntry) -> String:
	var why := refusal(context, entry)
	return why if not why.is_empty() else "Continue this run from its newest checkpoint."


## Why the run cannot be resumed now; empty when it can.
func refusal(context: RLEditorContext, entry: RunEntry) -> String:
	return refusal_of(context, entry.run, entry.is_live())


## Why `run` cannot be resumed now (`training`: it still trains); empty when it can.
static func refusal_of(context: RLEditorContext, run: RunFolder, training: bool) -> String:
	if training:
		return "The run is still training."
	if context.hub.is_busy():
		return "A game is already running; stop it first."
	if run.scene.is_empty():
		return "The run does not say which scene it trained."
	if run.checkpoints().is_empty():
		return "The run wrote no checkpoint to continue from."
	return ""


func activate(context: RLEditorContext, entry: RunEntry, _anchor: Node) -> void:
	EditorLaunches.resume(context, entry.run.scene, entry.run.run_path())
