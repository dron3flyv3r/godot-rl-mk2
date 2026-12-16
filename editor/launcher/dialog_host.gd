@tool
extends RefCounted
## Where a dialog opened from a Train menu entry lives: under the editor's base control (so it takes the editor's theme)
## or, without an editor, under the tree's root. Preloaded, no class_name.


static func parent_of(context: RLEditorContext) -> Node:
	if context.editor != null:
		return context.editor.get_base_control()
	return (Engine.get_main_loop() as SceneTree).root


## Adds `dialog` under the host, shows it centred and frees it when it closes.
static func open(context: RLEditorContext, dialog: Window) -> void:
	parent_of(context).add_child(dialog)
	dialog.visibility_changed.connect(func() -> void:
		if not dialog.visible:
			dialog.queue_free())
	dialog.popup_centered()
