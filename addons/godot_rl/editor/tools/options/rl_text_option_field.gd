@tool
class_name RLTextOptionField
extends RLToolOptionField
## Text: the tool gets it when the user stops typing, presses Enter or leaves the field.

const RLTextEntry := preload("res://addons/godot_rl/editor/tools/options/text_entry.gd")

var entry: RLTextEntry


func control_name() -> StringName:
	return &"text"


func build(option: RLToolOption) -> Control:
	entry = RLTextEntry.new(option.is_optional, option.help)
	entry.edited.connect(edited.emit)
	return entry


func show(option: RLToolOption) -> void:
	entry.show_value(option.value)


func is_editing() -> bool:
	return entry.is_being_typed()


func set_enabled(enabled: bool) -> void:
	entry.editable = enabled
