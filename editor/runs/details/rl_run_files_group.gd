@tool
class_name RLRunFilesGroup
extends RLRunDetailGroup
## The files a run kept (its model, best model, lesson models, checkpoints) and what in the project uses them; the
## project is walked for "Used by" just after the run is shown, and once per run.

const RunFolder := preload("res://addons/godot_rl/editor/common/run_folder.gd")
const RunModel := preload("res://addons/godot_rl/editor/common/run_model.gd")
const RunText := preload("res://addons/godot_rl/editor/runs/run_text.gd")
const ProjectModels := preload("res://addons/godot_rl/editor/runs/project_models.gd")

const USED_BY := "Used by"
const NOT_USED := "not assigned yet"

## The project folder the "Used by" scan reads.
var project_root := "res://"

var _shown: RunEntry
var _used_by_of := {}


func title() -> String:
	return "Files"


func order() -> int:
	return 20


func fill(_context: RLEditorContext, entry: RunEntry) -> void:
	var run := entry.run
	set_or_remove("Model", _file_text(run.of(RunFolder.MODEL)))
	set_or_remove("Best model", _file_text(run.of(RunFolder.BEST)))
	var per_lesson: Array[String] = []
	for model in run.models():
		if model.kind == RunModel.ModelKind.BEST_OF_LESSON:
			per_lesson.append(model.path.get_file().get_basename())
	var lesson_models := ""
	if per_lesson.size() == 1:
		lesson_models = per_lesson[0]
	elif per_lesson.size() > 1:
		lesson_models = "%s…%s" % [per_lesson[0], _trailing_number(per_lesson[-1])]
	set_or_remove("Lesson models", lesson_models)
	var checkpoints := run.checkpoints().size()
	set_or_remove("Checkpoints", str(checkpoints) if checkpoints > 0 else "")
	if not grid.has_row(USED_BY):
		grid.set_value(USED_BY, NOT_USED)
	_shown = entry
	_fill_used_by.call_deferred(entry)


func clear() -> void:
	_shown = null
	super()


## The Used by row is filled when the project was walked; tests wait for it.
func used_by_text() -> String:
	return grid.value_of(USED_BY)


## What the project uses of the run (its models copied in and the scenes that use them).
func _fill_used_by(entry: RunEntry) -> void:
	if entry != _shown or not grid.is_inside_tree():
		return
	if entry.is_live():
		grid.set_value(USED_BY, NOT_USED)
		return
	var cache_key := project_root + entry.key()
	if not _used_by_of.has(cache_key):
		_used_by_of[cache_key] = ProjectModels.users_of(entry.run, project_root)
	var users: PackedStringArray = _used_by_of[cache_key]
	grid.set_value(USED_BY, ", ".join(Array(users).map(func(path: String) -> String: return path.get_file())) if not users.is_empty() else NOT_USED)


## "best_stage_12" -> "12".
static func _trailing_number(text: String) -> String:
	var start := text.length()
	while start > 0 and text[start - 1].is_valid_int():
		start -= 1
	return text.substr(start)


static func _file_text(path: String) -> String:
	var file := FileAccess.open(path, FileAccess.READ)
	return "%s · %s" % [path.get_file(), RunText.size(file.get_length())] if file != null else ""
