@tool
extends VBoxContainer
## What is being made for the open tool: how far it is, with the button that ends it early; or why nothing was made or
## what is wrong with it, with what the program printed. Hidden while there is nothing. Preloaded, no class_name.

const RLToneLabel := preload("res://addons/godot_rl/editor/ui/tone_label.gd")
const RLLaunchProblemDialog := preload("res://addons/godot_rl/editor/launcher/launch_problem_dialog.gd")

## The user has read the reason or the warning.
signal dismissed()

var title_label := RLToneLabel.new(RLToneLabel.RLTone.NORMAL, true)
var bar := ProgressBar.new()
var progress_label := RLToneLabel.new(RLToneLabel.RLTone.DIM, true)
var stop := Button.new()
var note_label := RLToneLabel.new(RLToneLabel.RLTone.DIM, true)
var reason_label := RLToneLabel.new(RLToneLabel.RLTone.ERROR, true)
var warning_label := RLToneLabel.new(RLToneLabel.RLTone.WARNING, true)
var show_output := Button.new()
var close := Button.new()

var _context: RLEditorContext
var _making: RLToolInputMaking
var _work := VBoxContainer.new()
var _outcome := VBoxContainer.new()


func _init(context: RLEditorContext) -> void:
	_context = context
	bar.max_value = 1.0
	bar.step = 0.0
	bar.show_percentage = false
	stop.pressed.connect(func() -> void: _making.stop())
	var line := HBoxContainer.new()
	line.add_child(progress_label)
	line.add_child(stop)
	for part: Control in [title_label, bar, line, note_label]:
		_work.add_child(part)
	add_child(_work)
	show_output.text = "Show output"
	show_output.pressed.connect(_show_output)
	close.text = "Close"
	close.pressed.connect(dismissed.emit)
	var buttons := HFlowContainer.new()
	buttons.add_child(show_output)
	buttons.add_child(close)
	for part: Control in [reason_label, warning_label, buttons]:
		_outcome.add_child(part)
	add_child(_outcome)
	show_making(null)


## Shows `making` as it is now (null: nothing).
func show_making(making: RLToolInputMaking) -> void:
	_making = making
	_work.visible = making != null and making.is_working()
	_outcome.visible = making != null and not _what_to_read().is_empty()
	visible = _work.visible or _outcome.visible
	if _work.visible:
		_show_progress()
	elif _outcome.visible:
		reason_label.say(making.reason)
		warning_label.say(making.warning)
		show_output.visible = making.output() != null and not making.output().is_empty()


## The reason of what failed, or the warning of what is ready.
func _what_to_read() -> String:
	return _making.reason if _making.state == RLToolInputMaking.RLState.FAILED else _making.warning


func _show_progress() -> void:
	title_label.say(_making.title)
	bar.value = _making.fraction
	bar.indeterminate = _making.fraction <= 0.0
	# It keeps its place, so the button stays at the right.
	progress_label.say(_making.progress_text)
	progress_label.visible = true
	note_label.say(_making.note)
	stop.text = _making.stop_text
	stop.visible = not _making.stop_text.is_empty()


func _show_output() -> void:
	var dialog := RLLaunchProblemDialog.new()
	_context.host_dialog(dialog)
	dialog.show_reason(_what_to_read(), _making.output())
