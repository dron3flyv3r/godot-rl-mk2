@tool
extends Label
## A line of caution in the editor's warning colour, wrapped, hidden while it says nothing. The colour override is a
## theme change itself, so it is set only when it differs. Preloaded, no class_name.

const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")


func _init() -> void:
	autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	custom_minimum_size.x = 1.0
	visible = false


## Shows `next`; empty hides the line.
func say(next: String) -> void:
	text = next
	visible = not next.is_empty()


func _notification(what: int) -> void:
	if what != NOTIFICATION_THEME_CHANGED:
		return
	var colour := RLTheme.warning(self)
	if not has_theme_color_override(&"font_color") or get_theme_color(&"font_color") != colour:
		add_theme_color_override(&"font_color", colour)
