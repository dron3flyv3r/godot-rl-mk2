@tool
extends RefCounted
## Opens a dialog of a Train menu entry where the context keeps dialogs (under the editor's base control, so it takes the
## editor's theme). Preloaded, no class_name.


## Adds `dialog` under the host, shows it centred and frees it when it closes.
static func open(context: RLEditorContext, dialog: Window) -> void:
	context.dialog_parent().add_child(dialog)
	dialog.visibility_changed.connect(func() -> void:
		if not dialog.visible:
			dialog.queue_free())
	dialog.popup_centered()
