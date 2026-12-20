@tool
extends "res://addons/godot_rl/editor/ui/view_header.gd"
## The one row over the model view (a ViewHeader): the chosen model's name, the folder it is in (dim, the whole path in
## the tooltip), and the model's actions as one group: Use for behavior…, Play in current scene and a "⋯" menu. Play
## says in its tooltip why it is disabled. Preloaded, no class_name.

const ModelDetails := preload("res://addons/godot_rl/editor/models/model_details.gd")
const ModelEntry := preload("res://addons/godot_rl/editor/models/model_entry.gd")
const EditorLaunches := preload("res://addons/godot_rl/editor/common/editor_launches.gd")
const ModelUsers := preload("res://addons/godot_rl/editor/common/model_users.gd")
const ProjectDependencies := preload("res://addons/godot_rl/editor/common/project_dependencies.gd")

## An action changed what is on disk: the lists are to be read again.
signal models_changed()

const SHOW_IN_FILESYSTEM := 0
const USE_FOR_BEHAVIOR := "Use for behavior…"
const PLAY := "Play in current scene"
const MENU_TEXT := "⋯"
const MENU_TOOLTIP := "More actions"
const PLAY_NEEDS_PROJECT_MODEL := "Add the model to the project first (Use for behavior…)."
const PLAY_NEEDS_SCENE := "Open a scene to play it."
const PLAY_NEEDS_USE := "The current scene does not play this model. Use it for a behavior in the scene first."
const PLAY_WHILE_BUSY := "A run is in progress."
const PLAY_NEEDS_LAUNCHER := "Playing a scene from here needs the .NET editor."

var use_button := Button.new()
var play_button := Button.new()
var more_button := MenuButton.new()

var _context: RLEditorContext
var _project_root: String
var _entry: ModelEntry
var _details: ModelDetails
var _dependencies: ProjectDependencies


func _init(context: RLEditorContext, project_root: String) -> void:
	super()
	_context = context
	_project_root = project_root
	var actions := add_group()
	use_button.text = USE_FOR_BEHAVIOR
	use_button.pressed.connect(_use_for_behavior)
	actions.add_child(use_button)
	play_button.text = PLAY
	play_button.pressed.connect(_play)
	actions.add_child(play_button)
	more_button.text = MENU_TEXT
	more_button.tooltip_text = MENU_TOOLTIP
	var menu := more_button.get_popup()
	menu.add_item("Show in FileSystem", SHOW_IN_FILESYSTEM)
	menu.id_pressed.connect(_more)
	actions.add_child(more_button)
	show_model(null, null, null)


## Shows `entry` (null: none) with its `details` (null: none, or its file could not be read) and what the project
## holds (`dependencies`, for Play).
func show_model(entry: ModelEntry, details: ModelDetails, dependencies: ProjectDependencies) -> void:
	_entry = entry
	_details = details
	_dependencies = dependencies
	set_title(entry.title if entry != null else "")
	set_detail(entry.location if entry != null else "", _folder_tooltip(entry))
	refresh_actions()


## Asks again which actions are available (a run started or ended, the scene changed).
func refresh_actions() -> void:
	var has_model := _details != null
	use_button.disabled = not has_model
	more_button.disabled = not has_model
	more_button.get_popup().set_item_disabled(SHOW_IN_FILESYSTEM, not has_model or not _entry.is_in_project() or not _context.has_filesystem_dock())
	var reason := _play_blocker()
	play_button.disabled = not has_model or not reason.is_empty()
	play_button.tooltip_text = reason


## The folder as shown and, where it differs, the whole path on disk.
static func _folder_tooltip(entry: ModelEntry) -> String:
	if entry == null:
		return ""
	var folder := ProjectSettings.globalize_path(entry.path.get_base_dir())
	return entry.location if folder == entry.location else "%s\n%s" % [entry.location, folder]


## Why Play in current scene is unavailable; empty when it is available.
func _play_blocker() -> String:
	if _details == null:
		return ""
	if not EditorLaunches.is_available():
		return PLAY_NEEDS_LAUNCHER
	if not _entry.is_in_project():
		return PLAY_NEEDS_PROJECT_MODEL
	var scene := _context.edited_scene_path()
	if scene.is_empty():
		return PLAY_NEEDS_SCENE
	if not ModelUsers.scene_plays(_entry.path, scene, _dependencies):
		return PLAY_NEEDS_USE
	if _context.hub.is_busy():
		return PLAY_WHILE_BUSY
	return ""


func _use_for_behavior() -> void:
	var dialog: RLUseModelDialog
	if _entry.is_in_project():
		dialog = RLUseModelDialog.open_for_project_model(_context, _entry.path, _details.info.origin_behavior, _project_root)
	else:
		dialog = RLUseModelDialog.open_for_run(_context, _entry.run, _entry.run_model, _project_root)
	dialog.performed.connect(func(_plan: RefCounted) -> void: models_changed.emit())


func _play() -> void:
	EditorLaunches.preview(_context, _context.edited_scene_path())


func _more(id: int) -> void:
	if id == SHOW_IN_FILESYSTEM:
		_context.show_in_filesystem(_entry.path)

