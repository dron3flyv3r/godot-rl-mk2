@tool
extends "res://addons/godot_rl/editor/ui/view_header.gd"
## The one row over the model view (a ViewHeader): the chosen model's name, the folder it is in (dim, the whole path in
## the tooltip), and the model's actions as one group: an ActionBar of every RLModelAction (Use for behavior…, Play in
## current scene, and Show in FileSystem in its "⋯" menu). Preloaded, no class_name.

const ModelDetails := preload("res://addons/godot_rl/editor/models/model_details.gd")
const ModelEntry := preload("res://addons/godot_rl/editor/models/model_entry.gd")
const ViewCatalog := preload("res://addons/godot_rl/editor/shell/view_catalog.gd")
const ActionBar := preload("res://addons/godot_rl/editor/ui/action_bar.gd")

var actions: ActionBar


func _init(context: RLEditorContext) -> void:
	super()
	var found: Array[RLAction] = []
	for view in ViewCatalog.create(RLModelAction, context):
		found.append(view as RLModelAction)
	actions = ActionBar.new(context, found)
	add_group().add_child(actions)
	show_model(null, null)


## Shows `entry` (null: none) with its `details` (null: none, or its file could not be read: no action applies).
func show_model(entry: ModelEntry, details: ModelDetails) -> void:
	set_title(entry.title if entry != null else "")
	set_detail(entry.location if entry != null else "", _folder_tooltip(entry))
	actions.show_subject(details)


## Asks the actions again whether they apply (a run started or ended, the scene changed).
func refresh_actions() -> void:
	actions.refresh()


## The folder as shown and, where it differs, the whole path on disk.
static func _folder_tooltip(entry: ModelEntry) -> String:
	if entry == null:
		return ""
	var folder := ProjectSettings.globalize_path(entry.path.get_base_dir())
	return entry.location if folder == entry.location else "%s\n%s" % [entry.location, folder]
