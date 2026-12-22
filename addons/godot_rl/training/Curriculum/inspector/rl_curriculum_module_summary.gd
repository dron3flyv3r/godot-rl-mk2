@tool
# docs: internal
class_name RLCurriculumModuleSummary
extends RLModuleSummary
## The curriculum module: its lessons by name, its parameter script, and what a run would find wrong in it.

const ScriptFamily := preload("res://addons/godot_rl/editor/inspectors/support/script_family.gd")
const Contract := preload("res://addons/godot_rl/runtime/rl_contract.gd")
const CurriculumChecks := preload("res://addons/godot_rl/training/Curriculum/inspector/curriculum_checks.gd")

const NONE_SET := "No curriculum is set: pick an RLCurriculum resource."
const NO_LESSONS := "No lessons: the base values are drawn every episode (domain randomization)."


func handles(module: Node) -> bool:
	return ScriptFamily.includes(module, Contract.CSharpClasses.CURRICULUM_LEARNING)


func lines(module: Node) -> Array[InfoBox.Line]:
	var curriculum := module.get(Contract.CurriculumLearning.CURRICULUM) as RLCurriculum
	if curriculum == null:
		return [InfoBox.Line.of(NONE_SET, InfoBox.Tone.WARNING)]
	var result: Array[InfoBox.Line] = []
	if curriculum.lessons.is_empty():
		result.append(InfoBox.Line.of(NO_LESSONS, InfoBox.Tone.DIM))
	else:
		result.append(InfoBox.Line.of("%d lessons: %s" % [curriculum.lessons.size(), " › ".join(_names(curriculum))], InfoBox.Tone.DIM))
	if curriculum.param_set != null:
		result.append(InfoBox.Line.of("parameters from %s" % curriculum.param_set.resource_path.get_file(), InfoBox.Tone.DIM))
	for problem in CurriculumChecks.problems_of(curriculum):
		result.append(InfoBox.Line.of(problem.format(), InfoBox.Tone.ERROR if problem.severity == RLDiagnostic.Severity.ERROR else InfoBox.Tone.WARNING))
	return result


func _names(curriculum: RLCurriculum) -> PackedStringArray:
	var names := PackedStringArray()
	for i in curriculum.lessons.size():
		var lesson := curriculum.lessons[i]
		names.append(lesson.name if lesson != null and not lesson.name.is_empty() else "Lesson %d" % (i + 1))
	return names
