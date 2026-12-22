@tool
class_name RLCurriculum
extends Resource
## The lessons of a game, from easy to hard: which parameter script they set, the values every lesson starts
## from, and the lessons in order. Without lessons, every episode is drawn from the base values. Put it in
## the Curriculum setting of an RLCurriculumLearning node; your game reads the values with RLParams.of().
##
## The parameter script is read by RLSchema.of_params(). C# reads this resource through
## _rl_curriculum_data() (see curriculum_contract.gd).

const Contract := preload("res://addons/godot_rl/training/Curriculum/curriculum_contract.gd")
## Error: The curriculum names no parameter script.
## Fix: Set the curriculum's Param Set to the script whose fields the lessons set.
const PARAM_SET := &"curriculum.param_set"

## The parameter script: a class of typed vars whose values are your game's defaults.
@export var param_set: Script
## Values every lesson starts from.
@export var base: RLLesson
## The lessons, in the order they are learned. The last one runs until training stops.
@export var lessons: Array[RLLesson] = []
## The share of episodes that replay a random earlier lesson, so the agent does not forget it. They never
## count toward a goal.
@export_range(0.0, 0.5, 0.01) var revisit_share := 0.0
## Saves `stage_<n>_complete.rlmodel` in the run folder when lesson n (counting from 0) is complete.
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
