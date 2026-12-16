@tool
extends VBoxContainer
## The right side of the Runs page: the chosen run's name, behavior, date and status; the actions on it (every
## RLRunAction, as buttons and in the "..." menu); what it reached, how it was set up and the files it kept; and the
## values under the pointer while it is over a chart. Rows are made once and only their text changes, so a live run's
## numbers move without rebuilding anything. Preloaded, no class_name.

const RunSet := preload("res://addons/godot_rl/editor/runs/run_set.gd")
const RunEntry := preload("res://addons/godot_rl/editor/runs/run_entry.gd")
const RunText := preload("res://addons/godot_rl/editor/runs/run_text.gd")
const RunFolder := preload("res://addons/godot_rl/editor/common/run_folder.gd")
const RunModel := preload("res://addons/godot_rl/editor/common/run_model.gd")
const ValueGrid := preload("res://addons/godot_rl/editor/ui/value_grid.gd")
const HoverReadout := preload("res://addons/godot_rl/editor/runs/hover_readout.gd")
const NetworkSummary := preload("res://addons/godot_rl/editor/runs/network_summary.gd")
const ProjectModels := preload("res://addons/godot_rl/editor/runs/project_models.gd")
const ViewCatalog := preload("res://addons/godot_rl/editor/shell/view_catalog.gd")
const ChartMath := preload("res://addons/godot_rl/editor/ui/chart/chart_math.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

## An action changed what is on disk: the runs are to be read again.
signal runs_changed()

## The details' width in font sizes.
const WIDTH_EM := 21
const MENU_TEXT := "⋯"
const NOT_USED := "not assigned yet"
const UNKNOWN := "-"

var name_label := Label.new()
var subtitle_label := Label.new()
var buttons: Array[Button] = []
var menu := MenuButton.new()
var results := ValueGrid.new()
var setup := ValueGrid.new()
var files := ValueGrid.new()
var readout := HoverReadout.new()
## The project folder the "Used by" scan reads.
var project_root := "res://"

var actions: Array[RLRunAction] = []
var _button_actions: Array[RLRunAction] = []
var _menu_actions: Array[RLRunAction] = []
var _context: RLEditorContext
var _set: RunSet
var _network_of := {}
var _used_by_of := {}
var _filled_while_running := false


func _init(set_: RunSet, context: RLEditorContext) -> void:
	_set = set_
	_context = context
	name_label.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	add_child(name_label)
	subtitle_label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	add_child(subtitle_label)
	var action_row := HFlowContainer.new()
	add_child(action_row)
	for view in ViewCatalog.create(RLRunAction, context):
		var action: RLRunAction = view
		actions.append(action)
		action.runs_changed.connect(runs_changed.emit)
		if action.in_menu():
			_menu_actions.append(action)
		else:
			_button_actions.append(action)
			var button := Button.new()
			button.text = action.title()
			button.pressed.connect(_activate.bind(action))
			buttons.append(button)
			action_row.add_child(button)
	if not _menu_actions.is_empty():
		menu.text = MENU_TEXT
		menu.tooltip_text = "More actions"
		menu.about_to_popup.connect(_fill_menu)
		menu.get_popup().id_pressed.connect(func(id: int) -> void: _activate(_menu_actions[id]))
		action_row.add_child(menu)
	add_child(results)
	add_child(HSeparator.new())
	add_child(setup)
	add_child(HSeparator.new())
	add_child(files)
	var spacer := Control.new()
	spacer.size_flags_vertical = Control.SIZE_EXPAND_FILL
	add_child(spacer)
	add_child(readout)
	_set.selection_changed.connect(show_selected)
	_set.live_updated.connect(_on_live_updated)
	_set.list_changed.connect(show_selected)
	context.hub.launch_changed.connect(func() -> void: _update_actions(_set.selected))
	show_selected()


## The details of the selected run; of nothing when no run is chosen.
func show_selected() -> void:
	var entry := _set.selected
	_filled_while_running = entry != null and entry.run.is_running()
	if entry == null:
		name_label.text = "No run selected"
		subtitle_label.text = "Train a scene and its runs appear here."
		for grid in [results, setup, files]:
			grid.clear_rows()
		_update_actions(null)
		return
	_fill_header(entry)
	_fill_results(entry)
	_fill_setup(entry)
	_fill_files(entry)
	_update_actions(entry)
	_fill_used_by.call_deferred(entry)


## The button the action `action_title` made, or null.
func button_for(action_title: String) -> Button:
	for i in _button_actions.size():
		if _button_actions[i].title() == action_title:
			return buttons[i]
	return null


func menu_titles() -> PackedStringArray:
	var titles := PackedStringArray()
	for action in _menu_actions:
		titles.append(action.title())
	return titles


## Chooses the menu entry `action_title` as a click would.
func choose_menu_entry(action_title: String) -> void:
	for action in _menu_actions:
		if action.title() == action_title:
			_activate(action)


## The Used by row is filled when the project was walked; tests wait for it.
func used_by_text() -> String:
	return files.value_of("Used by")


func _on_live_updated() -> void:
	var entry := _set.selected
	if entry == null or not (entry.run.is_running() or _filled_while_running):
		return
	_filled_while_running = entry.run.is_running()
	_fill_header(entry)
	_fill_results(entry)
	_fill_files(entry)
	_update_actions(entry)


func _fill_header(entry: RunEntry) -> void:
	name_label.text = entry.name()
	var parts: Array[String] = [entry.run.behavior]
	var started := RunText.local_time(entry.description().started)
	if not started.is_empty():
		parts.append(started)
	parts.append(status_text(entry))
	subtitle_label.text = " · ".join(parts)


## "training", "finished", "stopped", "failed", or "interrupted" for a run that stopped writing.
static func status_text(entry: RunEntry) -> String:
	if entry.is_interrupted():
		return "interrupted"
	if entry.is_live():
		return "training"
	return String(RunFolder.RunStatus.find_key(entry.run.status)).to_lower()


func _fill_results(entry: RunEntry) -> void:
	var progress := entry.progress()
	var live := entry.is_live()
	results.set_value("Steps", RunText.count(progress.steps) if progress.budget == null
			else "%s / %s" % [RunText.count(progress.steps), RunText.count(int(progress.budget))])
	results.set_value("Duration", RunText.duration(progress.elapsed_seconds))
	var reward := _reward_text(progress.reward)
	results.set_value("Final reward", reward + (" (so far)" if live and progress.reward != null else ""))
	var best := _reward_text(progress.best_reward)
	if progress.best_reward != null:
		if progress.best_step != null:
			best += " at %s" % ChartMath.steps_label(float(progress.best_step))
		if FileAccess.file_exists(entry.run.of(RunFolder.BEST)):
			best += " (kept)"
	results.set_value("Best reward", best)
	results.set_value("Episodes", RunText.count(progress.episodes))
	if progress.lessons > 0 and progress.lesson != null:
		var last := int(progress.lesson) + 1 == progress.lessons
		results.set_value("Lesson", "%d of %d%s" % [int(progress.lesson) + 1, progress.lessons, " (final)" if last and not live else ""])
	else:
		results.remove_row("Lesson")


func _fill_setup(entry: RunEntry) -> void:
	var description := entry.description()
	var settings := description.algorithm_settings
	_set_or_remove(setup, "Algorithm", description.algorithm_label)
	var optimizer: Variant = settings.get("optimizer")
	var optimizer_text := ""
	var learning_rate := ""
	if optimizer is Dictionary:
		optimizer_text = String(optimizer.get("kind", "")).capitalize()
		if optimizer.has("epsilon") and not optimizer_text.is_empty():
			optimizer_text += " · eps %s" % RunText.number(optimizer["epsilon"])
		learning_rate = RunText.schedule(optimizer.get("learning_rate"))
	_set_or_remove(setup, "Optimizer", optimizer_text)
	_set_or_remove(setup, "Learning rate", learning_rate)
	var per_update := ""
	if settings.has("steps_per_update"):
		per_update = RunText.count(int(settings["steps_per_update"]))
		if settings.has("epochs"):
			per_update += " × %d epochs" % int(settings["epochs"])
	_set_or_remove(setup, "Steps / update", per_update)
	_set_or_remove(setup, "Network", _network_text(entry))
	setup.set_value("Seed", str(description.seed) if description.seed != null else UNKNOWN)


func _fill_files(entry: RunEntry) -> void:
	var run := entry.run
	_set_or_remove(files, "Model", _file_text(run.of(RunFolder.MODEL)))
	_set_or_remove(files, "Best model", _file_text(run.of(RunFolder.BEST)))
	var per_lesson: Array[String] = []
	for model in run.models():
		if model.kind == RunModel.ModelKind.BEST_OF_LESSON:
			per_lesson.append(model.path.get_file().get_basename())
	var lesson_models := ""
	if per_lesson.size() == 1:
		lesson_models = per_lesson[0]
	elif per_lesson.size() > 1:
		lesson_models = "%s…%s" % [per_lesson[0], _trailing_number(per_lesson[-1])]
	_set_or_remove(files, "Lesson models", lesson_models)
	var checkpoints := run.checkpoints().size()
	_set_or_remove(files, "Checkpoints", str(checkpoints) if checkpoints > 0 else "")
	if not files.has_row("Used by"):
		files.set_value("Used by", NOT_USED)


## What the project uses of the run (its models copied in and the scenes that use them), found when the run is chosen.
func _fill_used_by(entry: RunEntry) -> void:
	if entry != _set.selected or not is_inside_tree():
		return
	if entry.is_live():
		files.set_value("Used by", NOT_USED)
		return
	var cache_key := project_root + entry.key()
	var users: PackedStringArray = _used_by_of.get(cache_key, PackedStringArray())
	if not _used_by_of.has(cache_key):
		users = ProjectModels.users_of(entry.run, project_root)
		_used_by_of[cache_key] = users
	files.set_value("Used by", ", ".join(Array(users).map(func(path: String) -> String: return path.get_file())) if not users.is_empty() else NOT_USED)


func _network_text(entry: RunEntry) -> String:
	if not _network_of.has(entry.key()):
		var model := entry.run.of(RunFolder.MODEL)
		if not FileAccess.file_exists(model):
			return ""
		_network_of[entry.key()] = NetworkSummary.of_file(model)
	return _network_of[entry.key()]


## "best_stage_12" -> "12".
static func _trailing_number(text: String) -> String:
	var start := text.length()
	while start > 0 and text[start - 1].is_valid_int():
		start -= 1
	return text.substr(start)


static func _file_text(path: String) -> String:
	var file := FileAccess.open(path, FileAccess.READ)
	return "%s · %s" % [path.get_file(), RunText.size(file.get_length())] if file != null else ""


static func _reward_text(reward: Variant) -> String:
	return ChartMath.value_label(float(reward)) if reward != null else UNKNOWN


## A row with `value`, or no row for an empty value.
static func _set_or_remove(grid: ValueGrid, caption: String, value: String) -> void:
	if value.is_empty():
		grid.remove_row(caption)
	else:
		grid.set_value(caption, value)


func _update_actions(entry: RunEntry) -> void:
	for i in _button_actions.size():
		buttons[i].disabled = entry == null or not _button_actions[i].is_enabled(_context, entry.run)
		buttons[i].tooltip_text = _button_actions[i].tooltip(_context, entry.run) if entry != null else ""
	menu.disabled = entry == null


func _fill_menu() -> void:
	var popup := menu.get_popup()
	popup.clear()
	for i in _menu_actions.size():
		popup.add_item(_menu_actions[i].title(), i)
		popup.set_item_disabled(i, _set.selected == null or not _menu_actions[i].is_enabled(_context, _set.selected.run))
		popup.set_item_tooltip(i, _menu_actions[i].tooltip(_context, _set.selected.run) if _set.selected != null else "")


func _activate(action: RLRunAction) -> void:
	if _set.selected != null:
		action.activate(_context, _set.selected.run, self)


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED:
		custom_minimum_size.x = RLTheme.font_size(self) * WIDTH_EM
		name_label.add_theme_font_override(&"font", RLTheme.bold_font(self))
		subtitle_label.add_theme_color_override(&"font_color", RLTheme.dim_text(self))
