@tool
extends PanelContainer
## A short tag ("HEURISTIC", "lesson 2") in a rounded box in the editor's button shape. A neutral chip takes the
## editor's separator colour, an emphasised one a dark shade of its accent. Preloaded, no class_name.

const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")
## How much darker than the accent an emphasised chip's box is.
const EMPHASIS_DARKEN := 0.5

var emphasised := false:
	set(value):
		emphasised = value
		_restyle()

var _label := Label.new()
var _box: StyleBoxFlat


func _init(text_ := "", emphasised_ := false) -> void:
	add_child(_label)
	_label.text = text_
	emphasised = emphasised_


func set_text(text_: String) -> void:
	if _label.text != text_:
		_label.text = text_


func text() -> String:
	return _label.text


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED:
		_restyle()


func _restyle() -> void:
	if not is_inside_tree():
		return
	var color := RLTheme.accent(self).darkened(EMPHASIS_DARKEN) if emphasised else RLTheme.grid(self)
	if _box != null and _box.bg_color == color:
		return
	var base := get_theme_stylebox(&"normal", &"Button")
	_box = base.duplicate() as StyleBoxFlat
	if _box == null:
		return
	_box.bg_color = color
	add_theme_stylebox_override(&"panel", _box)
