@tool
class_name RLModelsPage
extends RLScreenPage
## The Models page of the GodotRL screen. The list at its side lists the models in the project and the models the runs kept that
## are not in the project, with a filter. The area beside it shows the selected model as cards (every RLModelCard) under
## a header with its actions: Use for behavior..., Play in current scene, and a menu. The page scans the project when it is
## shown and reads one model's file when it is selected, never every frame.

const ModelDetails := preload("res://addons/godot_rl/editor/models/model_details.gd")
const ModelEntry := preload("res://addons/godot_rl/editor/models/model_entry.gd")
const ModelListing := preload("res://addons/godot_rl/editor/models/model_listing.gd")
const ModelRow := preload("res://addons/godot_rl/editor/models/model_row.gd")
const EditorLaunches := preload("res://addons/godot_rl/editor/common/editor_launches.gd")
const ModelUsers := preload("res://addons/godot_rl/editor/common/model_users.gd")
const RunLibrary := preload("res://addons/godot_rl/editor/common/run_library.gd")
const ProjectDependencies := preload("res://addons/godot_rl/editor/common/project_dependencies.gd")
const SectionHeader := preload("res://addons/godot_rl/editor/ui/section_header.gd")
const ViewCatalog := preload("res://addons/godot_rl/editor/shell/view_catalog.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")
const SideList := preload("res://addons/godot_rl/editor/ui/side_list.gd")

const DEFAULT_PROJECT_ROOT := "res://"
const SHOW_IN_FILESYSTEM := 0
const USE_FOR_BEHAVIOR := "Use for behavior…"
const PLAY := "Play in current scene"
const NOTHING_SELECTED := "No models yet. Train a behavior, or export a run's model into the project."
const FROM_RUNS_HINT := "Models from runs are copied into the project with Export… on the run."
const PLAY_NEEDS_PROJECT_MODEL := "Add the model to the project first (Use for behavior…)."
const PLAY_NEEDS_SCENE := "Open a scene to play it."
const PLAY_NEEDS_USE := "The current scene does not play this model. Use it for a behavior in the scene first."
const PLAY_WHILE_BUSY := "A run is in progress."
const PLAY_NEEDS_LAUNCHER := "Playing a scene from here needs the .NET editor."

## The folder the page scans for models and what uses them.
static var project_root := DEFAULT_PROJECT_ROOT
var listing: ModelListing
var rows: Array[ModelRow] = []
var cards: Array[RLModelCard] = []
var details: ModelDetails
var filter: LineEdit
var name_label: Label
var path_label: Label
var use_button: Button
var play_button: Button
var more_button: MenuButton
var problem_label: Label
var empty_label: Label
var selected: ModelEntry
## The models list beside the selected model's cards.
var list_column: Control

var _context: RLEditorContext
var _dependencies: ProjectDependencies
var _project_header: SectionHeader
var _runs_header: SectionHeader
var _project_list: VBoxContainer
var _runs_list: VBoxContainer
var _group := ButtonGroup.new()
var _detail: VBoxContainer
var _is_shown := false


func title() -> String:
	return "Models"


func order() -> int:
	return 20


func _build_list(context: RLEditorContext) -> Control:
	_context = context
	var column := VBoxContainer.new()
	filter = LineEdit.new()
	filter.placeholder_text = "Filter models…"
	filter.clear_button_enabled = true
	filter.text_changed.connect(func(_text: String) -> void: _apply_filter())
	column.add_child(filter)
	var scroll := ScrollContainer.new()
	scroll.size_flags_vertical = Control.SIZE_EXPAND_FILL
	scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	var lists := VBoxContainer.new()
	lists.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_project_header = SectionHeader.new("In the project")
	_runs_header = SectionHeader.new("From runs (not in the project)")
	_project_list = VBoxContainer.new()
	_runs_list = VBoxContainer.new()
	for part in [_project_header, _project_list, _runs_header, _runs_list]:
		lists.add_child(part)
	scroll.add_child(lists)
	column.add_child(scroll)
	var hint := Label.new()
	hint.text = FROM_RUNS_HINT
	hint.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	column.add_child(hint)
	return column


func build(context: RLEditorContext) -> Control:
	_context = context
	list_column = _build_list(context)
	var page := VBoxContainer.new()
	page.add_child(_build_header())
	empty_label = Label.new()
	empty_label.text = NOTHING_SELECTED
	empty_label.size_flags_vertical = Control.SIZE_EXPAND_FILL
	empty_label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	empty_label.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
	page.add_child(empty_label)
	problem_label = Label.new()
	problem_label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	page.add_child(problem_label)
	var scroll := ScrollContainer.new()
	scroll.size_flags_vertical = Control.SIZE_EXPAND_FILL
	scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	_detail = VBoxContainer.new()
	_detail.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_build_cards(context)
	scroll.add_child(_detail)
	page.add_child(scroll)
	context.hub.launch_changed.connect(_on_launch_changed)
	_show_selection()
	var area := HBoxContainer.new()
	list_column.theme_changed.connect(func() -> void:
		list_column.custom_minimum_size.x = RLTheme.font_size(list_column) * SideList.OPEN_WIDTH_EM)
	area.add_child(list_column)
	page.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	area.add_child(page)
	return area


func shown() -> void:
	_is_shown = true
	refresh()


func hidden() -> void:
	_is_shown = false


## Scans the project and the runs again (the page reads the runs folder itself, so it never changes the library
## other pages hold) and keeps the selection when its model is still there.
func refresh() -> void:
	var runs: RunLibrary = _context.runs.copy()
	runs.refresh()
	_dependencies = ProjectDependencies.scan(project_root)
	listing = ModelListing.read(project_root, runs, _dependencies)
	var kept := selected.path if selected != null else ""
	_fill(_project_list, listing.project)
	_fill(_runs_list, listing.from_runs)
	_apply_filter()
	var entry := listing.entry_at(kept)
	if entry == null and not rows.is_empty():
		entry = listing.all()[0]
	select(entry)


## Shows the model at `entry` (null: none).
func select(entry: ModelEntry) -> void:
	selected = entry
	details = null
	problem_label.text = ""
	if entry != null:
		var problems: Array[RLDiagnostic] = []
		details = ModelDetails.read(entry, _dependencies, problems)
		if details == null:
			problem_label.text = "\n".join(problems.map(func(p: RLDiagnostic) -> String: return p.format()))
	for row in rows:
		row.set_pressed_no_signal(entry != null and row.get_meta(&"path", "") == entry.path)
	_show_selection()


func _build_header() -> Control:
	var bar := PanelContainer.new()
	var row := HBoxContainer.new()
	bar.add_child(row)
	name_label = Label.new()
	path_label = Label.new()
	use_button = Button.new()
	play_button = Button.new()
	more_button = MenuButton.new()
	name_label.theme_changed.connect(_style_header)
	row.add_child(name_label)
	path_label.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	path_label.mouse_filter = Control.MOUSE_FILTER_STOP
	path_label.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	row.add_child(path_label)
	use_button.text = USE_FOR_BEHAVIOR
	use_button.pressed.connect(_use_for_behavior)
	row.add_child(use_button)
	play_button.text = PLAY
	play_button.pressed.connect(_play)
	row.add_child(play_button)
	more_button.text = "⋯"
	more_button.tooltip_text = "More actions"
	var menu := more_button.get_popup()
	menu.add_item("Show in FileSystem", SHOW_IN_FILESYSTEM)
	menu.id_pressed.connect(_more)
	row.add_child(more_button)
	return bar


func _style_header() -> void:
	var bold := RLTheme.bold_font(name_label)
	if name_label.get_theme_font(&"font") != bold:
		name_label.add_theme_font_override(&"font", bold)
	var dim := RLTheme.dim_text(path_label)
	if path_label.get_theme_color(&"font_color") != dim:
		path_label.add_theme_color_override(&"font_color", dim)


func _build_cards(context: RLEditorContext) -> void:
	var rows_of_cards := {}
	for view in ViewCatalog.create(RLModelCard, context):
		var card: RLModelCard = view
		cards.append(card)
		var row_cards: Array = rows_of_cards.get_or_add(card.row(), [])
		row_cards.append(card)
	var numbers := rows_of_cards.keys()
	numbers.sort()
	for number in numbers:
		var line := HBoxContainer.new()
		for card: RLModelCard in rows_of_cards[number]:
			line.add_child(card.build(context))
		_detail.add_child(line)


func _fill(list: VBoxContainer, entries: Array[ModelEntry]) -> void:
	for row in list.get_children():
		rows.erase(row)
		list.remove_child(row)
		row.queue_free()
	for entry in entries:
		var row := ModelRow.new()
		row.button_group = _group
		list.add_child(row)
		row.set_model(entry.list_title, entry.detail)
		row.tooltip_text = entry.tooltip
		row.set_meta(&"path", entry.path)
		if not entry.is_in_project():
			row.show_run_colour(entry.color_index)
		row.pressed.connect(func() -> void: select(entry))
		rows.append(row)
	_project_header.visible = not listing.project.is_empty()
	_runs_header.visible = not listing.from_runs.is_empty()


func _apply_filter() -> void:
	for row in rows:
		row.visible = filter.text.is_empty() or row.name_label.text.containsn(filter.text)


func _show_selection() -> void:
	var has_model := details != null
	empty_label.visible = selected == null
	problem_label.visible = selected != null and details == null
	_detail.visible = has_model
	name_label.text = selected.title if selected != null else ""
	path_label.text = selected.location if selected != null else ""
	path_label.tooltip_text = ProjectSettings.globalize_path(selected.path.get_base_dir()) if selected != null else ""
	for card in cards:
		if has_model:
			card.show_model(details)
	_update_buttons()


## A run started or ended: the run models change, so the lists are read again while the page is on screen.
func _on_launch_changed() -> void:
	if _is_shown:
		refresh()
	else:
		_update_buttons()


func _update_buttons() -> void:
	var has_model := details != null
	use_button.disabled = not has_model
	more_button.disabled = not has_model
	more_button.get_popup().set_item_disabled(SHOW_IN_FILESYSTEM, not has_model or not selected.is_in_project() or not _context.has_filesystem_dock())
	var reason := _play_blocker()
	play_button.disabled = not has_model or not reason.is_empty()
	play_button.tooltip_text = reason


## Why Play in current scene is unavailable; empty when it is available.
func _play_blocker() -> String:
	if details == null:
		return ""
	if not EditorLaunches.is_available():
		return PLAY_NEEDS_LAUNCHER
	if not selected.is_in_project():
		return PLAY_NEEDS_PROJECT_MODEL
	var scene := _context.edited_scene_path()
	if scene.is_empty():
		return PLAY_NEEDS_SCENE
	if not ModelUsers.scene_plays(selected.path, scene, _dependencies):
		return PLAY_NEEDS_USE
	if _context.hub.is_busy():
		return PLAY_WHILE_BUSY
	return ""


func _use_for_behavior() -> void:
	if selected.is_in_project():
		var dialog := RLExportModelDialog.open_for_project_model(_context, selected.path, details.info.origin_behavior, project_root)
		dialog.exported.connect(func(_plan: RefCounted) -> void: refresh())
	else:
		var dialog := RLExportModelDialog.open_for_run(_context, selected.run, selected.run_model, project_root)
		dialog.exported.connect(func(_plan: RefCounted) -> void: refresh())


func _play() -> void:
	EditorLaunches.preview(_context, _context.edited_scene_path())


func _more(id: int) -> void:
	if id == SHOW_IN_FILESYSTEM:
		_context.show_in_filesystem(selected.path)
