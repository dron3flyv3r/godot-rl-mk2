@tool
extends "res://addons/godot_rl/editor/tools/results/result_view.gd"
## The files an action wrote, what each is for and its size, and a button that opens their folder.

const FilesResult := preload("res://addons/godot_rl/editor/tools/results/files_result.gd")
const CsvText := preload("res://addons/godot_rl/editor/ui/csv_text.gd")
const NoteLabel := preload("res://addons/godot_rl/editor/ui/note_label.gd")
const RunText := preload("res://addons/godot_rl/editor/runs/run_text.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

## A file name keeps this much of the width, in text lines, before what the file is for.
const NAME_LINES := 6.0
const NO_FILES := "No files were written."
const OPEN := "Open folder"

## Opens a folder in the system's file manager.
var open_folder := func(folder: String) -> void: OS.shell_show_in_file_manager(folder, true)

var _files := []
var _folder := Label.new()
var _rows := GridContainer.new()
var _note := NoteLabel.new()


func _init() -> void:
	var header := HBoxContainer.new()
	add_child(header)
	_trim(_folder)
	header.add_child(_folder)
	var open := Button.new()
	open.text = OPEN
	open.pressed.connect(func() -> void: open_folder.call(ProjectSettings.globalize_path(_folder.text)))
	header.add_child(open)
	_rows.columns = 3
	add_child(_rows)
	add_child(_note)


func _show_tree() -> void:
	_files = tree[FilesResult.RLKeys.ITEMS]
	_folder.text = tree[FilesResult.RLKeys.FOLDER]
	_folder.tooltip_text = _folder.text
	for child in _rows.get_children():
		child.free()
	for file: Dictionary in _files:
		_add(file[FilesResult.RLKeys.NAME], HORIZONTAL_ALIGNMENT_LEFT)
		_add(file[FilesResult.RLKeys.ABOUT], HORIZONTAL_ALIGNMENT_LEFT)
		_add(RunText.size(file[FilesResult.RLKeys.BYTES]), HORIZONTAL_ALIGNMENT_RIGHT)
	_note.say(NO_FILES if _files.is_empty() else "")
	_style()


func csv() -> String:
	var lines := [["name", "about", "bytes"]]
	for file: Dictionary in _files:
		lines.append([file[FilesResult.RLKeys.NAME], file[FilesResult.RLKeys.ABOUT], file[FilesResult.RLKeys.BYTES]])
	return CsvText.of(lines)


func _add(text: String, alignment: HorizontalAlignment) -> void:
	var label := Label.new()
	label.text = text
	label.horizontal_alignment = alignment
	if alignment == HORIZONTAL_ALIGNMENT_LEFT:
		_trim(label)
		label.tooltip_text = text
	_rows.add_child(label)


static func _trim(label: Label) -> void:
	label.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	label.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	label.mouse_filter = Control.MOUSE_FILTER_PASS


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED:
		_style()


func _style() -> void:
	_folder.add_theme_color_override(&"font_color", RLTheme.dim_text(self))
	for i in _rows.get_child_count():
		var label := _rows.get_child(i) as Label
		if i % _rows.columns == 0:
			var mono := RLTheme.mono_font(self)
			label.add_theme_font_override(&"font", mono)
			var width := mono.get_string_size(label.text, HORIZONTAL_ALIGNMENT_LEFT, -1, RLTheme.font_size(self)).x + RLTheme.line_height(self)
			label.custom_minimum_size.x = minf(width, RLTheme.line_height(self, NAME_LINES))
		else:
			label.add_theme_color_override(&"font_color", RLTheme.dim_text(self))
