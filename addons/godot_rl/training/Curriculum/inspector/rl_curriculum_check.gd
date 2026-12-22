@tool
# docs: internal
class_name RLCurriculumCheck
extends RLInspectionCheck
## A curriculum as a run would read it: the parameter script, each lesson's values against their parameters' ranges, the
## goals. The core does the reading (C#); an editor without .NET has nothing to say.

const CurriculumChecks := preload("res://addons/godot_rl/training/Curriculum/inspector/curriculum_checks.gd")


func handles(object: Object) -> bool:
	return object is RLCurriculum


func problems(object: Object, _context: RLEditorContext) -> Array[RLDiagnostic]:
	return CurriculumChecks.problems_of(object as RLCurriculum)
