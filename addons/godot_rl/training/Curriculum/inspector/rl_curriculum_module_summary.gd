@tool
# docs: internal
class_name RLCurriculumModuleSummary
extends RLModuleSummary
## The curriculum module: its lessons by name, its parameter script, and what a run would find wrong in it.

const ScriptFamily := preload("res://addons/godot_rl/editor/inspectors/support/script_family.gd")
const RLContract := preload("res://addons/godot_rl/runtime/rl_contract.gd")
const CurriculumChecks := preload("res://addons/godot_rl/training/Curriculum/inspector/curriculum_checks.gd")

const NONE_SET := "No curriculum is set: pick an RLCurriculum resource."
const NO_LESSONS := "No lessons: the base values are drawn every episode (domain randomization)."


func handles(module: Node) -> bool:
	return ScriptFamily.includes(module, RLContract.RLCSharpClasses.CURRICULUM_LEARNING)


func lines(module: Node) -> Array[RLInfoBox.RLLine]:
	var curriculum := module.get(RLContract.RLCurriculumLearningContract.CURRICULUM) as RLCurriculum
	if curriculum == null:
		return [RLInfoBox.RLLine.of(NONE_SET, RLInfoBox.RLTone.WARNING)]
	var result: Array[RLInfoBox.RLLine] = []
	if curriculum.lessons.is_empty():
		result.append(RLInfoBox.RLLine.of(NO_LESSONS, RLInfoBox.RLTone.DIM))
	else:
		result.append(RLInfoBox.RLLine.of("%d lessons: %s" % [curriculum.lessons.size(), " › ".join(_names(curriculum))], RLInfoBox.RLTone.DIM))
	if curriculum.param_set != null:
		result.append(RLInfoBox.RLLine.of("parameters from %s" % curriculum.param_set.resource_path.get_file(), RLInfoBox.RLTone.DIM))
	for problem in CurriculumChecks.problems_of(curriculum):
		result.append(RLInfoBox.RLLine.of(problem.format(), RLInfoBox.RLTone.ERROR if problem.severity == RLDiagnostic.RLSeverity.ERROR else RLInfoBox.RLTone.WARNING))
	return result


func _names(curriculum: RLCurriculum) -> PackedStringArray:
	var names := PackedStringArray()
	for i in curriculum.lessons.size():
		var lesson := curriculum.lessons[i]
		names.append(lesson.name if lesson != null and not lesson.name.is_empty() else "Lesson %d" % (i + 1))
	return names
