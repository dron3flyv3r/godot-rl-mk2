@tool
class_name RLCurriculum
extends Resource
## The lessons of a game, from easy to hard: which parameter script they set, the values every lesson starts
## from, and the lessons in order. Without lessons, every episode is drawn from the base values. Put it in
## the Curriculum setting of an RLCurriculumLearning node; your game reads the values with RLParams.of().
##
## The parameter script is read by RLSchema.of_params(). C# reads this resource through
## _rl_curriculum_data() (see curriculum_contract.gd).

const RLContract := preload("res://addons/godot_rl/training/Curriculum/curriculum_contract.gd")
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
		RLContract.FIELDS: [],
		RLContract.DECLARED: PackedFloat32Array(),
		RLContract.BASE: {},
		RLContract.LESSONS: [],
		RLContract.REVISIT_SHARE: revisit_share,
		RLContract.SAVE_AT_COMPLETION: save_at_completion,
		RLContract.PROBLEMS: [],
	}
	if param_set == null:
		problems.append(RLDiagnostic.make(RLDiagnostic.RLSeverity.ERROR, PARAM_SET, "param_set", "The curriculum names no parameter script."))
	else:
		var schema := RLSchema.of_params(param_set)
		problems.append_array(schema.diagnostics)
		data[RLContract.FIELDS] = schema.fields.map(_field_data)
		data[RLContract.DECLARED] = _declared(schema)
		data[RLContract.BASE] = _lesson_data(base, schema, "base", problems)
		var described := []
		for i in lessons.size():
			described.append(_lesson_data(lessons[i], schema, "lessons.%d" % i, problems))
		data[RLContract.LESSONS] = described
	data[RLContract.PROBLEMS] = problems.map(func(d: RLDiagnostic) -> Dictionary: return {
		RLContract.RLProblemKeys.SEVERITY: d.severity, RLContract.RLProblemKeys.CODE: d.code,
		RLContract.RLProblemKeys.PATH: d.path, RLContract.RLProblemKeys.MESSAGE: d.message})
	return data


static func _field_data(field: RLField) -> Dictionary:
	return {
		RLContract.RLFieldKeys.NAME: field.name,
		RLContract.RLFieldKeys.LABEL: field.label,
		RLContract.RLFieldKeys.KIND: field.kind.id,
		RLContract.RLFieldKeys.DISCRETE: field.space_discrete,
		RLContract.RLFieldKeys.CHOICES: field.choices,
		RLContract.RLFieldKeys.LOW: field.low,
		RLContract.RLFieldKeys.HIGH: field.high,
		RLContract.RLFieldKeys.SIZE: field.size,
		RLContract.RLFieldKeys.LABELS: field.labels,
		RLContract.RLFieldKeys.CHOICE_VALUES: field.choice_values,
	}


static func _declared(schema: RLSchema) -> PackedFloat32Array:
	var flat := PackedFloat32Array()
	flat.resize(schema.size())
	for field in schema.fields:
		field.kind.encode(field.default_value, field, flat, field.offset)
	return flat


static func _lesson_data(lesson: RLLesson, schema: RLSchema, path: String, problems: Array[RLDiagnostic]) -> Dictionary:
	if lesson == null:
		return {RLContract.RLLessonKeys.NAME: "", RLContract.RLLessonKeys.VALUES: []}
	var values := []
	for param: StringName in lesson.values:
		var value: RLParamValue = lesson.values[param]
		var field := schema.find(param)
		if field == null or value == null:
			# C# reports the unknown name or the missing value with its path.
			values.append({RLContract.RLValueKeys.FIELD: param, RLContract.RLValueKeys.KIND: value.kind() if value != null else &"", RLContract.RLValueKeys.ARGS: {}})
			continue
		var found: Array[RLDiagnostic] = []
		var args := value.args(field, found)
		for d in found:
			d.path = "%s.%s" % [path, d.path]
		problems.append_array(found)
		values.append({RLContract.RLValueKeys.FIELD: param, RLContract.RLValueKeys.KIND: value.kind(), RLContract.RLValueKeys.ARGS: args})
	var described := {RLContract.RLLessonKeys.NAME: lesson.name, RLContract.RLLessonKeys.VALUES: values}
	if lesson.goal != null:
		described[RLContract.RLLessonKeys.GOAL] = {
			RLContract.RLGoalKeys.MEASURE: lesson.goal.measure,
			RLContract.RLGoalKeys.THRESHOLD: lesson.goal.threshold,
			RLContract.RLGoalKeys.COMPARE: lesson.goal.compare,
			RLContract.RLGoalKeys.WINDOW: lesson.goal.window,
			RLContract.RLGoalKeys.MIN_STEPS: lesson.goal.min_steps,
			RLContract.RLGoalKeys.METRIC: lesson.goal.metric,
		}
	return described
