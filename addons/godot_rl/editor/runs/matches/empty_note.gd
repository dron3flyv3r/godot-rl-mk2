@tool
extends VBoxContainer
## Why there is nothing to see, and what to do for it. Preloaded, no class_name.

const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

var title_label := Label.new()
var hint_label := Label.new()


func _init(title: String, hint: String) -> void:
	title_label.text = title
	hint_label.text = hint
	hint_label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	for label: Label in [title_label, hint_label]:
		add_child(label)


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED:
		hint_label.add_theme_color_override(&"font_color", RLTheme.dim_text(self))
