@tool
extends HBoxContainer
## The one row over the run view: the chosen run's colour square, its name, its behavior and scene, its state (a chip:
## how it ended, or Training with a progress bar and a percent of fixed width while it trains), then the actions shown
## for it (every RLRunAction that is not in the menu and is_shown(), in order(), hidden ones leaving no gap) and a "⋯"
## menu with the others. Its height does not change with the run. Preloaded, no class_name.

const RunEntry := preload("res://addons/godot_rl/editor/runs/run_entry.gd")
const TrainingGame := preload("res://addons/godot_rl/editor/runs/actions/training_game.gd")
const ActiveWords := preload("res://addons/godot_rl/editor/common/active_words.gd")
const ViewCatalog := preload("res://addons/godot_rl/editor/shell/view_catalog.gd")
const ColorSwatch := preload("res://addons/godot_rl/editor/ui/color_swatch.gd")
const Chip := preload("res://addons/godot_rl/editor/ui/chip.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

## An action changed what is on disk: the runs are to be read again.
signal runs_changed()

const MENU_TEXT := "⋯"
const MENU_TOOLTIP := "More actions"
const NO_RUN := "No run selected"
const NO_RUN_DETAIL := "Train a scene and its runs appear here."
## "behavior · scene"
const DETAIL := "%s · %s"
const UNKNOWN_SCENE := "unknown scene"
const PERCENT := "%d %%"
## The widest percent, which sets the percent's fixed width.
const WIDEST_PERCENT := "100 %"
## The progress bar's width in text lines.
const PROGRESS_WIDTH_LINES := 5.0

var swatch := ColorSwatch.new()
var name_label := Label.new()
var detail_label := Label.new()
var state_chip := Chip.new()
var progress_bar := ProgressBar.new()
var percent_label := Label.new()
## One button for each action that is not in the menu, in order(); a button is hidden while its action is not shown.
var buttons: Array[Button] = []
var menu := MenuButton.new()
var actions: Array[RLRunAction] = []

var _context: RLEditorContext
var _entry: RunEntry
var _button_actions: Array[RLRunAction] = []
var _menu_actions: Array[RLRunAction] = []


func _init(context: RLEditorContext) -> void:
	_context = context
	swatch.mouse_filter = Control.MOUSE_FILTER_IGNORE
	swatch.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	add_child(swatch)
	name_label.mouse_filter = Control.MOUSE_FILTER_PASS
	add_child(name_label)
	detail_label.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	detail_label.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	detail_label.mouse_filter = Control.MOUSE_FILTER_PASS
	add_child(detail_label)
	state_chip.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	add_child(state_chip)
	progress_bar.show_percentage = false
	progress_bar.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	add_child(progress_bar)
	percent_label.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	add_child(percent_label)
	for view in ViewCatalog.create(RLRunAction, context):
		var action: RLRunAction = view
		actions.append(action)
		action.runs_changed.connect(runs_changed.emit)
		if action.in_menu():
			_menu_actions.append(action)
		else:
			_add_button(action)
	menu.text = MENU_TEXT
	menu.tooltip_text = MENU_TOOLTIP
	menu.flat = false
	menu.about_to_popup.connect(_fill_menu)
	menu.get_popup().id_pressed.connect(func(id: int) -> void: _activate(_menu_actions[id]))
	add_child(menu)
	show_run(null)


## Shows `entry` (null: no run).
func show_run(entry: RunEntry) -> void:
	_entry = entry
	swatch.visible = entry != null
	if entry == null:
		name_label.text = NO_RUN
		name_label.tooltip_text = ""
		_set_detail(NO_RUN_DETAIL)
		state_chip.visible = false
		progress_bar.visible = false
		percent_label.visible = false
	else:
		swatch.color = RLTheme.run(self, entry.color_index)
		name_label.text = entry.name()
		name_label.tooltip_text = entry.full_name()
		var scene := entry.run.scene.get_file() if not entry.run.scene.is_empty() else UNKNOWN_SCENE
		_set_detail(DETAIL % [entry.run.behavior, scene])
		_show_state(entry)
	refresh_actions()


## Asks every action again whether it is shown and enabled for the run (the game started or stopped, it paused).
func refresh_actions() -> void:
	for i in _button_actions.size():
		var action := _button_actions[i]
		var button := buttons[i]
		button.visible = _entry != null and action.is_shown(_context, _entry.run)
		if not button.visible:
			continue
		button.text = action.title_for(_context, _entry.run)
		button.disabled = not action.is_enabled(_context, _entry.run)
		button.tooltip_text = action.tooltip(_context, _entry.run)
		_set_icon(button, action.icon_for(_context, _entry.run))
	menu.disabled = _entry == null


## The texts of the buttons shown now, left to right.
func shown_button_titles() -> PackedStringArray:
	var titles := PackedStringArray()
	for button in buttons:
		if button.visible:
			titles.append(button.text)
	return titles


## The button of the action titled `action_title`, or null.
func button_for(action_title: String) -> Button:
	for i in _button_actions.size():
		if _button_actions[i].title() == action_title:
			return buttons[i]
	return null


## The menu's entries for the run now, in order.
func menu_titles() -> PackedStringArray:
	_fill_menu()
	var titles := PackedStringArray()
	var popup := menu.get_popup()
	for i in popup.item_count:
		titles.append(popup.get_item_text(i))
	return titles


## Chooses the menu entry of the action titled `action_title` as a click would.
func choose_menu_entry(action_title: String) -> void:
	for action in _menu_actions:
		if action.title() == action_title:
			_activate(action)


func _add_button(action: RLRunAction) -> void:
	var button := Button.new()
	button.text = action.title()
	button.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	button.pressed.connect(_activate.bind(action))
	_button_actions.append(action)
	buttons.append(button)
	add_child(button)


func _show_state(entry: RunEntry) -> void:
	var live := entry.is_live()
	state_chip.visible = true
	state_chip.set_text(ActiveWords.of(TrainingGame.is_paused(_context, entry.run)) if live else entry.state_word())
	state_chip.emphasised = live
	var fraction: Variant = entry.progress().fraction_done() if live else null
	progress_bar.visible = fraction != null
	percent_label.visible = fraction != null
	if fraction != null:
		progress_bar.value = clampf(float(fraction), 0.0, 1.0) * progress_bar.max_value
		percent_label.text = PERCENT % roundi(clampf(float(fraction), 0.0, 1.0) * 100.0)


func _set_detail(text: String) -> void:
	detail_label.text = text
	detail_label.tooltip_text = text


func _set_icon(button: Button, icon_name: StringName) -> void:
	var has_icon := not icon_name.is_empty() and is_inside_tree() and RLTheme.has_icon(self, icon_name)
	var next: Texture2D = RLTheme.icon(self, icon_name) if has_icon else null
	if button.icon != next:
		button.icon = next


func _fill_menu() -> void:
	var popup := menu.get_popup()
	popup.clear()
	if _entry == null:
		return
	for i in _menu_actions.size():
		var action := _menu_actions[i]
		if not action.is_shown(_context, _entry.run):
			continue
		popup.add_item(action.title_for(_context, _entry.run), i)
		var index := popup.get_item_index(i)
		popup.set_item_disabled(index, not action.is_enabled(_context, _entry.run))
		popup.set_item_tooltip(index, action.tooltip(_context, _entry.run))


func _activate(action: RLRunAction) -> void:
	if _entry != null:
		action.activate(_context, _entry.run, self)


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED:
		name_label.add_theme_font_override(&"font", RLTheme.bold_font(self))
		detail_label.add_theme_color_override(&"font_color", RLTheme.dim_text(self))
		percent_label.add_theme_color_override(&"font_color", RLTheme.dim_text(self))
		var font := percent_label.get_theme_font(&"font")
		var font_size := percent_label.get_theme_font_size(&"font_size")
		percent_label.custom_minimum_size.x = ceilf(font.get_string_size(WIDEST_PERCENT, HORIZONTAL_ALIGNMENT_LEFT, -1, font_size).x)
		progress_bar.custom_minimum_size.x = RLTheme.line_height(self, PROGRESS_WIDTH_LINES)
		if _entry != null:
			swatch.color = RLTheme.run(self, _entry.color_index)
		refresh_actions()
