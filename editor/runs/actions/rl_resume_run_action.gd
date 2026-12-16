@tool
class_name RLResumeRunAction
extends RLRunAction
## Continues a run from its newest checkpoint in a headless process of its own (what Train > Resume does for the latest
## run of a scene, for any run). Needs .NET: the training engine is C#.

const TrainingProcess := preload("res://addons/godot_rl/editor/common/training_process.gd")
const RunEntry := preload("res://addons/godot_rl/editor/runs/run_entry.gd")


func title() -> String:
	return "Resume"


func order() -> int:
	return 30


func is_available(_context: RLEditorContext) -> bool:
	return ClassDB.class_exists(&"CSharpScript") and ResourceLoader.exists(TrainingProcess.LAUNCHER_SCENE)


func is_enabled(context: RLEditorContext, run: RunFolder) -> bool:
	return refusal(context, run).is_empty()


func tooltip(context: RLEditorContext, run: RunFolder) -> String:
	var why := refusal(context, run)
	return why if not why.is_empty() else "Continue this run from its newest checkpoint."


## Why the run cannot be resumed now; empty when it can.
func refusal(context: RLEditorContext, run: RunFolder) -> String:
	if run.is_running() and run.seconds_since_update() < RunEntry.LIVE_SILENCE_SECONDS:
		return "The run is still training."
	if context.hub.is_busy():
		return "A game is already running; stop it first."
	if run.scene.is_empty():
		return "The run does not say which scene it trained."
	if run.checkpoints().is_empty():
		return "The run wrote no checkpoint to continue from."
	return ""


func activate(context: RLEditorContext, run: RunFolder, _anchor: Node) -> void:
	context.hub.start(RLLaunchRequest.resume(run.scene, run.run_path()))
