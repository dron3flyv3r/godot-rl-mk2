@tool
extends PanelContainer
## A container with a line down its left edge in the editor's accent colour: what belongs to the row above it (an
## optimizer's own settings under its slot). Preloaded, no class_name.

const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

var _frame := StyleBoxFlat.new()


func _init() -> void:
	_frame.draw_center = false
	_frame.border_width_left = 2


func _notification(what: int) -> void:
	if what == NOTIFICATION_ENTER_TREE or what == NOTIFICATION_THEME_CHANGED:
		var accent := RLTheme.accent(self)
		var margin := float(get_theme_constant(&"separation", &"BoxContainer") + 4)
		if _frame.border_color != accent:
			_frame.border_color = accent
		if _frame.content_margin_left != margin:
			_frame.content_margin_left = margin
		if get_theme_stylebox(&"panel") != _frame:
			add_theme_stylebox_override(&"panel", _frame)
