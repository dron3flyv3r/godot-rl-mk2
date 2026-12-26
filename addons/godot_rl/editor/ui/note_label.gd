@tool
extends Label
## A dim line that says why there is nothing to see or what was left out, hidden while it says nothing. Preloaded, no
## class_name.

const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")


func _init(text_ := "") -> void:
	autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	custom_minimum_size.x = 1.0
	say(text_)


## Shows `next`; empty hides the line.
func say(next: String) -> void:
	text = next
	visible = not next.is_empty()


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED:
		var dim := RLTheme.dim_text(self)
		if not has_theme_color_override(&"font_color") or get_theme_color(&"font_color") != dim:
			add_theme_color_override(&"font_color", dim)
