@tool
class_name RLModelsPage
extends RLScreenPage
## The Models page of the GodotRL screen. The side list lists the models in the project and the models the runs kept that
## are not in the project, with a filter; it collapses to a rail (and stays so for this user). The model view beside it
## shows the selected model: its header with the model's actions over its tabs (every RLModelTab, Details first). The
## page scans the project (context.project_root) when it is shown, and again when an action changed files on disk
## (context.files_changed), and reads one model's file when it is selected, never every frame. context.show_model()
## selects a model, at a tab and a target of that tab.

const RLModelDetails := preload("res://addons/godot_rl/editor/models/model_details.gd")
const RLModelEntry := preload("res://addons/godot_rl/editor/models/model_entry.gd")
const RLModelListing := preload("res://addons/godot_rl/editor/models/model_listing.gd")
const RLModelView := preload("res://addons/godot_rl/editor/models/model_view.gd")
const RLRunLibrary := preload("res://addons/godot_rl/editor/common/run_library.gd")
const RLProjectDependencies := preload("res://addons/godot_rl/editor/common/project_dependencies.gd")
const RLSideList := preload("res://addons/godot_rl/editor/ui/side_list.gd")
const RLSideListRow := preload("res://addons/godot_rl/editor/ui/side_list_row.gd")
const RLSideListGroup := preload("res://addons/godot_rl/editor/ui/side_list_group.gd")
const RefreshToolbar := preload("res://addons/godot_rl/editor/ui/refresh_toolbar.gd")
const RLIconButton := preload("res://addons/godot_rl/editor/ui/icon_button.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

const FILTER_PLACEHOLDER := "Filter models"
const PROJECT_TITLE := "In the project"
const RUNS_TITLE := "From runs"
const RUNS_HINT := "not in the project"
const FROM_RUNS_HINT := "Models from runs are copied into the project with Use Model… on the run."
const COLLAPSE_TOOLTIP := "Collapse the model list"
const EXPAND_TOOLTIP := "Open the model list"
const REFRESH_TOOLTIP := "Scan the project and the runs for models again"

## Whether this user collapsed the model list to its rail.
static var list_collapsed := RLUiStateKey.new(&"models/list_collapsed", false)

var listing: RLModelListing
var details: RLModelDetails
var selected: RLModelEntry
var side_list: RLSideList
var view: RLModelView
var refresh_button: RLIconButton

var _context: RLEditorContext
var _dependencies: RLProjectDependencies
var _is_shown := false


func title() -> String:
	return "Models"


func order() -> int:
	return 20


func icon_name() -> StringName:
	return &"Object"


func build(context: RLEditorContext) -> Control:
	_context = context
	side_list = RLSideList.new()
	side_list.remember_collapsed(context.editor, list_collapsed)
	side_list.filter.placeholder_text = FILTER_PLACEHOLDER
	side_list.collapse_tooltip = COLLAPSE_TOOLTIP
	side_list.expand_tooltip = EXPAND_TOOLTIP
	side_list.row_selected.connect(func(row: RLSideListRow) -> void: select(row.item))
	side_list.theme_applied.connect(_update_rows)
	view = RLModelView.new(context)
	view.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	context.files_changed.connect(_on_files_changed)
	context.model_requested.connect(show_model)
	context.hub.launch_changed.connect(_on_launch_changed)
	var area := HBoxContainer.new()
	area.add_child(side_list)
	area.add_child(VSeparator.new())
	area.add_child(view)
	return area


func build_toolbar(_context_: RLEditorContext) -> Control:
	var bar := RefreshToolbar.new(REFRESH_TOOLTIP, refresh)
	refresh_button = bar.refresh_button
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
	var runs: RLRunLibrary = _context.runs.copy()
	runs.refresh()
	_dependencies = RLProjectDependencies.scan(_context.project_root)
	listing = RLModelListing.read(_context.project_root, runs, _dependencies)
	var kept := selected.path if selected != null else ""
	_rebuild_list()
	var entry := listing.entry_at(kept)
	if entry == null and not listing.all().is_empty():
		entry = listing.all()[0]
	select(entry)


## Shows the model at `entry` (null: none).
func select(entry: RLModelEntry) -> void:
	selected = entry
	details = null
	var problems: Array[RLDiagnostic] = []
	if entry != null:
		details = RLModelDetails.read(entry, _dependencies, problems)
	side_list.select_item(entry)
	view.show_model(entry, details, problems)


## Selects the model file at `path` and makes this page the screen's (the models are read again first), at its tab of
## script `tab` (null: the tab on screen), which brings `target` forward (null: nothing).
func show_model(path: String, tab: Script = null, target: Variant = null) -> void:
	refresh()
	var entry := listing.entry_at(path)
	if entry == null:
		return
	select(entry)
	_context.show_page(get_script())
	view.open(tab, target)


## The row of `entry`, or null.
func row_of(entry: RLModelEntry) -> RLSideListRow:
	return side_list.row_of_item(entry)


func _rebuild_list() -> void:
	var groups: Array[RLSideListGroup] = []
	if not listing.project.is_empty():
		groups.append(_group(RLSideListGroup.new(PROJECT_TITLE), listing.project))
	if not listing.from_runs.is_empty():
		groups.append(_group(RLSideListGroup.new(RUNS_TITLE, RUNS_HINT), listing.from_runs))
	side_list.set_groups(groups)
	side_list.set_footer(FROM_RUNS_HINT if not listing.from_runs.is_empty() else "")


func _group(group: RLSideListGroup, entries: Array[RLModelEntry]) -> RLSideListGroup:
	for entry in entries:
		var row := RLSideListRow.new(entry)
		_fill(row, entry)
		group.rows.append(row)
	return group


func _fill(row: RLSideListRow, entry: RLModelEntry) -> void:
	row.text = entry.list_title
	row.detail = entry.detail
	row.tooltip = entry.tooltip
	row.keywords = entry.title
	if not entry.is_in_project():
		row.with_swatch(RLTheme.run(side_list, entry.color_index), true, false)


func _update_rows() -> void:
	for row in side_list.rows:
		_fill(row, row.item)
	side_list.refresh_rows()


## An action changed files on disk: the lists are read again while the page is on screen, else when it comes back.
func _on_files_changed() -> void:
	if _is_shown:
		refresh()


## A run started or ended: the run models change, so the lists are read again while the page is on screen.
func _on_launch_changed() -> void:
	if _is_shown:
		refresh()
	else:
		view.header.refresh_actions()
