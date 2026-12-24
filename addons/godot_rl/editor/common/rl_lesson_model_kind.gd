@tool
@abstract
class_name RLLessonModelKind
extends RLRunModelKind
## A kind the run keeps once for each curriculum lesson, in files named <prefix><lesson number><suffix>.rlmodel.


@abstract func file_prefix() -> String


## What follows the lesson number before the extension.
func file_suffix() -> String:
	return ""


func is_per_lesson() -> bool:
	return true


func models_in(folder: String) -> Array[RLRunModel]:
	var found: Array[RLRunModel] = []
	for file in DirAccess.get_files_at(folder):
		var lesson: Variant = _lesson_of(file)
		if lesson != null:
			found.append(RLRunModel.new(self, folder.path_join(file), lesson))
	found.sort_custom(func(a: RLRunModel, b: RLRunModel) -> bool: return a.lesson < b.lesson)
	return found


## The lesson's number counted from 1, as the Inspector counts lessons.
func lesson_number(model: RLRunModel) -> int:
	return int(model.lesson) + 1


func export_suffix(model: RLRunModel) -> String:
	return "_lesson_%d" % lesson_number(model)


func _lesson_of(file: String) -> Variant:
	return RLRunFolder.number_between(file, file_prefix(), file_suffix() + RLRunFolder.MODEL_EXTENSION)
