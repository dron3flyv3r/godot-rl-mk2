@tool
class_name RLPlayModelAction
extends RLModelAction
## "Play in current scene": runs the edited scene in a game window with the chosen model, also when its behaviors name another one
## or none (a model a run kept, to look at it before using it). Disabled, saying why in its tooltip, without an open scene, when
## the scene has no agent of the model's behavior, while a game runs, and without the .NET editor.

const EditorLaunches := preload("res://addons/godot_rl/editor/common/editor_launches.gd")
const ModelLaunches := preload("res://addons/godot_rl/editor/common/model_launches.gd")
const ModelUsers := preload("res://addons/godot_rl/editor/common/model_users.gd")

const NEEDS_SCENE := "Open a scene to play it."
const NEEDS_BEHAVIOR := "The current scene has no agent this model was trained for."
const WHILE_BUSY := "A run is in progress."
const NEEDS_LAUNCHER := "Playing a scene from here needs the .NET editor."
const HINT := "Play the current scene in a game window. Your scene and behaviors stay as they are."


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
	var scene := context.edited_scene_path()
	if scene.is_empty():
		return NEEDS_SCENE
	if not _is_used(details, scene) and not details.has_its_behavior(scene, context.project_root):
		return NEEDS_BEHAVIOR
	if context.hub.is_busy():
		return WHILE_BUSY
	return ""


## A scene that uses the model already runs as it is, so agents with other models keep theirs.
func activate(context: RLEditorContext, details: RLModelDetails) -> void:
	var scene := context.edited_scene_path()
	if _is_used(details, scene):
		EditorLaunches.preview(context, scene)
	else:
		ModelLaunches.play(context, scene, ProjectSettings.globalize_path(details.entry.path))


func _is_used(details: RLModelDetails, scene: String) -> bool:
	return ModelUsers.scene_plays(details.entry.path, scene, details.dependencies)
