@tool
extends RefCounted
## The scene whose agents declare what a behavior observes and does, as the editor's Inspector sections read it (its
## network card, "What the agents send"): the edited scene when its agents play the behavior, else the play scene of an
## arena copies node that trains it (a training scene built from arena copies holds no agents of its own), instantiated
## outside the tree until release(). An agent plays a behavior it holds, or one of the same name. The C# trace
## (GodotRL.Bridge.BehaviorScene) finds the same agents below the root this gives. Preloaded, no class_name.

const RLContract := preload("res://addons/godot_rl/runtime/rl_contract.gd")
const SensorContract := preload("res://addons/godot_rl/runtime/sensors/sensor_contract.gd")
const EditedScene := preload("res://addons/godot_rl/editor/inspectors/support/edited_scene.gd")

## The root to look for the behavior's agents below; null without an edited scene.
var root: Node
var behavior: RLBehavior

var _instantiated: Node


static func of(edited: Node, behavior_: RLBehavior) -> RefCounted:
	var scene := new()
	scene.behavior = behavior_
	scene.root = edited
	if edited == null or not scene.agents().is_empty():
		return scene
	for copies in EditedScene.nodes_where(edited, func(node: Node) -> bool: return node.has_method(RLContract.RLArenaCopiesContract.PROTOCOL)):
		var play: PackedScene = copies.get(RLContract.RLArenaCopiesContract.SCENE)
		if play == null:
			continue
		if copies.call(RLContract.RLArenaCopiesContract.TRAINED_BEHAVIORS).any(func(trained: RLBehavior) -> bool: return plays(trained, behavior_)):
			scene._instantiated = play.instantiate()
			scene.root = scene._instantiated
			break
	return scene


## The agents below root that play the behavior, in tree order.
func agents() -> Array[Node]:
	return EditedScene.nodes_where(root, func(node: Node) -> bool:
		return EditedScene.is_agent(node) and plays(node.get(SensorContract.RLDeclaration.AGENT_BEHAVIOR), behavior))


## Frees the play scene made for the behavior; root is null after.
func release() -> void:
	if _instantiated != null:
		_instantiated.free()
		_instantiated = null
	root = null


static func plays(played: Variant, behavior_: RLBehavior) -> bool:
	var resource := played as RLBehavior
	return resource != null and behavior_ != null and (resource == behavior_ or resource.get_display_name() == behavior_.get_display_name())
