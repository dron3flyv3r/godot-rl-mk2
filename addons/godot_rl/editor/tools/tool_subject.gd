@tool
extends RefCounted
## What a tool is opened on, as C# reads it: a run, a model, or the runs shown in the charts. Two subjects are the same when their
## dictionaries are equal. Preloaded, no class_name.

const Keys := preload("res://addons/godot_rl/editor/tools/tool_bridge_keys.gd")
const RLRunFolder := preload("res://addons/godot_rl/editor/common/run_folder.gd")


static func of_run(run: RLRunFolder, context: RLEditorContext) -> Dictionary:
	return _made(context, {Keys.RLSubject.RUN_FOLDER: run.path, Keys.RLSubject.RUNS_FOLDER: _runs_folder_of(run)})


## `run` is the run that kept the model; null for a model of the project.
static func of_model(path: String, run: RLRunFolder, context: RLEditorContext) -> Dictionary:
	var form := {Keys.RLSubject.MODEL_PATH: _absolute(path)}
	if run != null:
		form[Keys.RLSubject.RUNS_FOLDER] = _runs_folder_of(run)
	return _made(context, form)


static func of_shown(runs: Array[RLRunFolder], context: RLEditorContext) -> Dictionary:
	var folders := PackedStringArray()
	for run in runs:
		folders.append(run.path)
	return _made(context, {Keys.RLSubject.SHOWN_RUNS: folders})


static func _made(context: RLEditorContext, form: Dictionary) -> Dictionary:
	form[Keys.RLSubject.PROJECT_FOLDER] = _absolute(context.project_root)
	form.get_or_add(Keys.RLSubject.RUNS_FOLDER, _absolute(context.runs.root))
	return form


## A run is <runs folder>/<run>/<behavior>.
static func _runs_folder_of(run: RLRunFolder) -> String:
	return run.path.get_base_dir().get_base_dir()


static func _absolute(path: String) -> String:
	return ProjectSettings.globalize_path(path).simplify_path()
