@tool
extends RefCounted
## Everything the model cards show about the selected model: its list entry, what the file says (ModelInfo), its file
## facts, the lesson it was saved in, what uses it and what the project held when it was read (for what plays it). read() returns null with problems for a file that cannot be read.
## Preloaded, no class_name.

const RLModelEntry := preload("res://addons/godot_rl/editor/models/model_entry.gd")
const RLModelInfo := preload("res://addons/godot_rl/editor/common/model_info.gd")
const RLModelFacts := preload("res://addons/godot_rl/editor/common/model_facts.gd")
const RLModelLesson := preload("res://addons/godot_rl/editor/common/model_lesson.gd")
const ModelUsers := preload("res://addons/godot_rl/editor/common/model_users.gd")
const RLModelUser := preload("res://addons/godot_rl/editor/common/model_user.gd")
const RLProjectDependencies := preload("res://addons/godot_rl/editor/common/project_dependencies.gd")

var entry: RLModelEntry
var info: RLModelInfo
var facts: RLModelFacts
## Null for a model saved without a curriculum.
var lesson: RLModelLesson
var users: Array[RLModelUser] = []
## What the project's files depend on, as scanned when the model was read.
var dependencies: RLProjectDependencies


static func read(entry_: RLModelEntry, dependencies_: RLProjectDependencies, problems: Array[RLDiagnostic] = []) -> RefCounted:
	var info_: RLModelInfo = RLModelInfo.read(entry_.path, problems)
	if info_ == null:
		return null
	var details: RefCounted = load("res://addons/godot_rl/editor/models/model_details.gd").new()
	details.entry = entry_
	details.info = info_
	details.facts = RLModelFacts.of(info_)
	details.lesson = RLModelLesson.read(info_.metadata)
	details.dependencies = dependencies_
	if entry_.is_in_project():
		details.users = ModelUsers.of(entry_.path, dependencies_)
	return details
