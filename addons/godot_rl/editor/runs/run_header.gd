@tool
extends "res://addons/godot_rl/editor/ui/view_header.gd"
## The one row over the run view (a ViewHeader): the chosen run's colour square, its name, its behavior and scene, then
## its state as one group (a pill: how it ended, or Training with a dot, a progress bar and a percent of fixed width
## while it trains) and the actions as another (an ActionBar of every RLRunAction: buttons, and a "⋯" menu with the
## others). On a narrow screen the detail elides and then the groups wrap to a second line. Where everything fits on one
## line its height does not change with the run. Preloaded, no class_name.

const RLRunEntry := preload("res://addons/godot_rl/editor/runs/run_entry.gd")
const LiveText := preload("res://addons/godot_rl/editor/runs/live/live_text.gd")
const ViewCatalog := preload("res://addons/godot_rl/editor/shell/view_catalog.gd")
const ColorSwatch := preload("res://addons/godot_rl/editor/ui/color_swatch.gd")
const RLChip := preload("res://addons/godot_rl/editor/ui/chip.gd")
const RLActionBar := preload("res://addons/godot_rl/editor/ui/action_bar.gd")

const NO_RUN := "No run selected"
const NO_RUN_DETAIL := "Train a scene and its runs appear here."
## "behavior · scene"
const DETAIL := "%s · %s"
## The progress bar's width in text lines.
const PROGRESS_WIDTH_LINES := 5.0

var swatch := ColorSwatch.new()
var state_chip := RLChip.new()
var progress_bar := ProgressBar.new()
var percent_label := Label.new()
var actions: RLActionBar

var _entry: RLRunEntry


func _init(context: RLEditorContext) -> void:
	super()
	swatch.mouse_filter = Control.MOUSE_FILTER_IGNORE
	swatch.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	identity.add_child(swatch)
	identity.move_child(swatch, 0)
	var state := add_group()
	state_chip.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	state.add_child(state_chip)
	progress_bar.show_percentage = false
	progress_bar.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	state.add_child(progress_bar)
	percent_label.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	percent_label.theme_changed.connect(func() -> void:
		percent_label.custom_minimum_size.x = RLTheme.label_width(percent_label, LiveText.WIDEST_PERCENT), CONNECT_DEFERRED)
	state.add_child(percent_label)
	var found: Array[RLAction] = []
	for view in ViewCatalog.create(RLRunAction, context):
		found.append(view as RLRunAction)
	actions = RLActionBar.new(context, found)
	add_group().add_child(actions)
	show_run(null)


## Shows `entry` (null: no run).
func show_run(entry: RLRunEntry) -> void:
	_entry = entry
	swatch.visible = entry != null
	if entry == null:
		set_title(NO_RUN)
		set_detail(NO_RUN_DETAIL)
		state_chip.visible = false
		progress_bar.visible = false
		percent_label.visible = false
	else:
		swatch.color = RLTheme.run(self, entry.color_index)
		set_title(entry.name(), entry.full_name())
		set_detail(DETAIL % [entry.run.behavior, entry.scene_label()])
		_show_state(entry)
	actions.show_subject(entry)


## Asks every action again whether it is shown and enabled for the run (the game started or stopped, it paused).
func refresh_actions() -> void:
	actions.refresh()


func _show_state(entry: RLRunEntry) -> void:
	var live := entry.is_live()
	state_chip.visible = true
	state_chip.set_text(entry.state_word())
	state_chip.emphasised = live
	state_chip.show_dot = live
	var fraction: Variant = entry.progress().fraction_done() if live else null
	progress_bar.visible = fraction != null
	percent_label.visible = fraction != null
	if fraction != null:
		progress_bar.value = clampf(float(fraction), 0.0, 1.0) * progress_bar.max_value
		percent_label.text = entry.percent_text()


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED:
		percent_label.add_theme_color_override(&"font_color", RLTheme.dim_text(self))
		progress_bar.custom_minimum_size.x = RLTheme.line_height(self, PROGRESS_WIDTH_LINES)
		if _entry != null:
			swatch.color = RLTheme.run(self, _entry.color_index)
