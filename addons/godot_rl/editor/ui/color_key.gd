@tool
extends HBoxContainer
## What a colour stands for in the charts beside it: a square of it and a name. Preloaded, no class_name.

const RLColorSwatch := preload("res://addons/godot_rl/editor/ui/color_swatch.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

## Which of the compared things it is, from 0.
var place := 0:
	set(value):
		place = value
		_restyle()
var is_bold := false:
	set(value):
		is_bold = value
		_restyle()

var _swatch := RLColorSwatch.new()
var _label := Label.new()


func _init() -> void:
	_swatch.mouse_filter = Control.MOUSE_FILTER_IGNORE
	add_child(_swatch)
	_label.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	_label.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_label.mouse_filter = Control.MOUSE_FILTER_PASS
	add_child(_label)


func say(name_: String) -> void:
	_label.text = name_
	_label.tooltip_text = name_
	_restyle()


func color() -> Color:
	return _swatch.color


## The width it needs to show the whole name.
func whole_width() -> float:
	return _swatch.get_combined_minimum_size().x + get_theme_constant(&"separation") + RLTheme.label_width(_label, _label.text)


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED:
		_restyle()


func _restyle() -> void:
	if not is_inside_tree():
		return
	_swatch.color = RLTheme.run(self, place)
	var font := RLTheme.bold_font(self) if is_bold else RLTheme.font(self)
	if _label.get_theme_font(&"font") != font:
		_label.add_theme_font_override(&"font", font)
