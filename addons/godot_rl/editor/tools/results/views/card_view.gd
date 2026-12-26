@tool
extends "res://addons/godot_rl/editor/tools/results/container_view.gd"
## A titled panel around one result. Its menu copies the data and saves a picture of the whole card.

const CardResult := preload("res://addons/godot_rl/editor/tools/results/card_result.gd")
const CardPicture := preload("res://addons/godot_rl/editor/tools/results/card_picture.gd")
const RLMoreMenu := preload("res://addons/godot_rl/editor/ui/more_menu.gd")
const RLSectionHeader := preload("res://addons/godot_rl/editor/ui/section_header.gd")

enum RLItem { COPY_CSV, SAVE_PNG }

const LABELS := {RLItem.COPY_CSV: "Copy data as CSV", RLItem.SAVE_PNG: "Save as PNG…"}
const UNTITLED := "card"
const PNG := "png"
const PNG_FILTER := "*.png ; PNG image"
const NOT_SAVED := "The picture could not be saved to %s (%s)."

## The data was put on the clipboard.
signal copied(text: String)
## The picture was written.
signal saved(path: String)

var header := RLSectionHeader.new()
var menu := RLMoreMenu.new()

var _file_dialog: FileDialog
var _problem_dialog: AcceptDialog


func _init() -> void:
	header.trim_title()
	add_child(header)
	menu.flat = true
	for item: RLItem in LABELS:
		menu.get_popup().add_item(LABELS[item], item)
	menu.about_to_popup.connect(func() -> void: menu.get_popup().set_item_disabled(menu.get_popup().get_item_index(RLItem.COPY_CSV), csv().is_empty()))
	menu.get_popup().id_pressed.connect(_on_item_pressed)
	header.add_tool(menu)
	box = VBoxContainer.new()
	box.size_flags_vertical = Control.SIZE_EXPAND_FILL
	add_child(box)


func _show_tree() -> void:
	header.title = tree[CardResult.RLKeys.TITLE]
	header.hint = tree[CardResult.RLKeys.HINT]
	show_views([tree[CardResult.RLKeys.BODY]])
	fill_height(any_fills_height())


func save_picture(path: String) -> void:
	var picture := await CardPicture.new().take(self)
	var target := path if path.get_extension().to_lower() == PNG else "%s.%s" % [path, PNG]
	var error := _write(picture, target) if picture != null else ERR_CANT_CREATE
	if error == OK:
		saved.emit(target)
	else:
		_say_not_saved(target, error)


static func _write(picture: Image, path: String) -> Error:
	var file := FileAccess.open(path, FileAccess.WRITE)
	if file == null:
		return FileAccess.get_open_error()
	file.store_buffer(picture.save_png_to_buffer())
	return file.get_error()


func _on_item_pressed(item: int) -> void:
	if item == RLItem.COPY_CSV:
		var text := csv()
		DisplayServer.clipboard_set(text)
		copied.emit(text)
	else:
		_ask_where()


func _ask_where() -> void:
	if _file_dialog == null:
		_file_dialog = FileDialog.new()
		_file_dialog.access = FileDialog.ACCESS_FILESYSTEM
		_file_dialog.file_mode = FileDialog.FILE_MODE_SAVE_FILE
		_file_dialog.add_filter(PNG_FILTER)
		_file_dialog.file_selected.connect(save_picture)
		add_child(_file_dialog)
	var title := header.title.validate_filename()
	_file_dialog.current_file = "%s.%s" % [title if not title.is_empty() else UNTITLED, PNG]
	_file_dialog.popup_file_dialog()


func _say_not_saved(path: String, error: Error) -> void:
	if _problem_dialog == null:
		_problem_dialog = AcceptDialog.new()
		add_child(_problem_dialog)
	_problem_dialog.dialog_text = NOT_SAVED % [path, error_string(error)]
	_problem_dialog.popup_centered()
