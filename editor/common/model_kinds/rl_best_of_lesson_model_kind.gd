@tool
class_name RLBestOfLessonModelKind
extends RLLessonModelKind
## The best model while one curriculum lesson was active.


func id() -> StringName:
	return &"best_of_lesson"


func label() -> String:
	return "Best of a lesson"


func file_prefix() -> String:
	return RunFolder.BEST_OF_STAGE_PREFIX


func order() -> int:
	return 20


func export_order() -> int:
	return 10


func files_caption() -> String:
	return "Lesson models"


func name_of(model: RunModel) -> String:
	return "Best of lesson %d" % lesson_number(model)


func choice_explanation(_run: RunFolder) -> String:
	return "The best model while each curriculum lesson was active"
