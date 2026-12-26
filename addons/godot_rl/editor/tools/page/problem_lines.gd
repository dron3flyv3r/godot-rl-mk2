@tool
extends VBoxContainer
## Problems (RLDiagnostic), each in its tone with how to fix it under it; the tooltip has the code and the place. One in a C# file also
## says the file and line and has a button that opens it. Preloaded, no class_name.

const RLToneLabel := preload("res://addons/godot_rl/editor/ui/tone_label.gd")
const RLCodePlace := preload("res://addons/godot_rl/editor/tools/page/code_place.gd")
const CheckAdvice := preload("res://addons/godot_rl/editor/launcher/check/check_advice.gd")

## The user wants to see the code a problem is in.
signal open_pressed(place: RLCodePlace)

const TONES := {
	RLDiagnostic.RLSeverity.INFO: RLToneLabel.RLTone.DIM,
	RLDiagnostic.RLSeverity.WARNING: RLToneLabel.RLTone.WARNING,
	RLDiagnostic.RLSeverity.ERROR: RLToneLabel.RLTone.ERROR,
}
const PLACED := "%s: %s"

## Whether a line starts with the problem's place (a class, a file).
var shows_places: bool

var _shown := PackedStringArray()


func _init(shows_places_ := false) -> void:
	shows_places = shows_places_
	visible = false


func show_problems(problems: Array[RLDiagnostic]) -> void:
	var next := PackedStringArray(problems.map(func(problem: RLDiagnostic) -> String: return problem.format()))
	if next == _shown:
		return
	_shown = next
	for child in get_children():
		remove_child(child)
		child.queue_free()
	for problem in problems:
		var text := PLACED % [problem.path, problem.message] if shows_places and not problem.path.is_empty() else problem.message
		_add(text, TONES[problem.severity], problem)
		_add_place(RLCodePlace.of(problem), problem)
		_add(CheckAdvice.for_diagnostic(problem), RLToneLabel.RLTone.DIM, problem)
	visible = not problems.is_empty()


func _add(text: String, tone: RLToneLabel.RLTone, problem: RLDiagnostic) -> void:
	if text.is_empty():
		return
	var line := RLToneLabel.new(tone, true)
	line.say(text)
	line.tooltip_text = problem.format()
	add_child(line)


func _add_place(place: RLCodePlace, problem: RLDiagnostic) -> void:
	if place == null:
		return
	_add(place.sentence(), RLToneLabel.RLTone.DIM, problem)
	var button := Button.new()
	button.text = place.open_label()
	button.size_flags_horizontal = Control.SIZE_SHRINK_BEGIN
	button.pressed.connect(open_pressed.emit.bind(place))
	add_child(button)
