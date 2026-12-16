@tool
extends EditorProperty
## An Inspector row made of a plain control: the property's name on the left, the control on the right. The Inspector
## accepts only EditorProperty rows, and an EditorProperty exists only inside the editor, so the inspector plugin wraps
## what a section gives (a control a headless test can build) in this. Preloaded, no class_name.


func _init(property: StringName, content: Control) -> void:
	label = String(property).capitalize()
	content.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	add_child(content)
	add_focusable(content)
