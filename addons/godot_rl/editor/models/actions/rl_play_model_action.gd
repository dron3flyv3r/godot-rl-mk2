@tool
class_name RLPlayModelAction
extends RLModelAction
## "Play in current scene": runs the edited scene in a game window when it plays the chosen model. Disabled, saying why
## in its tooltip, for a model that is not in the project, without an open scene, when the scene does not play it, while
## a game runs, and without the .NET editor.

const EditorLaunches := preload("res://addons/godot_rl/editor/common/editor_launches.gd")
const ModelUsers := preload("res://addons/godot_rl/editor/common/model_users.gd")

const NEEDS_PROJECT_MODEL := "Add the model to the project first (Use for behavior…)."
const NEEDS_SCENE := "Open a scene to play it."
const NEEDS_USE := "The current scene does not play this model. Use it for a behavior in the scene first."
const WHILE_BUSY := "A run is in progress."
const NEEDS_LAUNCHER := "Playing a scene from here needs the .NET editor."
const HINT := "Play the current scene in a game window."


func title() -> String:
	return "Play in current scene"


func order() -> int:
	return 20


func is_enabled(context: RLEditorContext, details: RLModelDetails) -> bool:
	return refusal(context, details).is_empty()


func tooltip(context: RLEditorContext, details: RLModelDetails) -> String:
	var why := refusal(context, details)
	return why if not why.is_empty() else HINT


## Why the model cannot be played now; empty when it can.
func refusal(context: RLEditorContext, details: RLModelDetails) -> String:
	if not EditorLaunches.is_available():
		return NEEDS_LAUNCHER
	if not details.entry.is_in_project():
		return NEEDS_PROJECT_MODEL
	var scene := context.edited_scene_path()
	if scene.is_empty():
		return NEEDS_SCENE
	if not ModelUsers.scene_plays(details.entry.path, scene, details.dependencies):
		return NEEDS_USE
	if context.hub.is_busy():
		return WHILE_BUSY
	return ""


func activate(context: RLEditorContext, _details: RLModelDetails) -> void:
	EditorLaunches.preview(context, context.edited_scene_path())
