class_name RLArenaCopies
extends Node2D
## Fills a training scene with copies of a play scene, all learning as one behavior. The copies are named Arena0,
## Arena1, ... and laid out on a grid, `spacing` apart. Every agent in them that plays `play_behavior` (the same
## resource, or one with its name) gets one shared training copy of it: mode TRAIN, `algorithm`, the same name.
## The play scene stays the single place that names the behavior.

const Contract := preload("res://addons/godot_rl/runtime/rl_contract.gd")
## The agent property the training behavior goes into (RLAgent and RLAgent2D both export it).
const AGENT_BEHAVIOR := &"behavior"

## The play scene to copy.
@export var scene: PackedScene
@export_range(1, 256, 1) var copies := 16
## The distance between two neighboring copies.
@export var spacing := Vector2(1000.0, 1000.0)
## The behavior the play scene's agents use; its training copy replaces it in every copy.
@export var play_behavior: RLBehavior
## The algorithm config (an RLAlgorithmConfig resource, C#) the training copy trains with.
@export_custom(PROPERTY_HINT_RESOURCE_TYPE, "RLAlgorithmConfig") var algorithm: Resource

## The behavior every copy's agents learn as; made in _ready().
var training_behavior: RLBehavior


func _ready() -> void:
	if Engine.is_editor_hint() or scene == null:
		return
	training_behavior = training_copy_of(play_behavior, algorithm)
	var columns := ceili(sqrt(copies))
	for i in copies:
		var copy := scene.instantiate()
		copy.name = "Arena%d" % i
		if copy is Node2D:
			copy.position = Vector2(i % columns, i / columns) * spacing
		for agent in agents_in(copy):
			if _plays(agent.get(AGENT_BEHAVIOR), play_behavior):
				agent.set(AGENT_BEHAVIOR, training_behavior)
		add_child(copy)


## A copy of `play` that trains with `algorithm` under the same name.
static func training_copy_of(play: RLBehavior, algorithm_: Resource) -> RLBehavior:
	var training: RLBehavior = play.duplicate() if play != null else RLBehavior.new()
	if play != null:
		training.behavior_name = StringName(play.get_display_name())
	training.mode = RLBehavior.BehaviorMode.TRAIN
	training.algorithm = algorithm_
	return training


## Every agent node under `root` (itself included): a node with the agent protocol and a behavior property.
static func agents_in(root: Node) -> Array[Node]:
	var found: Array[Node] = []
	var pending: Array[Node] = [root]
	while not pending.is_empty():
		var node: Node = pending.pop_back()
		if node.has_method(Contract.Agent.CORE) and AGENT_BEHAVIOR in node:
			found.append(node)
		pending.append_array(node.get_children())
	return found


static func _plays(behavior: RLBehavior, play: RLBehavior) -> bool:
	if play == null or behavior == null:
		return play == null
	return behavior == play or behavior.get_display_name() == play.get_display_name()
