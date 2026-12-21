@tool
class_name RLEditorContext
extends RefCounted
## What every GodotRL editor view gets: the hub to the running game (live reports, commands, the launcher's state),
## the run library (which follows every runs folder a running game reports writing to), navigation on the GodotRL
## screen, and the editor itself. Views reach the editor only through the methods here, which go through the editor
## port (RLEditorPort): each does nothing (or answers null) without an editor, as in headless tests, where the port may
## be a stand-in that extends it.

const EditorHub := preload("res://addons/godot_rl/editor/shell/editor_hub.gd")
const RunLibrary := preload("res://addons/godot_rl/editor/common/run_library.gd")
const SceneCheckLog := preload("res://addons/godot_rl/editor/common/scene_check_log.gd")
const WorkersChoice := preload("res://addons/godot_rl/editor/launcher/workers_choice.gd")

## A view asked to show the GodotRL screen, at the page of the RLScreenPage script `page` (null: as it is).
signal page_requested(page: Script)
## A view asked to show a run on the GodotRL screen: its behavior folder (RunFolder.path, absolute).
signal run_requested(run_path: String)
## The Inspector shows another object (null: nothing).
signal inspected_object_changed(object: Object)

## The scene a Train entry trains is another: the edited scene changed, or one was chosen under Training scene.
signal scene_to_train_changed()

const DEFAULT_RUNS := "user://runs"

var hub: EditorHub
var runs: RunLibrary
## The newest scene check of every scene, from every check that ran in this editor.
var checks := SceneCheckLog.new()
## The Train menu's Workers pick for the next training launch (WorkersChoice); EditorLaunches applies it once.
var workers_choice := WorkersChoice.new()
## The editor the views run in; the base RLEditorPort (answers nothing) without one.
var editor: RLEditorPort:
	set = _set_editor
## The scene the Train entries train instead of the edited one; empty: the edited scene.
var training_scene := "":
	set(value):
		if value != training_scene:
			training_scene = value
			scene_to_train_changed.emit()
## Where the project's chart layout (RLChartLayout) is kept; a test gives its own, so the project's file is never read or
## written by one.
var chart_layout_path := RLChartLayout.PATH
## The scene the editor shows; set by tests when there is no editor.
var edited_scene := "":
	set(value):
		if value != edited_scene:
			edited_scene = value
			scene_to_train_changed.emit()

var _dialogs: Array[Window] = []
## Files to import once the editor's scan ends.
var _pending_imports := PackedStringArray()


func _init(hub_: EditorHub = null, runs_: RunLibrary = null, editor_: RLEditorPort = null) -> void:
	hub = hub_ if hub_ != null else EditorHub.new()
	runs = runs_ if runs_ != null else RunLibrary.new(DEFAULT_RUNS)
	editor = editor_
	hub.message_received.connect(_on_message)


func show_page(page: Script) -> void:
	page_requested.emit(page)


func show_screen() -> void:
	page_requested.emit(null)


## Shows the run whose behavior folder is `run_path` on the GodotRL screen: the Runs page comes forward with it chosen.
func show_run(run_path: String) -> void:
	runs.follow(run_path)
	run_requested.emit(run_path)
	show_screen()


## The scene the editor shows (res:// path); empty when none is open.
func edited_scene_path() -> String:
	if not editor.is_attached():
		return edited_scene
	var root := edited_scene_root()
	return root.scene_file_path if root != null else ""


## The root node of the scene the editor shows, or null.
func edited_scene_root() -> Node:
	return editor.edited_scene_root()


## The scene a training launch runs: the chosen training scene, else the edited one.
func scene_to_train() -> String:
	return training_scene if not training_scene.is_empty() else edited_scene_path()


## Shows `object` in the Inspector.
func inspect(object: Object) -> void:
	editor.inspect_object(object)


## Selects `node` of the edited scene in the scene tree and shows it in the Inspector.
func edit_node(node: Node) -> void:
	editor.edit_node(node)


## The object the Inspector shows, or null.
func inspected_object() -> Object:
	return editor.inspected_object()


## The editor's undo history (EditorUndoRedoManager), or null: a change made without it cannot be undone.
func undo_redo() -> Object:
	return editor.undo_redo()


## Where a view's dialog goes: the editor's base control, else the hub (inside the test scene).
func dialog_parent() -> Node:
	var base := editor.base_control()
	return base if base != null else hub


## Puts `dialog` under dialog_parent() and keeps it until it closes (freed then) or until close_dialogs(), which the
## plugin calls when it is disabled, so no dialog outlives it.
func host_dialog(dialog: Window) -> void:
	dialog_parent().add_child(dialog)
	_dialogs.append(dialog)
	dialog.tree_exited.connect(_dialogs.erase.bind(dialog))
	dialog.visibility_changed.connect(func() -> void:
		if not dialog.visible:
			dialog.queue_free())


## Frees every dialog the views opened and left open.
func close_dialogs() -> void:
	for dialog in _dialogs.duplicate():
		if is_instance_valid(dialog):
			if dialog.is_inside_tree():
				dialog.get_parent().remove_child(dialog)
			dialog.free()
	_dialogs.clear()


## Has the editor import files that were written outside it (models copied into the project): each is added to the
## editor's file system first, since it imports only the files it knows. While the editor scans, it ignores files added to
## it, so the import waits for the scan to end: every file asked for meanwhile is imported then, together.
func import_files(paths: PackedStringArray) -> void:
	if not editor.is_attached():
		return
	for path in paths:
		if not _pending_imports.has(path):
			_pending_imports.append(path)
	if editor.is_scanning():
		if not editor.scan_finished.is_connected(_import_pending):
			editor.scan_finished.connect(_import_pending, CONNECT_ONE_SHOT)
		return
	_import_pending()


func _import_pending() -> void:
	var paths := _pending_imports
	_pending_imports = PackedStringArray()
	if paths.is_empty():
		return
	for path in paths:
		editor.update_file(path)
	_behind_open_dialogs(editor.reimport_files.bind(paths))


## Runs editor work that shows progress while no open dialog blocks the editor. Godot hangs its one progress dialog under
## the window that does and leaves it there, so a dialog freed later would take it along, and the editor crashes at its
## next progress (the build before a scene runs). The dialogs take no input meanwhile.
func _behind_open_dialogs(work: Callable) -> void:
	var blocking := _dialogs.filter(func(dialog: Window) -> bool: return dialog.visible and dialog.exclusive)
	for dialog: Window in blocking:
		dialog.exclusive = false
		dialog.gui_disable_input = true
	work.call()
	for dialog in blocking:
		if is_instance_valid(dialog):
			dialog.gui_disable_input = false
			dialog.exclusive = true


## Has the editor scan the project for files written outside it.
func scan_files() -> void:
	editor.scan()


## Shows `path` in the FileSystem dock; false without the editor.
func show_in_filesystem(path: String) -> bool:
	return editor.show_in_filesystem(path)


func has_filesystem_dock() -> bool:
	return editor.has_filesystem_dock()


## Brings the editor's Output panel forward; false without one.
func show_output() -> bool:
	return editor.show_output()


func has_output_panel() -> bool:
	return editor.has_output_panel()


func _set_editor(next: RLEditorPort) -> void:
	if editor != null:
		if editor.scan_finished.is_connected(_import_pending):
			editor.scan_finished.disconnect(_import_pending)
		_pending_imports.clear()
		editor.inspected_object_changed.disconnect(_on_inspector_changed)
		editor.edited_scene_changed.disconnect(scene_to_train_changed.emit)
	editor = next if next != null else RLEditorPort.new()
	editor.inspected_object_changed.connect(_on_inspector_changed)
	editor.edited_scene_changed.connect(scene_to_train_changed.emit)


func _on_message(message: RLDebugMessage) -> void:
	if message is RLSceneCheckReport and not hub.launcher.is_launch_failure(message):
		checks.record(message)
	_follow_runs(message)


## A training status names the folders its sessions write: the library reads their runs folders too.
func _follow_runs(message: RLDebugMessage) -> void:
	if message is RLTrainingStatusReport:
		for session in message.status.sessions:
			runs.follow(session.folder)


func _on_inspector_changed() -> void:
	inspected_object_changed.emit(inspected_object())
