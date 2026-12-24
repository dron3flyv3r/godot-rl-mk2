@tool
extends EditorProperty
## An Inspector row made of a plain control: the property's name on the left, the control on the right. The Inspector
## accepts only EditorProperty rows, and an EditorProperty exists only inside the editor, so the inspector plugin wraps
## what a section gives (a control a headless test can build) in this. A row that is an ObjectRow names itself and is shown the
## object again when the Inspector refreshes. Preloaded, no class_name.

const RLObjectRow := preload("res://addons/godot_rl/editor/ui/object_row.gd")

var _row: RLObjectRow


func _init(property: StringName, content: Control) -> void:
	label = String(property).capitalize()
	if content is RLObjectRow:
		_row = content
		if not _row.caption.is_empty():
			label = _row.caption
	content.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	add_child(content)
	add_focusable(content)


func _update_property() -> void:
	if _row != null:
		_row.refresh()
