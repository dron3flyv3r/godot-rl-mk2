@tool
extends VBoxContainer
## What is being made for the open tool: how far it is, with the button that ends it early; or why nothing was made, with what the
## program printed. Hidden while there is nothing. Preloaded, no class_name.

const RLToneLabel := preload("res://addons/godot_rl/editor/ui/tone_label.gd")
const RLLaunchProblemDialog := preload("res://addons/godot_rl/editor/launcher/launch_problem_dialog.gd")

## The user has read the reason.
signal dismissed()

var title_label := RLToneLabel.new(RLToneLabel.RLTone.NORMAL, true)
var bar := ProgressBar.new()
var progress_label := RLToneLabel.new(RLToneLabel.RLTone.DIM, true)
var stop := Button.new()
var note_label := RLToneLabel.new(RLToneLabel.RLTone.DIM, true)
var reason_label := RLToneLabel.new(RLToneLabel.RLTone.ERROR, true)
var show_output := Button.new()
var close := Button.new()

var _context: RLEditorContext
var _making: RLToolInputMaking
var _work := VBoxContainer.new()
var _failure := VBoxContainer.new()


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
	_failure.add_child(reason_label)
	_failure.add_child(buttons)
	add_child(_failure)
	show_making(null)


## Shows `making` as it is now (null: nothing).
func show_making(making: RLToolInputMaking) -> void:
	_making = making
	_work.visible = making != null and making.is_working()
	_failure.visible = making != null and making.state == RLToolInputMaking.RLState.FAILED
	visible = _work.visible or _failure.visible
	if _work.visible:
		_show_progress()
	elif _failure.visible:
		reason_label.say(making.reason)
		show_output.visible = making.output() != null and not making.output().is_empty()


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
	dialog.show_reason(_making.reason, _making.output())
