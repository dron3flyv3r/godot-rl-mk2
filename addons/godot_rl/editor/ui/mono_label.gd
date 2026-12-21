@tool
extends Label
## A label for numbers in the editor's monospace font, right-aligned by default, with an optional tone (a colour for
## this value alone). A number is never trimmed: the label is at least as wide as SAMPLE in its font, so a column of
## numbers keeps its width as the values change, and grows for a longer text. The font follows the theme; show_text()
## changes the text only when it differs, so a view can call it on every update. Preloaded, no class_name.

const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

## The widest everyday value the label reserves room for.
const SAMPLE := "−000.00"


func _init(alignment := HORIZONTAL_ALIGNMENT_RIGHT) -> void:
	horizontal_alignment = alignment
	text_overrun_behavior = TextServer.OVERRUN_NO_TRIMMING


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


## The width of `sample` in this label's font and size.
func text_width(sample: String) -> float:
	return get_theme_font(&"font").get_string_size(sample, HORIZONTAL_ALIGNMENT_LEFT, -1, get_theme_font_size(&"font_size")).x


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED:
		var mono := RLTheme.mono_font(self)
		if get_theme_font(&"font") != mono:
			add_theme_font_override(&"font", mono)
		var reserved := ceilf(text_width(SAMPLE))
		if custom_minimum_size.x != reserved:
			custom_minimum_size.x = reserved
