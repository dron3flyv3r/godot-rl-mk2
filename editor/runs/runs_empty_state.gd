@tool
extends CenterContainer
## What the Runs page shows while it has no run: what that means and a Train button that starts the launcher's default
## entry, or, once a run was launched, that it starts. Preloaded, no class_name.

const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

signal train_requested()

const NOTHING := "No runs yet."
const HINT := "Train a scene and its runs appear here, or play a scene that has an Academy."
const STARTING := "Starting the run…"
const NO_LAUNCHER := "Training from the editor needs the .NET editor."
## The widest the hint gets before it wraps, in font sizes.
const HINT_WIDTH_EM := 24.0

var title_label := Label.new()
var hint_label := Label.new()
var train_button := Button.new()


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED:
		train_button.icon = RLTheme.icon(self, &"Play")


func _init() -> void:
	size_flags_vertical = Control.SIZE_EXPAND_FILL
	var column := VBoxContainer.new()
	add_child(column)
	for label in [title_label, hint_label]:
		label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		column.add_child(label)
	title_label.text = NOTHING
	hint_label.text = HINT
	hint_label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	hint_label.theme_changed.connect(_fit_hint, CONNECT_DEFERRED)
	train_button.size_flags_horizontal = Control.SIZE_SHRINK_CENTER
	train_button.pressed.connect(func() -> void: train_requested.emit())
	column.add_child(train_button)


## No run yet and nothing starts: the Train button of `entry` (the launcher's default entry; null when this editor cannot launch), off with
## `disabled_reason` as its tooltip when that is not empty, else with `detail` as its tooltip.
func show_idle(entry: RLLauncherEntry, disabled_reason: String, detail: String) -> void:
	title_label.text = NOTHING
	train_button.visible = entry != null
	hint_label.text = HINT if entry != null else NO_LAUNCHER
	if entry != null:
		train_button.text = entry.title()
		train_button.disabled = not disabled_reason.is_empty()
		train_button.tooltip_text = detail if disabled_reason.is_empty() else disabled_reason
	_fit_hint()


## The run was launched but reported nothing yet.
func show_starting() -> void:
	title_label.text = STARTING
	hint_label.text = ""
	train_button.visible = false
	_fit_hint()


## The hint is as wide as its text, up to HINT_WIDTH_EM, and wraps beyond that; measured in the label's own theme.
func _fit_hint() -> void:
	var least := RLTheme.label_width(hint_label, "") + RLTheme.font_size(hint_label) * HINT_WIDTH_EM
	hint_label.custom_minimum_size.x = minf(RLTheme.label_width(hint_label, hint_label.text), least)
