@tool
class_name RLTrainingSceneEntry
extends RLLauncherEntry
## Training scene: names the scene the Train entries train instead of the open one, from the project's training scenes
## (each scene with an RLAcademy) or any scene file. Choosing the open scene goes back to training whatever is open.

const EditorLaunches := preload("res://addons/godot_rl/editor/common/editor_launches.gd")
const DialogHost := preload("res://addons/godot_rl/editor/launcher/dialog_host.gd")
const LaunchLabels := preload("res://addons/godot_rl/editor/launcher/launch_labels.gd")
const TrainingScenes := preload("res://addons/godot_rl/editor/common/training_scenes.gd")
const TrainingSceneDialog := preload("res://addons/godot_rl/editor/launcher/training_scene_dialog.gd")

## The project whose training scenes are offered.
var project_root := "res://"


func title() -> String:
	return "Training scene"


func group() -> int:
	return 2


func icon_name() -> StringName:
	return &"PackedScene"


func detail(context: RLEditorContext) -> String:
	if context.training_scene.is_empty():
		return "the open scene"
	return LaunchLabels.scene_name(context.training_scene)


func is_available(_context: RLEditorContext) -> bool:
	return EditorLaunches.is_available()


func activate(context: RLEditorContext) -> void:
	var dialog := TrainingSceneDialog.new()
	dialog.set_scenes(TrainingScenes.find(project_root), context.training_scene)
	dialog.chosen.connect(func(scene: String) -> void: choose(context, scene))
	DialogHost.open(context, dialog)


## Trains `scene` from now on; the open scene itself (or none) means "whatever is open".
func choose(context: RLEditorContext, scene: String) -> void:
	context.training_scene = "" if scene == context.edited_scene_path() else scene
