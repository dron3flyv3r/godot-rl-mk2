@tool
extends "res://addons/godot_rl/editor/ui/more_menu.gd"
## The "⋯" beside a picker whose choice is a file its maker wrote: show it in the file manager, or delete it. Preloaded, no class_name.

const ConfirmDialog := preload("res://addons/godot_rl/editor/runs/confirm_dialog.gd")

## The file is gone from disk.
signal deleted()

enum RLItem { SHOW, DELETE }

const NOT_DELETED := "%s could not be deleted. Another program may have it open."

var file := ""

var _context: RLEditorContext


func _init(context: RLEditorContext) -> void:
	super("What to do with the chosen file")
	_context = context
	get_popup().add_item("Show in File Manager", RLItem.SHOW)
	get_popup().add_item("Delete…", RLItem.DELETE)
	get_popup().id_pressed.connect(choose)
	offer("")


## Works on `file_` from now on; hidden when it is empty.
func offer(file_: String) -> void:
	file = file_
	visible = not file.is_empty()


func choose(item: RLItem) -> void:
	if item == RLItem.SHOW:
		_context.show_in_file_manager(file.get_base_dir())
	else:
		ConfirmDialog.ask(_context.dialog_parent(), "Delete file", "Delete %s from disk? This cannot be undone." % file.get_file(), "Delete", _delete.bind(file))


func _delete(path: String) -> void:
	if FileAccess.file_exists(path) and DirAccess.remove_absolute(path) != OK:
		var dialog := AcceptDialog.new()
		dialog.dialog_text = NOT_DELETED % path.get_file()
		_context.host_dialog(dialog)
		dialog.popup_centered()
		return
	deleted.emit()
