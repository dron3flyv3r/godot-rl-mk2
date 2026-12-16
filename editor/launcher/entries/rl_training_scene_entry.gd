@tool
class_name RLTrainingSceneEntry
extends RLLauncherEntry
## Training scene: names the scene the Train entries train instead of the open one (a scene with an RLAcademy that is not
## the one being edited). Choosing the open scene goes back to training whatever is open.

const DialogHost := preload("res://addons/godot_rl/editor/launcher/dialog_host.gd")
const LaunchLabels := preload("res://addons/godot_rl/editor/launcher/launch_labels.gd")

const SCENE_FILES := "*.tscn, *.scn"
const SCENE_FILES_NAME := "Scenes"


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
	return ClassDB.class_exists(&"CSharpScript")


func activate(context: RLEditorContext) -> void:
	var dialog := FileDialog.new()
	dialog.title = "Training scene"
	dialog.access = FileDialog.ACCESS_RESOURCES
	dialog.file_mode = FileDialog.FILE_MODE_OPEN_FILE
	dialog.add_filter(SCENE_FILES, SCENE_FILES_NAME)
	dialog.min_size = Vector2i(640, 420)
	if not context.scene_to_train().is_empty():
		dialog.current_path = context.scene_to_train()
	dialog.file_selected.connect(func(path: String) -> void: choose(context, path))
	DialogHost.open(context, dialog)


## Trains `scene` from now on; the open scene itself means "whatever is open".
func choose(context: RLEditorContext, scene: String) -> void:
	context.training_scene = "" if scene == context.edited_scene_path() else scene
