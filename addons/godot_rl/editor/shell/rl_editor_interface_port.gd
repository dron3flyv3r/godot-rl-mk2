@tool
class_name RLEditorInterfacePort
extends RLEditorPort
## The Godot editor (EditorInterface) as RLEditorPort: the one place the views' questions meet the editor's own methods.

## The title of the editor's Output dock.
const OUTPUT_DOCK := "Output"
## The main screen the script editor is.
const SCRIPT_SCREEN := "Script"
## The project metadata section that holds the per-user UI state (RLUiStateKey).
const UI_STATE_SECTION := "godot_rl"
## The editor setting (Run > Auto Save > Save Before Running) that has the editor's Play save every open scene first.
const SAVE_BEFORE_RUNNING := "run/auto_save/save_before_running"

## The entry of the Project menu that opens the Export window.
const EXPORT_ITEM := "Export..."
## Where the editor settings keep what computer_setting() reads.
const COMPUTER_SETTINGS := "godot_rl/"

var _inspector: EditorInspector
var _filesystem: EditorFileSystem


func _init() -> void:
	_inspector = EditorInterface.get_inspector()
	_inspector.edited_object_changed.connect(inspected_object_changed.emit)
	_filesystem = EditorInterface.get_resource_filesystem()
	_filesystem.filesystem_changed.connect(_on_filesystem_changed)
	var history := EditorInterface.get_editor_undo_redo()
	history.history_changed.connect(project_edited.emit)
	history.version_changed.connect(project_edited.emit)


func is_attached() -> bool:
	return true


func edited_scene_root() -> Node:
	return EditorInterface.get_edited_scene_root()


func mark_scene_unsaved() -> void:
	EditorInterface.mark_scene_as_unsaved()


func inspect_object(object: Object) -> void:
	EditorInterface.inspect_object(object)


func edit_node(node: Node) -> void:
	EditorInterface.edit_node(node)


func inspected_object() -> Object:
	return _inspector.get_edited_object()


func undo_redo() -> Object:
	return EditorInterface.get_editor_undo_redo()


func base_control() -> Node:
	return EditorInterface.get_base_control()


func is_scanning() -> bool:
	return _filesystem.is_scanning()


func update_file(path: String) -> void:
	_filesystem.update_file(path)


func reimport_files(paths: PackedStringArray) -> void:
	_filesystem.reimport_files(paths)


func scan() -> void:
	_filesystem.scan()


func has_filesystem_dock() -> bool:
	return EditorInterface.get_file_system_dock() != null


func save_before_running() -> void:
	if EditorInterface.get_editor_settings().get_setting(SAVE_BEFORE_RUNNING):
		EditorInterface.save_all_scenes()


func show_in_file_manager(folder: String) -> bool:
	return OS.shell_show_in_file_manager(folder, true) == OK


func show_in_filesystem(path: String) -> bool:
	var dock := EditorInterface.get_file_system_dock()
	if dock == null:
		return false
	dock.navigate_to_path(path)
	return true


func edit_script(path: String, line: int) -> bool:
	var local := ProjectSettings.localize_path(path)
	if not local.begins_with("res://") or not ResourceLoader.exists(local):
		return false
	var script := load(local) as Script
	if script == null:
		return false
	EditorInterface.edit_script(script, line)
	EditorInterface.set_main_screen_editor(SCRIPT_SCREEN)
	return true


func has_export_window() -> bool:
	return _export_menu() != null


func open_export_window() -> void:
	var menu := _export_menu()
	if menu != null:
		menu.id_pressed.emit(menu.get_item_id(_item_of(menu, EXPORT_ITEM)))


func has_output_panel() -> bool:
	return EditorInterface.get_dock_by_name(OUTPUT_DOCK) != null


func print_output(text: String, is_error: bool) -> void:
	if is_error:
		printerr(text)
	else:
		print(text)


func show_output() -> bool:
	var dock := EditorInterface.get_dock_by_name(OUTPUT_DOCK)
	if dock == null:
		return false
	dock.make_visible()
	return true


func project_state(key: RLUiStateKey) -> Variant:
	return EditorInterface.get_editor_settings().get_project_metadata(UI_STATE_SECTION, key.name, key.default)


func set_project_state(key: RLUiStateKey, value: Variant) -> void:
	EditorInterface.get_editor_settings().set_project_metadata(UI_STATE_SECTION, key.name, value)


func computer_setting(key: RLUiStateKey) -> Variant:
	var settings := EditorInterface.get_editor_settings()
	var path := COMPUTER_SETTINGS + key.name
	return settings.get_setting(path) if settings.has_setting(path) else key.default


func set_computer_setting(key: RLUiStateKey, value: Variant) -> void:
	EditorInterface.get_editor_settings().set_setting(COMPUTER_SETTINGS + key.name, value)


## The editor's menu with the Export entry, or null. Godot offers no method that opens its Export window.
func _export_menu() -> PopupMenu:
	for bar in EditorInterface.get_base_control().find_children("*", "MenuBar", true, false):
		for menu in bar.get_children():
			if menu is PopupMenu and _item_of(menu, EXPORT_ITEM) >= 0:
				return menu
	return null


func _item_of(menu: PopupMenu, text: String) -> int:
	for i in menu.item_count:
		if menu.get_item_text(i) == text:
			return i
	return -1


func _on_filesystem_changed() -> void:
	project_edited.emit()
	if not _filesystem.is_scanning():
		scan_finished.emit()
