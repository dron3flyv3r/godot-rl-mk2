@tool
extends PanelContainer
## A small fully rounded pill with a short word ("Training", "Goal reached", "lesson 2") and, with show_dot, a dot before
## it: a tag, not a button. It is HEIGHT_EM font sizes tall (22 px at the editor's default scale) and every size follows
## the editor's font size. A neutral chip is the editor's separator colour behind its text colour; an emphasised one is
## tinted with the accent: a dark shade of it behind a light tint of it, its dot in the accent itself. Colours come from
## the editor's theme only. Preloaded, no class_name.

const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")
const Dot := preload("res://addons/godot_rl/editor/ui/dot.gd")

## The pill's height, its side padding and the gap between dot and word, in font sizes (22, 8 and 6 px at 14 px).
const HEIGHT_EM := 22.0 / 14.0
const PADDING_EM := 8.0 / 14.0
const GAP_EM := 6.0 / 14.0
## How much darker than the accent an emphasised chip's box is, and how much lighter its text.
const EMPHASIS_DARKEN := 0.5
const EMPHASIS_LIGHTEN := 0.7

var emphasised := false:
	set(value):
		emphasised = value
		_restyle()
var show_dot := false:
	set(value):
		show_dot = value
		_dot.visible = value

var _row := HBoxContainer.new()
var _dot := Dot.new()
var _label := Label.new()
var _box: StyleBoxFlat


func _init(text_ := "", emphasised_ := false) -> void:
	mouse_filter = Control.MOUSE_FILTER_PASS
	_row.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_row.alignment = BoxContainer.ALIGNMENT_CENTER
	add_child(_row)
	_dot.visible = false
	_row.add_child(_dot)
	_label.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
	_label.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_row.add_child(_label)
	_label.text = text_
	emphasised = emphasised_


func set_text(text_: String) -> void:
	if _label.text != text_:
		_label.text = text_


func text() -> String:
	return _label.text


func dot() -> Control:
	return _dot


func label() -> Label:
	return _label


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED:
		_restyle()


func _restyle() -> void:
	if not is_inside_tree():
		return
	var font_size := RLTheme.font_size(self)
	var height := ceilf(font_size * HEIGHT_EM)
	if custom_minimum_size.y != height:
		custom_minimum_size.y = height
	var box := _pill(font_size, height)
	if _box == null or _box.bg_color != box.bg_color or _box.corner_radius_top_left != box.corner_radius_top_left \
			or _box.content_margin_left != box.content_margin_left:
		_box = box
		add_theme_stylebox_override(&"panel", _box)
	_row.add_theme_constant_override(&"separation", roundi(font_size * GAP_EM))
	_label.add_theme_color_override(&"font_color", RLTheme.accent(self).lightened(EMPHASIS_LIGHTEN) if emphasised else RLTheme.text(self))
	_dot.color = RLTheme.accent(self) if emphasised else RLTheme.dim_text(self)


## The pill's box: fully rounded, padded at the sides only.
func _pill(font_size: int, height: float) -> StyleBoxFlat:
	var box := StyleBoxFlat.new()
	box.bg_color = RLTheme.accent(self).darkened(EMPHASIS_DARKEN) if emphasised else RLTheme.grid(self)
	box.set_corner_radius_all(int(ceilf(height * 0.5)))
	box.anti_aliasing = true
	box.content_margin_left = roundf(font_size * PADDING_EM)
	box.content_margin_right = box.content_margin_left
	box.content_margin_top = 0.0
	box.content_margin_bottom = 0.0
	return box
