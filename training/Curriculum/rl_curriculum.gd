@tool
class_name RLCurriculum
extends Resource
## What episodes are drawn from while training: a parameter script (a class of plain typed vars, read by
## RLSchema.of_params()), base values, and lessons in order, each with a goal. Without lessons the base
## alone is drawn: domain randomization. The game reads each episode's values with
## RLParams.of(self, ParamScript); RLCurriculumLearning (a child of the RLAcademy) runs it.

const Contract := preload("res://addons/godot_rl/training/Curriculum/curriculum_contract.gd")
## Error: The curriculum names no parameter script.
## Fix: Set the curriculum's Param Set to the script whose fields the lessons set.
const PARAM_SET := &"curriculum.param_set"

## The parameter script: a class (extends RefCounted, Resource or Object) of typed vars.
@export var param_set: Script
## Values every lesson starts from.
@export var base: RLLesson
@export var lessons: Array[RLLesson] = []
## The share of draws that replay a uniformly chosen earlier lesson, against forgetting. Never counts
## toward a goal.
@export_range(0.0, 0.5, 0.01) var revisit_share := 0.0
## Saves stage_<n>_complete.rlmodel in the run folder when lesson n is complete.
@export var save_at_completion := true


## The plain description C# reads (curriculum_contract.gd keys).
func _rl_curriculum_data() -> Dictionary:
	var problems: Array[RLDiagnostic] = []
	var data := {
		Contract.FIELDS: [],
		Contract.DECLARED: PackedFloat32Array(),
		Contract.BASE: {},
		Contract.LESSONS: [],
		Contract.REVISIT_SHARE: revisit_share,
		Contract.SAVE_AT_COMPLETION: save_at_completion,
		Contract.PROBLEMS: [],
	}
	if param_set == null:
		problems.append(RLDiagnostic.make(RLDiagnostic.Severity.ERROR, PARAM_SET, "param_set", "The curriculum names no parameter script."))
	else:
		var schema := RLSchema.of_params(param_set)
		problems.append_array(schema.diagnostics)
		data[Contract.FIELDS] = schema.fields.map(_field_data)
		data[Contract.DECLARED] = _declared(schema)
		data[Contract.BASE] = _lesson_data(base, schema, "base", problems)
		var described := []
		for i in lessons.size():
			described.append(_lesson_data(lessons[i], schema, "lessons.%d" % i, problems))
		data[Contract.LESSONS] = described
	data[Contract.PROBLEMS] = problems.map(func(d: RLDiagnostic) -> Dictionary: return {
		Contract.ProblemKeys.SEVERITY: d.severity, Contract.ProblemKeys.CODE: d.code,
		Contract.ProblemKeys.PATH: d.path, Contract.ProblemKeys.MESSAGE: d.message})
	return data


static func _field_data(field: RLField) -> Dictionary:
	return {
		Contract.FieldKeys.NAME: field.name,
		Contract.FieldKeys.LABEL: field.label,
		Contract.FieldKeys.KIND: field.kind.id,
		Contract.FieldKeys.DISCRETE: field.space_discrete,
		Contract.FieldKeys.CHOICES: field.choices,
		Contract.FieldKeys.LOW: field.low,
		Contract.FieldKeys.HIGH: field.high,
		Contract.FieldKeys.SIZE: field.size,
		Contract.FieldKeys.LABELS: field.labels,
		Contract.FieldKeys.CHOICE_VALUES: field.choice_values,
	}


static func _declared(schema: RLSchema) -> PackedFloat32Array:
	var flat := PackedFloat32Array()
	flat.resize(schema.size())
	for field in schema.fields:
		field.kind.encode(field.default_value, field, flat, field.offset)
	return flat


static func _lesson_data(lesson: RLLesson, schema: RLSchema, path: String, problems: Array[RLDiagnostic]) -> Dictionary:
	if lesson == null:
		return {Contract.LessonKeys.NAME: "", Contract.LessonKeys.VALUES: []}
	var values := []
	for param: StringName in lesson.values:
		var value: RLParamValue = lesson.values[param]
		var field := schema.find(param)
		if field == null or value == null:
			# C# reports the unknown name or the missing value with its path.
			values.append({Contract.ValueKeys.FIELD: param, Contract.ValueKeys.KIND: value.kind() if value != null else &"", Contract.ValueKeys.ARGS: {}})
			continue
		var found: Array[RLDiagnostic] = []
		var args := value.args(field, found)
		for d in found:
			d.path = "%s.%s" % [path, d.path]
		problems.append_array(found)
		values.append({Contract.ValueKeys.FIELD: param, Contract.ValueKeys.KIND: value.kind(), Contract.ValueKeys.ARGS: args})
	var described := {Contract.LessonKeys.NAME: lesson.name, Contract.LessonKeys.VALUES: values}
	if lesson.goal != null:
		described[Contract.LessonKeys.GOAL] = {
			Contract.GoalKeys.MEASURE: lesson.goal.measure,
			Contract.GoalKeys.THRESHOLD: lesson.goal.threshold,
			Contract.GoalKeys.COMPARE: lesson.goal.compare,
			Contract.GoalKeys.WINDOW: lesson.goal.window,
			Contract.GoalKeys.MIN_STEPS: lesson.goal.min_steps,
			Contract.GoalKeys.METRIC: lesson.goal.metric,
		}
	return described
