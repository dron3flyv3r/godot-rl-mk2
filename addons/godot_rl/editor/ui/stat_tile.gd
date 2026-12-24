@tool
extends PanelContainer
## A small field with a dim caption above a monospace value ("Step" over "24 / 200"), drawn like the editor's input
## fields. Preloaded, no class_name.

const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")
const RLMonoLabel := preload("res://addons/godot_rl/editor/ui/mono_label.gd")

var _caption: Label
var _value: RLMonoLabel


func _init(caption_ := "") -> void:
	size_flags_horizontal = Control.SIZE_EXPAND_FILL
	var column := VBoxContainer.new()
	add_child(column)
	_caption = Label.new()
	_caption.text = caption_
	column.add_child(_caption)
	_value = RLMonoLabel.new(HORIZONTAL_ALIGNMENT_LEFT)
	column.add_child(_value)


func set_value(text: String) -> void:
	_value.show_text(text)


func value() -> String:
	return _value.text


func caption() -> String:
	return _caption.text


func value_label() -> RLMonoLabel:
	return _value


func caption_label() -> Label:
	return _caption


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED:
		var field := get_theme_stylebox(&"normal", &"LineEdit")
		if get_theme_stylebox(&"panel") != field:
			add_theme_stylebox_override(&"panel", field)
		_caption.add_theme_color_override(&"font_color", RLTheme.dim_text(self))
