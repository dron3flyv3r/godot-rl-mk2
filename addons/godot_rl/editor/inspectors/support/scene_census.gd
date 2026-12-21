@tool
extends RefCounted
## The agents and behaviors of a scene as the Academy's Inspector counts them: the agents in the node tree, and the
## agents of every arena copies node's play scene, once per copy (the copies exist only while the game runs). Preloaded,
## no class_name.

const EditedScene := preload("res://addons/godot_rl/editor/inspectors/support/edited_scene.gd")

const COPIES := &"copies"
const SCENE := &"scene"
const PLAY_BEHAVIOR := &"play_behavior"
const AGENTS_IN := &"agents_in"
const BEHAVIOR := &"behavior"


## One behavior and how many agents play it.
class Use:
	extends RefCounted
	var behavior: RLBehavior
	var agents := 0
	## True when the agents are the copies of an arena copies node: they train whatever their play behavior's mode says.
	var in_copies := false

var uses: Array[Use] = []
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
	return COPIES in node and SCENE in node and PLAY_BEHAVIOR in node and node.has_method(AGENTS_IN)


func use_of(behavior: RLBehavior) -> Use:
	for use in uses:
		if use.behavior == behavior:
			return use
	return null


func _count_copies(copies: Node) -> void:
	var scene := copies.get(SCENE) as PackedScene
	if scene == null:
		return
	var play := scene.instantiate(PackedScene.GEN_EDIT_STATE_DISABLED)
	var per_copy: Array = copies.call(AGENTS_IN, play)
	for agent: Node in per_copy:
		_count(agent.get(BEHAVIOR) as RLBehavior, int(copies.get(COPIES)), true)
	play.free()


func _count(behavior: RLBehavior, count: int, in_copies: bool) -> void:
	agents += count
	if behavior == null:
		without_behavior += count
		return
	var use := use_of(behavior)
	if use == null:
		use = Use.new()
		use.behavior = behavior
		use.in_copies = in_copies
		uses.append(use)
	use.agents += count
