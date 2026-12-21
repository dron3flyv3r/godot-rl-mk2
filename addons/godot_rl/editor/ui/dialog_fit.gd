@tool
extends RefCounted
## Fits a dialog to its content a frame after it changed: a label that wraps knows its height only once laid out, so a
## dialog sized when it opens is too tall (and pushed off the editor's window). The dialog shrinks to its content and is
## centred again. Preloaded, no class_name.


## Shrinks `dialog` to its content and centres it, once its labels have been laid out; nothing while it is hidden.
static func fit_later(dialog: Window) -> void:
	if dialog.visible:
		_fit.call_deferred(dialog)


## `dialog` is untyped on purpose: the dialog may be freed before the deferred call runs, and a freed object cannot be
## passed as a Window.
static func _fit(dialog: Variant) -> void:
	if is_instance_valid(dialog) and dialog.visible:
		dialog.reset_size()
		dialog.move_to_center()
