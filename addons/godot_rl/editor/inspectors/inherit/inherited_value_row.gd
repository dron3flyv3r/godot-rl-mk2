@tool
extends Label
## The row an Inspector shows in place of a setting that does not override: the value in force, in the dim colour of a
## read-only value (a warning colour when nothing is in force). Preloaded, no class_name.

const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")
const RLInfoBox := preload("res://addons/godot_rl/editor/ui/info_box.gd")

var tone := RLInfoBox.RLTone.DIM:
	set(value):
		tone = value
		_style()


func _init(text_ := "", tone_ := RLInfoBox.RLTone.DIM) -> void:
	text = text_
	tone = tone_
	text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	mouse_filter = Control.MOUSE_FILTER_PASS


func _notification(what: int) -> void:
	if what == NOTIFICATION_ENTER_TREE or what == NOTIFICATION_THEME_CHANGED:
		_style()


func _style() -> void:
	if not is_inside_tree():
		return
	var color := RLTheme.warning(self) if tone == RLInfoBox.RLTone.WARNING else RLTheme.dim_text(self)
	if get_theme_color(&"font_color") != color:
		add_theme_color_override(&"font_color", color)
