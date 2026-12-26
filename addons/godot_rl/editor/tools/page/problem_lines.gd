@tool
extends VBoxContainer
## Problems (RLDiagnostic), each in its tone with how to fix it under it; the tooltip has the code and the place. Preloaded, no
## class_name.

const RLToneLabel := preload("res://addons/godot_rl/editor/ui/tone_label.gd")
const CheckAdvice := preload("res://addons/godot_rl/editor/launcher/check/check_advice.gd")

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
		_add(CheckAdvice.for_diagnostic(problem), RLToneLabel.RLTone.DIM, problem)
	visible = not problems.is_empty()


func _add(text: String, tone: RLToneLabel.RLTone, problem: RLDiagnostic) -> void:
	if text.is_empty():
		return
	var line := RLToneLabel.new(tone, true)
	line.say(text)
	line.tooltip_text = problem.format()
	add_child(line)
