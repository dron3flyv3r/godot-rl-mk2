@tool
extends Label
## A line of caution in the editor's warning colour, hidden while it says nothing; its tooltip is the whole text. It wraps
## where its width is set before it is laid out (an Inspector card); elsewhere it is one line cut short, as a wrapped
## label with no width yet asks for a line per word and a window that fits its content grows to that. The colour
## override is a theme change itself, so it is set only when it differs. Preloaded, no class_name.

const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")


func _init(wraps := true) -> void:
	if wraps:
		autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	else:
		text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
		mouse_filter = Control.MOUSE_FILTER_PASS
	custom_minimum_size.x = 1.0
	visible = false


## Shows `next`; empty hides the line.
func say(next: String) -> void:
	text = next
	tooltip_text = next
	visible = not next.is_empty()


func _notification(what: int) -> void:
	if what != NOTIFICATION_THEME_CHANGED:
		return
	var colour := RLTheme.warning(self)
	if not has_theme_color_override(&"font_color") or get_theme_color(&"font_color") != colour:
		add_theme_color_override(&"font_color", colour)
