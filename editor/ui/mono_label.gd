@tool
extends Label
## A label for numbers in the editor's monospace font, right-aligned by default, with an optional tone (a colour for
## this value alone). The font follows the theme; show_text() changes the text only when it differs, so a view can
## call it on every update. Preloaded, no class_name.

const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")


func _init(alignment := HORIZONTAL_ALIGNMENT_RIGHT) -> void:
	horizontal_alignment = alignment
	text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS


func show_text(value: String) -> void:
	if text != value:
		text = value


## Draws the text in `color` (nothing changes when it is the colour the label already has).
func set_tone(color: Color) -> void:
	if get_theme_color(&"font_color") != color:
		add_theme_color_override(&"font_color", color)


func clear_tone() -> void:
	if has_theme_color_override(&"font_color"):
		remove_theme_color_override(&"font_color")


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED:
		var mono := RLTheme.mono_font(self)
		if get_theme_font(&"font") != mono:
			add_theme_font_override(&"font", mono)
