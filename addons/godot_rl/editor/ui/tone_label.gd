@tool
extends Label
## A line of text in one of the editor's own tones: normal, dim (a caption, a second line), a warning, an error or good news. Its
## colour follows the theme. A wrapping one goes on below; the others end in an ellipsis with the whole text in the tooltip.
## say() shows a text and hides the label while there is none. Preloaded, no class_name.

const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

enum RLTone { NORMAL, DIM, WARNING, ERROR, SUCCESS }

var tone := RLTone.NORMAL:
	set(value):
		if tone != value:
			tone = value
			_restyle()


func _init(tone_ := RLTone.NORMAL, wraps := false) -> void:
	tone = tone_
	if wraps:
		autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		size_flags_horizontal = Control.SIZE_EXPAND_FILL
		custom_minimum_size.x = 1.0
	else:
		text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	mouse_filter = Control.MOUSE_FILTER_PASS


## Shows `next`; empty hides the label.
func say(next: String) -> void:
	if text != next:
		text = next
		tooltip_text = next if autowrap_mode == TextServer.AUTOWRAP_OFF else ""
	visible = not next.is_empty()


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED:
		_restyle()


## An override is a theme change itself, so it is set only when it differs.
func _restyle() -> void:
	if not is_inside_tree():
		return
	var colour := _colour()
	if not has_theme_color_override(&"font_color") or get_theme_color(&"font_color") != colour:
		add_theme_color_override(&"font_color", colour)


func _colour() -> Color:
	match tone:
		RLTone.DIM:
			return RLTheme.dim_text(self)
		RLTone.WARNING:
			return RLTheme.warning(self)
		RLTone.ERROR:
			return RLTheme.error(self)
		RLTone.SUCCESS:
			return RLTheme.success(self)
	return RLTheme.text(self)
