@tool
extends Button
## A flat button that shows one of the editor's icons, and a short text instead where the theme has no such icon (a
## headless test, a theme without editor icons). The tooltip says what it does. Preloaded, no class_name.

const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

## The editor icon's name (EditorIcons).
var icon_name := &"":
	set(value):
		icon_name = value
		_update_face()
## What the button shows without the icon.
var fallback_text := "":
	set(value):
		fallback_text = value
		_update_face()


func _init(icon_name_ := &"", fallback_text_ := "", tooltip := "") -> void:
	theme_type_variation = &"FlatButton"
	tooltip_text = tooltip
	icon_name = icon_name_
	fallback_text = fallback_text_


## True when the editor's icon is shown (false: the fallback text).
func shows_icon() -> bool:
	return icon != null


func _update_face() -> void:
	var next_icon: Texture2D = RLTheme.icon_or_null(self, icon_name) if is_inside_tree() else null
	if icon != next_icon:
		icon = next_icon
	var next_text := "" if next_icon != null else fallback_text
	if text != next_text:
		text = next_text


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED:
		_update_face()
