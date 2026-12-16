@tool
class_name RLEditorContext
extends RefCounted
## What every GodotRL editor view gets: the hub to the running game (live reports, commands, the launcher's state),
## the run library, navigation between the screen's pages, and the editor itself (null in headless tests: views reach
## the editor only through the methods here, which do nothing without it).

const EditorHub := preload("res://addons/godot_rl/editor/shell/editor_hub.gd")
const RunLibrary := preload("res://addons/godot_rl/editor/common/run_library.gd")

## A view asked to show the GodotRL screen, at the page of the RLScreenPage script `page` (null: as it is).
signal page_requested(page: Script)

const DEFAULT_RUNS := "user://runs"

var hub: EditorHub
var runs: RunLibrary
## The editor (EditorInterface) when the views run inside it, else null.
var editor: Object
## The scene a Train entry trains when the edited scene holds no RLAcademy; empty: the edited scene.
var training_scene := ""
## The scene the editor shows; set by tests when there is no editor.
var edited_scene := ""


func _init(hub_: EditorHub = null, runs_: RunLibrary = null, editor_: Object = null) -> void:
	hub = hub_ if hub_ != null else EditorHub.new()
	runs = runs_ if runs_ != null else RunLibrary.new(DEFAULT_RUNS)
	editor = editor_


func show_page(page: Script) -> void:
	page_requested.emit(page)


func show_screen() -> void:
	page_requested.emit(null)


## The scene the editor shows (res:// path); empty when none is open.
func edited_scene_path() -> String:
	if editor == null:
		return edited_scene
	var root: Node = editor.get_edited_scene_root()
	return root.scene_file_path if root != null else ""


## The scene a training launch runs: the chosen training scene, else the edited one.
func scene_to_train() -> String:
	return training_scene if not training_scene.is_empty() else edited_scene_path()


## Shows `object` in the Inspector (nothing without the editor).
func inspect(object: Object) -> void:
	if editor != null:
		editor.inspect_object(object)
