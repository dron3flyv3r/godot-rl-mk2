@tool
class_name RLLessonCompleteModelKind
extends RLLessonModelKind
## The model at the moment the curriculum moved on from a lesson.


func id() -> StringName:
	return &"lesson_complete"


func label() -> String:
	return "Lesson completed"


func file_prefix() -> String:
	return RLRunFolder.STAGE_COMPLETE_PREFIX


func file_suffix() -> String:
	return RLRunFolder.STAGE_COMPLETE_SUFFIX


func order() -> int:
	return 30


func export_order() -> int:
	return 20


func is_listed_in_models_card() -> bool:
	return false


func name_of(model: RLRunModel) -> String:
	return "Lesson %d complete" % lesson_number(model)


func export_suffix(model: RLRunModel) -> String:
	return super(model) + RLRunFolder.STAGE_COMPLETE_SUFFIX


func choice_explanation(_run: RLRunFolder) -> String:
	return "The model when each curriculum lesson was done and the next began"
