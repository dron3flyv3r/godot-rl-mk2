@tool
class_name RLEditorContext
extends RefCounted
## What every GodotRL editor view gets: the hub to the running game (live reports, commands, the launcher's state),
## the run library (which follows every runs folder a running game reports writing to), navigation on the GodotRL
## screen, and the editor itself. Views reach the editor only through the
## methods here: each does nothing (or answers null) without an editor, as in headless tests, where `editor` may be a
## stand-in object that answers the same EditorInterface calls.

const EditorHub := preload("res://addons/godot_rl/editor/shell/editor_hub.gd")
const RunLibrary := preload("res://addons/godot_rl/editor/common/run_library.gd")

## A view asked to show the GodotRL screen, at the page of the RLScreenPage script `page` (null: as it is).
signal page_requested(page: Script)
## A view asked to show a run on the GodotRL screen: its behavior folder (RunFolder.path, absolute).
signal run_requested(run_path: String)
## The Inspector shows another object (null: nothing).
signal inspected_object_changed(object: Object)

const DEFAULT_RUNS := "user://runs"

var hub: EditorHub
var runs: RunLibrary
## The editor (EditorInterface) when the views run inside it, else null or a test's stand-in.
var editor: Object:
	set = _set_editor
## The scene a Train entry trains when the edited scene holds no RLAcademy; empty: the edited scene.
var training_scene := ""
## The scene the editor shows; set by tests when there is no editor.
var edited_scene := ""


func _init(hub_: EditorHub = null, runs_: RunLibrary = null, editor_: Object = null) -> void:
	hub = hub_ if hub_ != null else EditorHub.new()
	runs = runs_ if runs_ != null else RunLibrary.new(DEFAULT_RUNS)
	editor = editor_
	hub.message_received.connect(_follow_runs)


func show_page(page: Script) -> void:
	page_requested.emit(page)


func show_screen() -> void:
	page_requested.emit(null)


## Shows the run whose behavior folder is `run_path` on the GodotRL screen.
func show_run(run_path: String) -> void:
	runs.follow(run_path)
	run_requested.emit(run_path)
	show_screen()


## The scene the editor shows (res:// path); empty when none is open.
func edited_scene_path() -> String:
	if editor == null:
		return edited_scene
	var root := edited_scene_root()
	return root.scene_file_path if root != null else ""


## The root node of the scene the editor shows, or null.
func edited_scene_root() -> Node:
	return editor.get_edited_scene_root() if _editor_can(&"get_edited_scene_root") else null


## The scene a training launch runs: the chosen training scene, else the edited one.
func scene_to_train() -> String:
	return training_scene if not training_scene.is_empty() else edited_scene_path()


## Shows `object` in the Inspector.
func inspect(object: Object) -> void:
	if _editor_can(&"inspect_object"):
		editor.inspect_object(object)


## Selects `node` of the edited scene in the scene tree and shows it in the Inspector.
func edit_node(node: Node) -> void:
	if _editor_can(&"edit_node"):
		editor.edit_node(node)


## The object the Inspector shows, or null.
func inspected_object() -> Object:
	var inspector := _inspector()
	return inspector.get_edited_object() if inspector != null else null


## The editor's undo history (EditorUndoRedoManager), or null: a change made without it cannot be undone.
func undo_redo() -> Object:
	return editor.get_editor_undo_redo() if _editor_can(&"get_editor_undo_redo") else null


## Where a view's dialog goes: the editor's base control, else the hub (inside the test scene).
func dialog_parent() -> Node:
	var base: Node = editor.get_base_control() if _editor_can(&"get_base_control") else null
	return base if base != null else hub


## Has the editor import files that were written outside it (models copied into the project): each is added to the
## editor's file system first, since it imports only the files it knows.
func import_files(paths: PackedStringArray) -> void:
	var filesystem := _filesystem()
	if filesystem == null:
		return
	for path in paths:
		filesystem.update_file(path)
	filesystem.reimport_files(paths)


## Has the editor scan the project for files written outside it.
func scan_files() -> void:
	var filesystem := _filesystem()
	if filesystem != null:
		filesystem.scan()


## Shows `path` in the FileSystem dock; false without the editor.
func show_in_filesystem(path: String) -> bool:
	if not _editor_can(&"get_file_system_dock"):
		return false
	editor.get_file_system_dock().navigate_to_path(path)
	return true


func has_filesystem_dock() -> bool:
	return _editor_can(&"get_file_system_dock")


func _filesystem() -> Object:
	return editor.get_resource_filesystem() if _editor_can(&"get_resource_filesystem") else null


func _inspector() -> Object:
	return editor.get_inspector() if _editor_can(&"get_inspector") else null


func _editor_can(method: StringName) -> bool:
	return editor != null and editor.has_method(method)


func _set_editor(next: Object) -> void:
	var before := _inspector()
	if before != null and before.edited_object_changed.is_connected(_on_inspector_changed):
		before.edited_object_changed.disconnect(_on_inspector_changed)
	editor = next
	var inspector := _inspector()
	if inspector != null:
		inspector.edited_object_changed.connect(_on_inspector_changed)


## A training status names the folders its sessions write: the library reads their runs folders too.
func _follow_runs(message: RLDebugMessage) -> void:
	if message is RLTrainingStatusReport:
		for session in message.status.sessions:
			runs.follow(session.folder)


func _on_inspector_changed() -> void:
	inspected_object_changed.emit(inspected_object())
