@tool
extends RefCounted
## A "are you sure" dialog of the editor's own kind, parented to a control of the page and freed when it closes.
## Preloaded, no class_name.


## Asks `question` under `title` with a confirm button `ok_text`; runs `on_confirmed` when confirmed. Returns the dialog.
static func ask(anchor: Node, title: String, question: String, ok_text: String, on_confirmed: Callable) -> ConfirmationDialog:
	var dialog := ConfirmationDialog.new()
	dialog.title = title
	dialog.dialog_text = question
	dialog.ok_button_text = ok_text
	dialog.confirmed.connect(on_confirmed)
	dialog.visibility_changed.connect(func() -> void:
		if not dialog.visible:
			dialog.queue_free())
	anchor.add_child(dialog)
	dialog.popup_centered()
	return dialog
