@tool
class_name RLChecksInspector
extends RLInspectorSection
## The checks box at the top of the Inspector: what is wrong with the listed object before anything trains, from every
## RLInspectionCheck that handles it. Nothing is shown while nothing is wrong.

const GlobalClasses := preload("res://addons/godot_rl/runtime/global_classes.gd")
const InfoBox := preload("res://addons/godot_rl/editor/ui/info_box.gd")

const TITLE := "Check"

var _checks: Array[RLInspectionCheck] = []


func _init() -> void:
	for script in GlobalClasses.extending(&"RLInspectionCheck"):
		_checks.append(script.new())


func title() -> String:
	return TITLE


func order() -> int:
	return -10


func handles(object: Object) -> bool:
	return _checks.any(func(check: RLInspectionCheck) -> bool: return check.handles(object))


func parse_begin(object: Object, sink: InspectorSink) -> void:
	var lines := lines_for(object)
	if lines.is_empty():
		return
	var box := InfoBox.new(TITLE)
	box.set_lines(lines)
	sink.add_control(box)


func lines_for(object: Object) -> Array[InfoBox.Line]:
	var lines: Array[InfoBox.Line] = []
	for check in _checks:
		if not check.handles(object):
			continue
		for problem in check.problems(object, context):
			lines.append(InfoBox.Line.of(problem.format(), _tone_of(problem)))
	return lines


func _tone_of(problem: RLDiagnostic) -> InfoBox.Tone:
	return InfoBox.Tone.ERROR if problem.severity == RLDiagnostic.Severity.ERROR else InfoBox.Tone.WARNING if problem.severity == RLDiagnostic.Severity.WARNING else InfoBox.Tone.DIM
