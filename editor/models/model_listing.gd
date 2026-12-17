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

const IN_USE := "in use"
const NOT_USED := "not used"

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
		entry.tooltip = path
		entry.location = path.get_base_dir()
		entry.detail = IN_USE if dependencies.is_used(path) else NOT_USED
		project.append(entry)


func _read_runs(runs: RunLibrary) -> void:
	var copies := {}
	for entry in project:
		copies[FileAccess.get_md5(entry.path)] = true
	for run in runs.runs:
		for model in run.models():
			if not model.kind.is_listed_from_runs() or copies.has(FileAccess.get_md5(model.path)):
				continue
			var entry := ModelEntry.new()
			entry.source = ModelEntry.Source.RUN
			entry.path = model.path
			entry.title = "%s · %s" % [run.run_name, model.kind.short_name()]
			entry.list_title = "%s · %s" % [run.short_name, run.behavior]
			entry.tooltip = "%s\n%s\n%s" % [entry.title, run.behavior, model.path]
			entry.location = runs.display_path(run)
			entry.detail = model.kind.list_detail(run, model)
			entry.run = run
			entry.color_index = runs.color_index_of(run)
			entry.run_model = model
			from_runs.append(entry)
