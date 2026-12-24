@tool
extends RefCounted
## The sides of a match in a scene file, read without running it: the teams and single agents of its first environment that has
## two, named as a launch names them (RLSidePlayer.side). Preloaded, no class_name.

const RLContract := preload("res://addons/godot_rl/runtime/rl_contract.gd")
const EditedScene := preload("res://addons/godot_rl/editor/inspectors/support/edited_scene.gd")
const SideName := preload("res://addons/godot_rl/runtime/teams/side_name.gd")


class RLSceneSide:
	var name := ""
	## Empty for a team that gets its agents from code.
	var behaviors := PackedStringArray()


	func has_all(wanted: PackedStringArray) -> bool:
		return behaviors.is_empty() or Array(wanted).all(func(behavior: String) -> bool: return behaviors.has(behavior))


## The scene that holds one match: `scene`, or the one its arena copies are made of.
static func scene_of_a_match(scene: String) -> String:
	return _with_scene(scene, func(root: Node) -> String:
		for node in EditedScene.nodes_where(root, func(node: Node) -> bool: return node.has_method(RLContract.RLArenaCopiesContract.PROTOCOL)):
			var copied := node.get(RLContract.RLArenaCopiesContract.SCENE) as PackedScene
			if copied != null:
				return copied.resource_path
		return scene, scene)


## Empty when the scene has no such environment, or makes its agents only when it runs. When one of several teams has no agents
## below it the game fills them in code, so the teams are the sides.
static func of(scene: String) -> Array[RLSceneSide]:
	var none: Array[RLSceneSide] = []
	return _with_scene(scene_of_a_match(scene), func(root: Node) -> Array[RLSceneSide]:
		for environment in EditedScene.nodes_where(root, func(node: Node) -> bool: return node is RLEnvironment):
			var sides := _sides_of(environment)
			if sides.size() >= 2:
				return sides
		return none, none)


static func _with_scene(scene: String, read: Callable, otherwise: Variant) -> Variant:
	var packed := load(scene) as PackedScene if ResourceLoader.exists(scene) else null
	if packed == null:
		return otherwise
	var root := packed.instantiate(PackedScene.GEN_EDIT_STATE_DISABLED)
	var result: Variant = read.call(root)
	root.free()
	return result


static func _sides_of(environment: Node) -> Array[RLSceneSide]:
	var by_node := {}
	var teams := EditedScene.nodes_where(environment, func(node: Node) -> bool:
		return node.has_method(RLContract.RLTeamContract.CORE) and _environment_of(node) == environment)
	for agent in EditedScene.agents(environment):
		if _environment_of(agent) != environment:
			continue
		var side := _make(_side_of(agent, environment), by_node, environment)
		var behavior := agent.get(&"behavior") as RLBehavior
		if behavior != null and not side.behaviors.has(behavior.get_display_name()):
			side.behaviors.append(behavior.get_display_name())
	if teams.size() >= 2 and teams.any(func(team: Node) -> bool: return not by_node.has(team)):
		for node: Node in by_node.keys():
			if node not in teams:
				by_node.erase(node)
	for team: Node in teams:
		_make(team, by_node, environment)
	var sides: Array[RLSceneSide] = []
	sides.assign(by_node.values())
	return sides


static func _make(node: Node, by_node: Dictionary, environment: Node) -> RLSceneSide:
	if not by_node.has(node):
		by_node[node] = RLSceneSide.new()
		by_node[node].name = SideName.of(node, environment)
	return by_node[node]


static func _side_of(agent: Node, environment: Node) -> Node:
	var cursor := agent
	while cursor != null and cursor != environment:
		if cursor.has_method(RLContract.RLTeamContract.CORE):
			return cursor
		cursor = cursor.get_parent()
	return agent


static func _environment_of(node: Node) -> Node:
	var cursor := node.get_parent()
	while cursor != null and cursor is not RLEnvironment:
		cursor = cursor.get_parent()
	return cursor
