@tool
extends RefCounted
## Changes properties of an object the Inspector edits, so the editor can undo it: through the editor's undo history when
## there is an editor, else directly (headless tests). Preloaded, no class_name.

## Sets `property` of `object` to `value` as one undoable step called `action` (default: "Change <Property>").
static func set_value(context: RLEditorContext, object: Object, property: StringName, value: Variant, action := "") -> void:
	set_values(context, object, {property: value}, action if not action.is_empty() else "Change %s" % String(property).capitalize(),
			UndoRedo.MERGE_ENDS)


## Sets every property of `values` (property name -> value, in that order) as one undoable step called `action`; undo
## puts back what each held. `merge` is the undo history's UndoRedo.MergeMode (a later step of the same name merges into
## this one with MERGE_ENDS, as a dragged number does).
static func set_values(context: RLEditorContext, object: Object, values: Dictionary, action: String,
		merge := UndoRedo.MERGE_DISABLE) -> void:
	var undo := context.undo_redo() if context != null else null
	if undo == null:
		for property: StringName in values:
			object.set(property, values[property])
		_announce(object)
		return
	undo.create_action(action, merge)
	for property: StringName in values:
		undo.add_do_property(object, property, values[property])
		undo.add_undo_property(object, property, object.get(property))
	if object is Resource:
		undo.add_do_method(object, &"emit_changed")
		undo.add_undo_method(object, &"emit_changed")
	undo.commit_action()


static func _announce(object: Object) -> void:
	if object is Resource:
		object.emit_changed()
