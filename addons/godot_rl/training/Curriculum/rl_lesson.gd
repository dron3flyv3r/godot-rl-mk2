@tool
class_name RLLesson
extends Resource
## One lesson of an RLCurriculum: the parameters it changes and the goal that completes it. A parameter it
## leaves out keeps the value of the latest earlier lesson that set it, else of the curriculum's base, else
## the one the parameter script declares.

## The lesson's name, shown in the editor and in run details. An unnamed lesson is shown as `Lesson <n>`,
## counting from 0.
@export var name := ""
## What this lesson changes: a var name of the parameter script -> how its value is drawn.
@export var values: Dictionary[StringName, RLParamValue] = {}
## When the lesson is learned. Needed on every lesson but the last; the last one's goal is not used.
@export var goal: RLLessonGoal


## A new lesson with a name and, unless it is the last one, a goal.
static func named(name_: String, goal_: RLLessonGoal = null) -> RLLesson:
	var lesson := RLLesson.new()
	lesson.name = name_
	lesson.goal = goal_
	return lesson


## Sets how `param` (a var of the parameter script) is drawn in this lesson, and returns the lesson.
func with_value(param: StringName, value: RLParamValue) -> RLLesson:
	values[param] = value
	return self
