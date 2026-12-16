@tool
extends VBoxContainer
## The right side of the Runs page: the chosen run's name, behavior, date and status; the actions on it (every
## RLRunAction, as buttons and in the "..." menu); its detail groups (every RLRunDetailGroup: what it reached, how it
## was set up, the files it kept); and the values under the pointer while it is over a chart. Preloaded, no
## class_name.

const RunSet := preload("res://addons/godot_rl/editor/runs/run_set.gd")
const RunEntry := preload("res://addons/godot_rl/editor/runs/run_entry.gd")
const RunText := preload("res://addons/godot_rl/editor/runs/run_text.gd")
const RunFolder := preload("res://addons/godot_rl/editor/common/run_folder.gd")
const HoverReadout := preload("res://addons/godot_rl/editor/runs/hover_readout.gd")
const ViewCatalog := preload("res://addons/godot_rl/editor/shell/view_catalog.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

## An action changed what is on disk: the runs are to be read again.
signal runs_changed()

## The details' width in font sizes.
const WIDTH_EM := 21
const MENU_TEXT := "⋯"

var name_label := Label.new()
var subtitle_label := Label.new()
var buttons: Array[Button] = []
var menu := MenuButton.new()
var groups: Array[RLRunDetailGroup] = []
var readout := HoverReadout.new()

var actions: Array[RLRunAction] = []
var _button_actions: Array[RLRunAction] = []
var _menu_actions: Array[RLRunAction] = []
var _context: RLEditorContext
var _set: RunSet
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
	for view in ViewCatalog.create(RLRunDetailGroup, context):
		var group: RLRunDetailGroup = view
		if not groups.is_empty():
			add_child(HSeparator.new())
		groups.append(group)
		add_child(group.grid)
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
		for group in groups:
			group.clear()
		_update_actions(null)
		return
	_fill_header(entry)
	for group in groups:
		group.fill(_context, entry)
	_update_actions(entry)


## The shown group of class `script` (RLRunSetupGroup), or null.
func group_of(script: Script) -> RLRunDetailGroup:
	for group in groups:
		if group.get_script() == script:
			return group
	return null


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


func _on_live_updated() -> void:
	var entry := _set.selected
	if entry == null or not (entry.run.is_running() or _filled_while_running):
		return
	_filled_while_running = entry.run.is_running()
	_fill_header(entry)
	for group in groups:
		if group.follows_live_run():
			group.fill(_context, entry)
	_update_actions(entry)


func _fill_header(entry: RunEntry) -> void:
	name_label.text = entry.full_name()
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
