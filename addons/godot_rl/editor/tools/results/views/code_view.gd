@tool
extends "res://addons/godot_rl/editor/tools/results/result_view.gd"
## Source text under its file name, with line numbers, light colours and a button that copies all of it.

const CodeResult := preload("res://addons/godot_rl/editor/tools/results/code_result.gd")
const SourceHighlighter := preload("res://addons/godot_rl/editor/ui/source_highlighter.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

## The most lines the text asks room for; it takes more when it gets it.
const MOST_LINES_ASKED := 20
const FEWEST_LINES := 3
const COPY := "Copy"

## The whole text was put on the clipboard.
signal copied(text: String)

var _name := Label.new()
var _text := CodeEdit.new()


func _init() -> void:
	var header := HBoxContainer.new()
	add_child(header)
	_name.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_name.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	_name.mouse_filter = Control.MOUSE_FILTER_PASS
	header.add_child(_name)
	var copy := Button.new()
	copy.text = COPY
	copy.pressed.connect(_copy)
	header.add_child(copy)
	_text.editable = false
	_text.gutters_draw_line_numbers = true
	_text.size_flags_vertical = Control.SIZE_EXPAND_FILL
	_text.theme_changed.connect(_fit_height, CONNECT_DEFERRED)
	add_child(_text)


func _show_tree() -> void:
	_name.text = tree[CodeResult.RLKeys.NAME]
	_name.tooltip_text = _name.text
	var source_text: String = tree[CodeResult.RLKeys.SOURCE]
	if _text.text != source_text:
		var place := Vector2(_text.scroll_horizontal, _text.scroll_vertical)
		_text.text = source_text
		_text.scroll_horizontal = int(place.x)
		_text.scroll_vertical = place.y
	fill_height(_text.get_line_count() > MOST_LINES_ASKED)
	_style()


func look_like(other: VBoxContainer) -> void:
	_text.scroll_horizontal = other._text.scroll_horizontal
	_text.scroll_vertical = other._text.scroll_vertical


func _copy() -> void:
	DisplayServer.clipboard_set(_text.text)
	copied.emit(_text.text)


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED:
		_style()


func _style() -> void:
	var mono := RLTheme.mono_font(self)
	for control: Control in [_name, _text]:
		if control.get_theme_font(&"font") != mono:
			control.add_theme_font_override(&"font", mono)
	_text.add_theme_color_override(&"font_readonly_color", RLTheme.text(self))
	_text.syntax_highlighter = SourceHighlighter.new(self, _name.text)
	_fit_height()


func _fit_height() -> void:
	var lines := clampi(_text.get_line_count(), FEWEST_LINES, MOST_LINES_ASKED) + 1
	_text.custom_minimum_size.y = lines * _text.get_line_height() + _text.get_theme_stylebox(&"normal").get_minimum_size().y
