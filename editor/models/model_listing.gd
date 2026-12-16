@tool
extends RefCounted
## The models the Models page lists. Project models: every .rlmodel under a root (the project), "in use" when a scene or
## resource depends on it. Run models: the latest and the best model of every run in the library that is not already a
## copy in the project. Preloaded, no class_name.

const ModelEntry := preload("res://addons/godot_rl/editor/models/model_entry.gd")
const ProjectDependencies := preload("res://addons/godot_rl/editor/common/project_dependencies.gd")
const RunFolder := preload("res://addons/godot_rl/editor/common/run_folder.gd")
const RunLibrary := preload("res://addons/godot_rl/editor/common/run_library.gd")
const ProjectFiles := preload("res://addons/godot_rl/editor/common/project_files.gd")
const RunModel := preload("res://addons/godot_rl/editor/common/run_model.gd")

const IN_USE := "in use"
const NOT_USED := "not used"
const TRAINING := "training"
const KIND_NAMES := {RunModel.ModelKind.LATEST: "latest", RunModel.ModelKind.BEST: "best"}

var project: Array[ModelEntry] = []
var from_runs: Array[ModelEntry] = []


static func read(root: String, runs: RunLibrary, dependencies: ProjectDependencies) -> RefCounted:
	var listing: RefCounted = load("res://addons/godot_rl/editor/models/model_listing.gd").new()
	listing._read_project(root, dependencies)
	listing._read_runs(runs)
	return listing


func all() -> Array[ModelEntry]:
	var entries: Array[ModelEntry] = []
	entries.append_array(project)
	entries.append_array(from_runs)
	return entries


func entry_at(path: String) -> ModelEntry:
	for entry in all():
		if entry.path == path:
			return entry
	return null


func _read_project(root: String, dependencies: ProjectDependencies) -> void:
	for path in ProjectFiles.ending_with(root, [RunFolder.MODEL_EXTENSION]):
		var entry := ModelEntry.new()
		entry.path = path
		entry.title = path.get_file()
		entry.list_title = entry.title
		entry.detail = IN_USE if dependencies.is_used(path) else NOT_USED
		project.append(entry)


func _read_runs(runs: RunLibrary) -> void:
	var copies := {}
	for entry in project:
		copies[FileAccess.get_md5(entry.path)] = true
	for i in runs.runs.size():
		var run: RunFolder = runs.runs[i]
		for model in run.models():
			if not KIND_NAMES.has(model.kind) or copies.has(FileAccess.get_md5(model.path)):
				continue
			var entry := ModelEntry.new()
			entry.source = ModelEntry.Source.RUN
			entry.path = model.path
			entry.title = "%s · %s" % [run.run_name, KIND_NAMES[model.kind]]
			entry.list_title = run.run_name
			entry.detail = _run_detail(run, model)
			entry.run = run
			entry.run_index = i
			entry.run_model = model
			from_runs.append(entry)


## The model's kind and its reward ("best · 1.43", "latest · training").
static func _run_detail(run: RunFolder, model: RunModel) -> String:
	var kind: String = KIND_NAMES[model.kind]
	if model.kind == RunModel.ModelKind.LATEST and run.is_running():
		return "%s · %s" % [kind, TRAINING]
	var progress: RLRunProgress = run.section(RLRunProgress)
	var reward: Variant = progress.best_reward if model.kind == RunModel.ModelKind.BEST else progress.reward
	return "%s · %s" % [kind, String.num(float(reward), 2)] if reward != null else kind

