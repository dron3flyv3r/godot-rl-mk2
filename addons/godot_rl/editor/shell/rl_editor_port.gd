@tool
class_name RLEditorPort
extends RefCounted
## What the GodotRL views may ask of the Godot editor: the scene it edits, its Inspector, its undo history, the control
## dialogs go under and its file system. This base class is the editor that is not there (a game, a headless test): every
## question is answered with nothing. The real editor is RLEditorInterfacePort; a test's stand-in extends this class too.
## RLEditorContext holds one, so no view duck-types the editor by method name.

## The Inspector shows another object.
@warning_ignore("unused_signal")
signal inspected_object_changed()
## The editor shows another scene (opened, switched to, or closed).
@warning_ignore("unused_signal")
signal edited_scene_changed()
## The editor finished scanning the project for files.
@warning_ignore("unused_signal")
signal scan_finished()
## The project was edited: the editor's undo history moved (an Inspector edit, also of a nested resource's field, an
## undo, a redo) or its file system changed (a script saved, a file changed on disk).
@warning_ignore("unused_signal")
signal project_edited()


## True when a real editor (or a stand-in for one) answers.
func is_attached() -> bool:
	return false


## The root node of the scene the editor shows, or null.
func edited_scene_root() -> Node:
	return null


## Marks the scene the editor shows as changed, so it asks to save it.
func mark_scene_unsaved() -> void:
	pass


## Shows `object` in the Inspector.
func inspect_object(_object: Object) -> void:
	pass


## Selects `node` of the edited scene in the scene tree and shows it in the Inspector.
func edit_node(_node: Node) -> void:
	pass


## The object the Inspector shows, or null.
func inspected_object() -> Object:
	return null


## The editor's undo history (EditorUndoRedoManager), or null: a change made without it cannot be undone.
func undo_redo() -> Object:
	return null


## The control every dialog goes under, so it takes the editor's theme; null without an editor.
func base_control() -> Node:
	return null


## True while the editor scans the project: it ignores files added to it meanwhile.
func is_scanning() -> bool:
	return false


## Adds a file written outside the editor to its file system.
func update_file(_path: String) -> void:
	pass


## Has the editor import files it knows.
func reimport_files(_paths: PackedStringArray) -> void:
	pass


## Has the editor scan the project for files written outside it.
func scan() -> void:
	pass


func has_filesystem_dock() -> bool:
	return false


## Shows `path` in the FileSystem dock; false without one.
func show_in_filesystem(_path: String) -> bool:
	return false


## Saves every open scene before a launch runs them from disk, as the editor's own Play does: only while the editor's
## Save Before Running setting is on. Nothing without an editor.
func save_before_running() -> void:
	pass


## Opens `folder` (an absolute path) in the operating system's file manager; false without an editor.
func show_in_file_manager(_folder: String) -> bool:
	return false


## Opens the script at `path` (res:// or a file inside the project) at `line` in the editor's script editor (or the
## external editor the user set); false without an editor or a script there.
func edit_script(_path: String, _line: int) -> bool:
	return false


## True when open_export_window() can open Godot's Export window.
func has_export_window() -> bool:
	return false


## Opens Godot's own Export window (Project > Export), where presets are set up.
func open_export_window() -> void:
	pass


func has_output_panel() -> bool:
	return false


## Prints `text` in the Output panel, as an error (in red) or as plain text; nothing without an editor.
func print_output(_text: String, _is_error: bool) -> void:
	pass


## Brings the Output panel forward; false without one.
func show_output() -> bool:
	return false


## The value of a per-user UI setting of this project; the key's default before it was ever set (always, without an
## editor).
func project_state(key: RLUiStateKey) -> Variant:
	return key.default


## The value of a setting of this computer, the same in every project (EditorSettings); the key's default before it was set.
func computer_setting(key: RLUiStateKey) -> Variant:
	return key.default


## Keeps a setting of this computer (nothing without an editor).
func set_computer_setting(_key: RLUiStateKey, _value: Variant) -> void:
	pass


## Keeps a per-user UI setting of this project (nothing without an editor).
func set_project_state(_key: RLUiStateKey, _value: Variant) -> void:
	pass
