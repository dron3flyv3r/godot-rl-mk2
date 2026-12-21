@tool
extends ConfirmationDialog
## The list the Training scene entry shows: the project's training scenes (each scene with an RLAcademy), the open scene
## first as "the open scene"; confirming emits chosen(scene). "Other scene..." picks any scene file. Preloaded, no
## class_name.

const LaunchLabels := preload("res://addons/godot_rl/editor/launcher/launch_labels.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

const SCENE_FILES := "*.tscn, *.scn"
const SCENE_FILES_NAME := "Scenes"
const OPEN_SCENE := "The open scene"
const LIST_LINES := 10.0

signal chosen(scene: String)

var list := ItemList.new()
var other := Button.new()
var file_dialog := FileDialog.new()
var _scenes := PackedStringArray()


func _init() -> void:
	title = "Training scene"
	ok_button_text = "Train this scene"
	var column := VBoxContainer.new()
	add_child(column)
	list.size_flags_vertical = Control.SIZE_EXPAND_FILL
	list.item_activated.connect(func(_index: int) -> void: _confirm())
	column.add_child(list)
	other.text = "Other scene…"
	other.pressed.connect(_pick_file)
	column.add_child(other)
	file_dialog.title = "Training scene"
	file_dialog.access = FileDialog.ACCESS_RESOURCES
	file_dialog.file_mode = FileDialog.FILE_MODE_OPEN_FILE
	file_dialog.add_filter(SCENE_FILES, SCENE_FILES_NAME)
	file_dialog.file_selected.connect(func(path: String) -> void:
		chosen.emit(path)
		hide())
	add_child(file_dialog)
	confirmed.connect(_confirm)


## Lists "the open scene" (an empty scene: train whatever is open) and then `scenes`; `current` is selected.
func set_scenes(scenes: PackedStringArray, current: String) -> void:
	_scenes = PackedStringArray([""])
	_scenes.append_array(scenes)
	list.clear()
	for scene in _scenes:
		var index := list.add_item(OPEN_SCENE if scene.is_empty() else LaunchLabels.scene_name(scene))
		list.set_item_tooltip(index, scene)
	var at := _scenes.find(current)
	list.select(at if at >= 0 else 0)
	file_dialog.current_path = current


## The scenes offered after "the open scene".
func offered() -> PackedStringArray:
	return _scenes.slice(1)


func select_scene(scene: String) -> void:
	var at := _scenes.find(scene)
	if at >= 0:
		list.select(at)


func _confirm() -> void:
	var picked := list.get_selected_items()
	if not picked.is_empty():
		chosen.emit(_scenes[picked[0]])
		hide()


func _pick_file() -> void:
	file_dialog.popup_centered_ratio(0.5)


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED:
		list.custom_minimum_size.y = RLTheme.line_height(list, LIST_LINES)
