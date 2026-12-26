@tool
class_name RLFolderOptionField
extends RLToolOptionField
## A folder on disk: its path, and Browse…. A folder inside the project is kept relative to it, so it fits every computer.

const RLTextEntry := preload("res://addons/godot_rl/editor/tools/options/text_entry.gd")

const BROWSE := "Browse…"
const DIALOG_TITLE := "Choose a folder"
const PROJECT := "res://"

var entry: RLTextEntry
var browse: Button
var dialog: FileDialog


func control_name() -> StringName:
	return &"folder"


func build(option: RLToolOption) -> Control:
	var row := HBoxContainer.new()
	entry = RLTextEntry.new(option.is_optional, option.help)
	entry.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	entry.edited.connect(edited.emit)
	row.add_child(entry)
	browse = Button.new()
	browse.text = BROWSE
	browse.pressed.connect(_open_dialog)
	row.add_child(browse)
	dialog = FileDialog.new()
	dialog.title = DIALOG_TITLE
	dialog.access = FileDialog.ACCESS_FILESYSTEM
	dialog.file_mode = FileDialog.FILE_MODE_OPEN_DIR
	dialog.use_native_dialog = true
	dialog.dir_selected.connect(_on_chosen)
	row.add_child(dialog)
	return row


func show(option: RLToolOption) -> void:
	entry.show_value(option.value)


func is_editing() -> bool:
	return entry.is_being_typed()


func set_enabled(enabled: bool) -> void:
	entry.editable = enabled
	browse.disabled = not enabled


## The dialog starts at the folder, or at the nearest one above it that is there.
func _open_dialog() -> void:
	var folder := ProjectSettings.globalize_path(PROJECT).path_join(entry.text) if entry.text.is_relative_path() else entry.text
	while not DirAccess.dir_exists_absolute(folder) and folder != folder.get_base_dir():
		folder = folder.get_base_dir()
	dialog.current_dir = folder
	dialog.popup_centered_ratio(0.5)


func _on_chosen(folder: String) -> void:
	var local := ProjectSettings.localize_path(folder)
	var chosen := local.trim_prefix(PROJECT) if local.begins_with(PROJECT) and local != PROJECT else folder
	entry.show_value(chosen)
	edited.emit(chosen, RLEditQueue.RLPace.NOW)
