@tool
class_name RLRunFilesGroup
extends RLRunDetailGroup
## The files a run kept (its model, best model, lesson models, checkpoints) and what in the project uses them; the
## project is walked for "Used by" just after the run is shown, and once per run.

const RunModelKinds := preload("res://addons/godot_rl/editor/common/run_model_kinds.gd")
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
	for kind in RunModelKinds.all():
		if not kind.is_listed_in_files():
			continue
		var of_kind := kind.models_in(run.path)
		set_or_remove(kind.files_caption(), kind.files_text(of_kind) if not of_kind.is_empty() else "")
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
