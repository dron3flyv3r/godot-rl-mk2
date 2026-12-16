@tool
extends RefCounted
## Changes a property of an object the Inspector edits, so the editor can undo it: through the editor's undo history when
## there is an editor, else directly (headless tests). Preloaded, no class_name.

const UNDO := &"get_editor_undo_redo"


## Sets `property` of `object` to `value` as one undoable step called `action` (default: "Change <Property>").
static func set_value(context: RLEditorContext, object: Object, property: StringName, value: Variant, action := "") -> void:
	var undo := _undo_of(context)
	if undo == null:
		object.set(property, value)
		_announce(object)
		return
	undo.create_action(action if not action.is_empty() else "Change %s" % String(property).capitalize(), UndoRedo.MERGE_ENDS)
	undo.add_do_property(object, property, value)
	undo.add_undo_property(object, property, object.get(property))
	if object is Resource:
		undo.add_do_method(object, &"emit_changed")
		undo.add_undo_method(object, &"emit_changed")
	undo.commit_action()


static func _undo_of(context: RLEditorContext) -> Object:
	if context == null or context.editor == null or not context.editor.has_method(UNDO):
		return null
	return context.editor.call(UNDO)


static func _announce(object: Object) -> void:
	if object is Resource:
		object.emit_changed()
