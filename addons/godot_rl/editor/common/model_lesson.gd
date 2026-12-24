@tool
extends RefCounted
## The curriculum lesson a model was saved in, as a training run writes it into the model's header metadata: the
## lesson's index (0 first), its name and how many lessons the curriculum had. Null from read() for a model saved without
## a curriculum. Preloaded, no class_name.


class RLKeys:
	const LESSON := "curriculum_lesson"
	const LESSON_NAME := "curriculum_lesson_name"
	const LESSON_COUNT := "curriculum_lessons"


var index := 0
var lesson_name := ""
var count := 0


static func read(metadata: Dictionary) -> RefCounted:
	if not metadata.has(RLKeys.LESSON):
		return null
	var lesson: RefCounted = load("res://addons/godot_rl/editor/common/model_lesson.gd").new()
	lesson.index = int(metadata[RLKeys.LESSON])
	lesson.lesson_name = String(metadata.get(RLKeys.LESSON_NAME, ""))
	lesson.count = int(metadata.get(RLKeys.LESSON_COUNT, 0))
	return lesson


func is_final() -> bool:
	return count > 0 and index == count - 1


## "4 of 4 (final)", "2 of 3 (far)".
func label() -> String:
	var text := "%d of %d" % [index + 1, count] if count > 0 else "%d" % (index + 1)
	if is_final():
		return text + " (final)"
	return text + " (%s)" % lesson_name if not lesson_name.is_empty() else text
