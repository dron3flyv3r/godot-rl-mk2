@tool
extends RefCounted
## Everything the model cards show about the selected model: its list entry, what the file says (ModelInfo), its file
## facts, the lesson it was saved in, what uses it and what the project held when it was read (for what plays it). read() returns null with problems for a file that cannot be read.
## Preloaded, no class_name.

const ModelEntry := preload("res://addons/godot_rl/editor/models/model_entry.gd")
const ModelInfo := preload("res://addons/godot_rl/editor/common/model_info.gd")
const ModelFacts := preload("res://addons/godot_rl/editor/common/model_facts.gd")
const ModelLesson := preload("res://addons/godot_rl/editor/common/model_lesson.gd")
const ModelUsers := preload("res://addons/godot_rl/editor/common/model_users.gd")
const ModelUser := preload("res://addons/godot_rl/editor/common/model_user.gd")
const ProjectDependencies := preload("res://addons/godot_rl/editor/common/project_dependencies.gd")

var entry: ModelEntry
var info: ModelInfo
var facts: ModelFacts
## Null for a model saved without a curriculum.
var lesson: ModelLesson
var users: Array[ModelUser] = []
## What the project's files depend on, as scanned when the model was read.
var dependencies: ProjectDependencies


static func read(entry_: ModelEntry, dependencies_: ProjectDependencies, problems: Array[RLDiagnostic] = []) -> RefCounted:
	var info_: ModelInfo = ModelInfo.read(entry_.path, problems)
	if info_ == null:
		return null
	var details: RefCounted = load("res://addons/godot_rl/editor/models/model_details.gd").new()
	details.entry = entry_
	details.info = info_
	details.facts = ModelFacts.of(info_)
	details.lesson = ModelLesson.read(info_.metadata)
	details.dependencies = dependencies_
	if entry_.is_in_project():
		details.users = ModelUsers.of(entry_.path, dependencies_)
	return details
