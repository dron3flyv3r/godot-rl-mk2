@tool
extends RefCounted
## Finds what uses a model (ModelUser): the behavior resources that hold it, the agent nodes of the scenes that hold
## those behaviors, and the scenes with a behavior of their own. Works on a project scan (ProjectDependencies) made
## once by the page. Preloaded, no class_name.

const RLModelUser := preload("res://addons/godot_rl/editor/common/model_user.gd")
const RLProjectDependencies := preload("res://addons/godot_rl/editor/common/project_dependencies.gd")

const SCENE_EXTENSIONS := [".tscn", ".scn"]


static func of(model_path: String, dependencies: RLProjectDependencies) -> Array[RLModelUser]:
	var found: Array[RLModelUser] = []
	for path in dependencies.users_of(model_path):
		found.append(_user(path, model_path, dependencies))
	return found


## Whether playing the scene plays the model: the scene reaches it through the behaviors it holds.
static func scene_plays(model_path: String, scene_path: String, dependencies: RLProjectDependencies) -> bool:
	return not scene_path.is_empty() and dependencies.users_closure(model_path).has(scene_path)


## The agent labels of every node in the scenes under `dependencies` that holds the behavior at `behavior_path`.
static func agents_holding(behavior_path: String, dependencies: RLProjectDependencies) -> PackedStringArray:
	var labels := PackedStringArray()
	for scene_path in dependencies.users_of(behavior_path):
		if _is_scene(scene_path):
			labels.append_array(_nodes_in(scene_path, func(value: Variant) -> bool:
				return value is Resource and value.resource_path == behavior_path))
	return labels


static func _user(path: String, model_path: String, dependencies: RLProjectDependencies) -> RLModelUser:
	var user: RLModelUser = RLModelUser.new()
	user.path = path
	if _is_scene(path):
		var embedded := _nodes_in(path, func(value: Variant) -> bool: return _is_behavior_of(value, model_path))
		if not embedded.is_empty():
			user.kind = RLModelUser.RLKind.BEHAVIOR_IN_SCENE
			user.agents = embedded
			_describe_behavior(user, _first_behavior_in(path, model_path))
		return user
	var resource := ResourceLoader.load(path)
	if resource is RLBehavior:
		user.kind = RLModelUser.RLKind.BEHAVIOR_FILE
		_describe_behavior(user, resource)
		user.agents = agents_holding(path, dependencies)
	return user


static func _describe_behavior(user: RLModelUser, behavior: RLBehavior) -> void:
	if behavior == null:
		return
	user.mode = behavior.mode
	user.decision_period = behavior.decision_period
	user.decides_on_request = behavior.decision_mode == RLBehavior.DecisionMode.ON_REQUEST


static func _is_scene(path: String) -> bool:
	return SCENE_EXTENSIONS.any(func(extension: String) -> bool: return path.ends_with(extension))


static func _is_behavior_of(value: Variant, model_path: String) -> bool:
	return value is RLBehavior and value.model != null and value.model.resource_path == model_path


static func _first_behavior_in(scene_path: String, model_path: String) -> RLBehavior:
	var state: SceneState = (load(scene_path) as PackedScene).get_state()
	for node in state.get_node_count():
		for property in state.get_node_property_count(node):
			var value: Variant = state.get_node_property_value(node, property)
			if _is_behavior_of(value, model_path):
				return value
	return null


## "Player/Agent in arena.tscn" for every node of the scene with a property value `holds` accepts.
static func _nodes_in(scene_path: String, holds: Callable) -> PackedStringArray:
	var labels := PackedStringArray()
	var scene := load(scene_path) as PackedScene
	if scene == null:
		return labels
	var state := scene.get_state()
	for node in state.get_node_count():
		for property in state.get_node_property_count(node):
			if holds.call(state.get_node_property_value(node, property)):
				labels.append("%s in %s" % [_node_label(state, node), scene_path.get_file()])
				break
	return labels


static func _node_label(state: SceneState, node: int) -> String:
	var path := String(state.get_node_path(node))
	return String(state.get_node_name(node)) if path == "." else path.trim_prefix("./")
