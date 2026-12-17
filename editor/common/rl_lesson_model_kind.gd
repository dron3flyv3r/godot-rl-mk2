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


func models_in(folder: String) -> Array[RunModel]:
	var found: Array[RunModel] = []
	for file in DirAccess.get_files_at(folder):
		var lesson: Variant = _lesson_of(file)
		if lesson != null:
			found.append(RunModel.new(self, folder.path_join(file), lesson))
	found.sort_custom(func(a: RunModel, b: RunModel) -> bool: return a.lesson < b.lesson)
	return found


## The lesson's number counted from 1, as the Inspector counts lessons.
func lesson_number(model: RunModel) -> int:
	return int(model.lesson) + 1


func export_suffix(model: RunModel) -> String:
	return "_lesson_%d" % lesson_number(model)


## "best_stage_0" for one model, "best_stage_0…2" for several: the first and the last lesson's number.
func files_text(models: Array[RunModel]) -> String:
	var first := models[0].path.get_file().get_basename()
	if models.size() == 1:
		return first
	return "%s…%d" % [first, int(models[-1].lesson)]


func _lesson_of(file: String) -> Variant:
	var tail := RunFolder.MODEL_EXTENSION
	if not file.begins_with(file_prefix()) or not file.ends_with(file_suffix() + tail):
		return null
	var digits := file.substr(file_prefix().length(), file.length() - file_prefix().length() - file_suffix().length() - tail.length())
	return int(digits) if digits.is_valid_int() else null
