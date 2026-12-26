@tool
extends VBoxContainer
## How an open tool is doing: how far it is with Cancel, why it cannot work or stopped, and what it warns about. A call that is over
## in a moment shows no progress, so the page does not jump. Preloaded, no class_name.

const RLToolMoment := preload("res://addons/godot_rl/editor/tools/tool_moment.gd")
const RLProblemLines := preload("res://addons/godot_rl/editor/tools/page/problem_lines.gd")
const RLCodePlace := preload("res://addons/godot_rl/editor/tools/page/code_place.gd")
const RLToneLabel := preload("res://addons/godot_rl/editor/ui/tone_label.gd")

signal cancel_pressed()
signal again_pressed()

const PROGRESS_AFTER_SECONDS := 0.4
const LOADING := "Loading…"
const WORKING := "Working…"
const KEEP_WORKING := "You can keep using the editor."
const THREW := "The tool stopped with an error: %s"
const PLACE := "The error is in %s, line %d."
const PLACE_FROM := "The error is in %s, line %d (%s)."
const OPEN := "Open %s"

var progress := VBoxContainer.new()
var progress_label := RLToneLabel.new(RLToneLabel.RLTone.DIM, true)
var bar := ProgressBar.new()
var cancel := Button.new()
var reason_label := RLToneLabel.new(RLToneLabel.RLTone.NORMAL, true)
var place_label := RLToneLabel.new(RLToneLabel.RLTone.DIM, true)
var buttons := HFlowContainer.new()
var again := Button.new()
var copy := Button.new()
var open_file := Button.new()
var problems := RLProblemLines.new()

var _context: RLEditorContext
## Where the tool comes from; empty for the plugin's own.
var _source := ""
var _busy_for := 0.0
var _is_busy := false
var _place: RLCodePlace
var _details := ""


func _init(context: RLEditorContext) -> void:
	_context = context
	progress.add_child(progress_label)
	bar.max_value = 1.0
	bar.step = 0.0
	bar.show_percentage = false
	progress.add_child(bar)
	cancel.text = "Cancel"
	cancel.size_flags_horizontal = Control.SIZE_SHRINK_BEGIN
	cancel.pressed.connect(cancel_pressed.emit)
	progress.add_child(cancel)
	var note := RLToneLabel.new(RLToneLabel.RLTone.DIM, true)
	note.say(KEEP_WORKING)
	progress.add_child(note)
	add_child(progress)
	add_child(reason_label)
	add_child(place_label)
	again.text = "Run again"
	again.pressed.connect(again_pressed.emit)
	buttons.add_child(again)
	open_file.pressed.connect(func() -> void: _context.open_script(_place.file, _place.line))
	buttons.add_child(open_file)
	copy.text = "Copy details"
	copy.pressed.connect(func() -> void: DisplayServer.clipboard_set(_details))
	buttons.add_child(copy)
	add_child(buttons)
	add_child(problems)
	show_moment(null, "")


## Shows how the tool is doing (null: not known yet). `source` is where it comes from; empty for the plugin's own.
func show_moment(moment: RLToolMoment, source: String) -> void:
	_source = source
	_is_busy = moment != null and moment.is_busy()
	if not _is_busy:
		_busy_for = 0.0
		progress.visible = false
	else:
		_show_progress(moment)
	_show_reason(moment)
	if moment != null:
		var is_failed := moment.phase == RLToolMoment.RLPhase.FAILED
		problems.show_problems(moment.problems.filter(
				func(problem: RLDiagnostic) -> bool: return not is_failed or not _is_the_reason(problem, moment.reason)))
	else:
		problems.show_problems([])


## Lets time pass: progress shows once a call takes long.
func tick(delta: float) -> void:
	if _is_busy and not progress.visible:
		_busy_for += delta
		progress.visible = _busy_for >= PROGRESS_AFTER_SECONDS


## What Copy details puts on the clipboard.
func details() -> String:
	return _details


func _show_progress(moment: RLToolMoment) -> void:
	bar.value = moment.fraction
	bar.indeterminate = moment.fraction <= 0.0
	var text := moment.progress_text
	if text.is_empty():
		text = LOADING if moment.phase == RLToolMoment.RLPhase.LOADING else WORKING
	progress_label.say(text)


func _show_reason(moment: RLToolMoment) -> void:
	var is_failed := moment != null and moment.phase == RLToolMoment.RLPhase.FAILED
	var is_cancelled := moment != null and moment.was_cancelled()
	buttons.visible = is_failed or is_cancelled
	copy.visible = is_failed
	_place = null
	place_label.say("")
	open_file.visible = false
	if moment == null or _is_busy:
		reason_label.say("")
		return
	reason_label.tone = RLToneLabel.RLTone.ERROR if is_failed else RLToneLabel.RLTone.DIM if is_cancelled else RLToneLabel.RLTone.NORMAL
	reason_label.say(moment.reason)
	if is_failed:
		_show_failure(moment)


func _show_failure(moment: RLToolMoment) -> void:
	_details = "\n".join([moment.reason] + moment.problems.map(func(problem: RLDiagnostic) -> String: return problem.format()))
	for problem in moment.problems:
		if not _is_the_reason(problem, moment.reason):
			continue
		_place = RLCodePlace.of(problem)
		if _place != null:
			var file := _place.file.get_file()
			reason_label.say(THREW % problem.message)
			place_label.say(PLACE % [file, _place.line] if _source.is_empty() else PLACE_FROM % [file, _place.line, _source])
			open_file.text = OPEN % file
			open_file.visible = true
		else:
			place_label.say(RLProblemLines.CheckAdvice.for_diagnostic(problem))
		return


## Whether the problem says what the reason says already.
static func _is_the_reason(problem: RLDiagnostic, reason: String) -> bool:
	return problem.severity == RLDiagnostic.RLSeverity.ERROR and reason.begins_with(problem.message)
