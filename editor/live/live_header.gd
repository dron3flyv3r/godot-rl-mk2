@tool
extends PanelContainer
## The top bar of the Live page: the behavior that trains, how it is doing (Training, Paused, Finished ...) and the
## buttons that steer the run: Pause or Continue, Stop, and Show in Runs. It asks for things through signals; the page
## sends the commands. Preloaded, no class_name.

const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")
const Chip := preload("res://addons/godot_rl/editor/ui/chip.gd")
const LiveRun := preload("res://addons/godot_rl/editor/live/live_run.gd")
const LiveText := preload("res://addons/godot_rl/editor/live/live_text.gd")

## Pause (true) or Continue (false) was pressed.
signal pause_requested(paused: bool)
signal stop_requested()
signal runs_requested()

const PAUSE := "Pause"
const CONTINUE := "Continue"
const STOP := "Stop"
const SHOW_IN_RUNS := "Show in Runs"

var name_label := Label.new()
var state_chip := Chip.new()
var pause_button := Button.new()
var stop_button := Button.new()
var runs_button := Button.new()

var _paused := false
var _tone := LiveText.Tone.DONE


func _init() -> void:
	var row := HBoxContainer.new()
	add_child(row)
	row.add_child(name_label)
	row.add_child(state_chip)
	var spacer := Control.new()
	spacer.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	row.add_child(spacer)
	pause_button.text = PAUSE
	pause_button.pressed.connect(func() -> void: pause_requested.emit(not _paused))
	stop_button.text = STOP
	stop_button.pressed.connect(func() -> void: stop_requested.emit())
	runs_button.text = SHOW_IN_RUNS
	runs_button.pressed.connect(func() -> void: runs_requested.emit())
	for button in [pause_button, stop_button, runs_button]:
		row.add_child(button)


func show_run(run: LiveRun) -> void:
	name_label.text = run.behavior()
	state_chip.set_text(LiveText.state_label(run))
	_tone = LiveText.tone(run)
	_paused = run.paused
	pause_button.text = CONTINUE if _paused else PAUSE
	pause_button.disabled = not run.is_active()
	stop_button.disabled = not run.is_active()
	runs_button.disabled = run.folder().is_empty()
	state_chip.emphasised = _tone == LiveText.Tone.ACTIVE
	_update_icons()


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED:
		var bold := RLTheme.bold_font(name_label)
		if name_label.get_theme_font(&"font") != bold:
			name_label.add_theme_font_override(&"font", bold)
		_update_icons()


func _update_icons() -> void:
	if not is_inside_tree():
		return
	pause_button.icon = RLTheme.icon(self, &"Play" if _paused else &"Pause")
	stop_button.icon = RLTheme.icon(self, &"Stop")
