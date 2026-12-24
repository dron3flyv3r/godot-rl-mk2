@tool
extends RefCounted
## The agents and behaviors of a scene as the Academy's Inspector counts them: the agents in the node tree, and the
## agents of every arena copies node's play scene, once per copy (the copies exist only while the game runs). Preloaded,
## no class_name.

const EditedScene := preload("res://addons/godot_rl/editor/inspectors/support/edited_scene.gd")
const RLContract := preload("res://addons/godot_rl/runtime/rl_contract.gd")

const AGENTS_IN := &"agents_in"
const BEHAVIOR := &"behavior"


## One behavior and how many agents play it.
class RLUse:
	extends RefCounted
	var behavior: RLBehavior
	var agents := 0
	## True when an arena copies node trains the agents, whatever their play behavior's mode says.
	var in_copies := false

var uses: Array[RLUse] = []
var agents := 0
## Agents that have no behavior.
var without_behavior := 0


static func of(root: Node) -> RefCounted:
	var census := new()
	if root == null:
		return census
	for agent in EditedScene.agents(root):
		census._count(agent.get(BEHAVIOR) as RLBehavior, 1, false)
	for node in EditedScene.nodes_where(root, func(node: Node) -> bool: return _is_copies(node)):
		census._count_copies(node)
	return census


static func _is_copies(node: Node) -> bool:
	return node.has_method(RLContract.RLArenaCopiesContract.PROTOCOL)


func use_of(behavior: RLBehavior) -> RLUse:
	for use in uses:
		if use.behavior == behavior:
			return use
	return null


func _count_copies(copies: Node) -> void:
	var scene := copies.get(RLContract.RLArenaCopiesContract.SCENE) as PackedScene
	if scene == null:
		return
	var play := scene.instantiate(PackedScene.GEN_EDIT_STATE_DISABLED)
	var trained: Array = copies.call(RLContract.RLArenaCopiesContract.TRAINED_BEHAVIORS).map(
			func(behavior: RLBehavior) -> String: return behavior.get_display_name() if behavior != null else "")
	var per_copy: Array = copies.call(AGENTS_IN, play)
	for agent: Node in per_copy:
		var behavior := agent.get(BEHAVIOR) as RLBehavior
		_count(behavior, int(copies.get(RLContract.RLArenaCopiesContract.COPIES)), behavior != null and behavior.get_display_name() in trained)
	play.free()


func _count(behavior: RLBehavior, count: int, in_copies: bool) -> void:
	agents += count
	if behavior == null:
		without_behavior += count
		return
	var use := use_of(behavior)
	if use == null:
		use = RLUse.new()
		use.behavior = behavior
		use.in_copies = in_copies
		uses.append(use)
	use.agents += count
