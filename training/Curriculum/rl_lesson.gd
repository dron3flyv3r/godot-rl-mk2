@tool
class_name RLLesson
extends Resource
## One lesson of an RLCurriculum: the parameters it changes and the goal that completes it. Parameters it
## leaves out keep the value of the latest earlier lesson that set them, else the curriculum's base, else
## the value the parameter script declares.

## Shown in run details and the lesson_changed signal's logs; empty: "Lesson <n>".
@export var name := ""
## Parameter name (a var of the curriculum's parameter script) -> how it is drawn.
@export var values: Dictionary[StringName, RLParamValue] = {}
## Needed on every lesson but the last.
@export var goal: RLLessonGoal


static func named(name_: String, goal_: RLLessonGoal = null) -> RLLesson:
	var lesson := RLLesson.new()
	lesson.name = name_
	lesson.goal = goal_
	return lesson


## Sets how `param` (a var of the parameter script) is drawn in this lesson; returns the lesson.
func with_value(param: StringName, value: RLParamValue) -> RLLesson:
	values[param] = value
	return self
