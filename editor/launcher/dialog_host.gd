@tool
extends RefCounted
## Opens a dialog of a Train menu entry where the context keeps dialogs (under the editor's base control, so it takes the
## editor's theme). Preloaded, no class_name.


## Adds `dialog` under the host (the context keeps it until it closes), shows it centred and frees it when it closes.
static func open(context: RLEditorContext, dialog: Window) -> void:
	context.host_dialog(dialog)
	dialog.popup_centered()
