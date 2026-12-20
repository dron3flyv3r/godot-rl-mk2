@tool
class_name RLModelsPage
extends RLScreenPage
## The Models page of the GodotRL screen. The side list lists the models in the project and the models the runs kept that
## are not in the project, with a filter; it collapses to a rail (and stays so for this user). The model view beside it
## shows the selected model: its header with the model's actions over its tabs (every RLModelTab, Details first). The
## page scans the project when it is shown and reads one model's file when it is selected, never every frame.

const ModelDetails := preload("res://addons/godot_rl/editor/models/model_details.gd")
const ModelEntry := preload("res://addons/godot_rl/editor/models/model_entry.gd")
const ModelListing := preload("res://addons/godot_rl/editor/models/model_listing.gd")
const ModelView := preload("res://addons/godot_rl/editor/models/model_view.gd")
const RunLibrary := preload("res://addons/godot_rl/editor/common/run_library.gd")
const ProjectDependencies := preload("res://addons/godot_rl/editor/common/project_dependencies.gd")
const SideList := preload("res://addons/godot_rl/editor/ui/side_list.gd")
const SideListRow := preload("res://addons/godot_rl/editor/ui/side_list_row.gd")
const SideListGroup := preload("res://addons/godot_rl/editor/ui/side_list_group.gd")
const IconButton := preload("res://addons/godot_rl/editor/ui/icon_button.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

const DEFAULT_PROJECT_ROOT := "res://"
const FILTER_PLACEHOLDER := "Filter models"
const PROJECT_TITLE := "In the project"
const RUNS_TITLE := "From runs"
const RUNS_HINT := "not in the project"
const FROM_RUNS_HINT := "Models from runs are copied into the project with Export… on the run."
const COLLAPSE_TOOLTIP := "Collapse the model list"
const EXPAND_TOOLTIP := "Open the model list"
const REFRESH_ICON := &"Reload"
const REFRESH_TEXT := "Refresh"
const REFRESH_TOOLTIP := "Scan the project and the runs for models again"

## Whether this user collapsed the model list to its rail.
static var list_collapsed := RLUiStateKey.new(&"models/list_collapsed", false)
## The folder the page scans for models and what uses them.
static var project_root := DEFAULT_PROJECT_ROOT

var listing: ModelListing
var details: ModelDetails
var selected: ModelEntry
var side_list: SideList
var view: ModelView
var refresh_button: IconButton

var _context: RLEditorContext
var _dependencies: ProjectDependencies
var _is_shown := false


func title() -> String:
	return "Models"


func order() -> int:
	return 20


func icon_name() -> StringName:
	return &"Object"


func build(context: RLEditorContext) -> Control:
	_context = context
	side_list = SideList.new()
	side_list.set_collapsed(context.editor.project_state(list_collapsed))
	side_list.collapsed_changed.connect(func(collapsed: bool) -> void:
		context.editor.set_project_state(list_collapsed, collapsed))
	side_list.filter.placeholder_text = FILTER_PLACEHOLDER
	side_list.collapse_tooltip = COLLAPSE_TOOLTIP
	side_list.expand_tooltip = EXPAND_TOOLTIP
	side_list.row_selected.connect(func(row: SideListRow) -> void: select(row.item))
	side_list.row_toggled.connect(func(row: SideListRow) -> void:
		row.toggled = true
		side_list.refresh_rows())
	side_list.theme_applied.connect(_update_rows)
	view = ModelView.new(context, project_root)
	view.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	view.models_changed.connect(refresh)
	context.hub.launch_changed.connect(_on_launch_changed)
	var area := HBoxContainer.new()
	area.add_child(side_list)
	area.add_child(VSeparator.new())
	area.add_child(view)
	return area


func build_toolbar(_context_: RLEditorContext) -> Control:
	var bar := HBoxContainer.new()
	bar.alignment = BoxContainer.ALIGNMENT_END
	refresh_button = IconButton.new(REFRESH_ICON, REFRESH_TEXT, REFRESH_TOOLTIP)
	refresh_button.pressed.connect(refresh)
	bar.add_child(refresh_button)
	return bar


func shown() -> void:
	_is_shown = true
	view.set_active(true)
	refresh()


func hidden() -> void:
	_is_shown = false
	view.set_active(false)


## Scans the project and the runs again (the page reads the runs folder itself, so it never changes the library
## other pages hold) and keeps the selection when its model is still there.
func refresh() -> void:
	var runs: RunLibrary = _context.runs.copy()
	runs.refresh()
	_dependencies = ProjectDependencies.scan(project_root)
	listing = ModelListing.read(project_root, runs, _dependencies)
	var kept := selected.path if selected != null else ""
	_rebuild_list()
	var entry := listing.entry_at(kept)
	if entry == null and not listing.all().is_empty():
		entry = listing.all()[0]
	select(entry)


## Shows the model at `entry` (null: none).
func select(entry: ModelEntry) -> void:
	selected = entry
	details = null
	var problems: Array[RLDiagnostic] = []
	if entry != null:
		details = ModelDetails.read(entry, _dependencies, problems)
	side_list.select_item(entry)
	view.show_model(entry, details, _dependencies, problems)


## The row of `entry`, or null.
func row_of(entry: ModelEntry) -> SideListRow:
	return side_list.row_of_item(entry)


func _rebuild_list() -> void:
	var groups: Array[SideListGroup] = []
	if not listing.project.is_empty():
		groups.append(_group(SideListGroup.new(PROJECT_TITLE), listing.project))
	if not listing.from_runs.is_empty():
		groups.append(_group(SideListGroup.new(RUNS_TITLE, RUNS_HINT), listing.from_runs))
	side_list.set_groups(groups)
	side_list.set_footer(FROM_RUNS_HINT if not listing.from_runs.is_empty() else "")


func _group(group: SideListGroup, entries: Array[ModelEntry]) -> SideListGroup:
	for entry in entries:
		var row := SideListRow.new(entry)
		_fill(row, entry)
		group.rows.append(row)
	return group


func _fill(row: SideListRow, entry: ModelEntry) -> void:
	row.text = entry.list_title
	row.detail = entry.detail
	row.tooltip = entry.tooltip
	row.keywords = entry.title
	if not entry.is_in_project():
		row.with_swatch(RLTheme.run(side_list, entry.color_index))


func _update_rows() -> void:
	for row in side_list.rows:
		_fill(row, row.item)
	side_list.refresh_rows()


## A run started or ended: the run models change, so the lists are read again while the page is on screen.
func _on_launch_changed() -> void:
	if _is_shown:
		refresh()
	else:
		view.header.refresh_actions()
