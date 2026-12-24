@tool
extends RefCounted
## The algorithm config a behavior trains with in a scene, as a run picks it: the arena copies node's that trains it
## (RLArenaCopies.training_copy_of), else the behavior's own while it overrides, else the Academy's default. Preloaded,
## no class_name.

const EditedScene := preload("res://addons/godot_rl/editor/inspectors/support/edited_scene.gd")
const RLContract := preload("res://addons/godot_rl/runtime/rl_contract.gd")


## The algorithm `behavior` trains with below `root`, whose Academy is `academy` (null: none).
static func below(behavior: RLBehavior, root: Node, academy: RLAcademy) -> Resource:
	var inherited: Resource = academy.default_algorithm if academy != null else null
	for copies in EditedScene.nodes_where(root, func(node: Node) -> bool: return node.has_method(RLContract.RLArenaCopiesContract.PROTOCOL)):
		for play: RLBehavior in copies.call(RLContract.RLArenaCopiesContract.TRAINED_BEHAVIORS):
			if play == null or (play != behavior and play.get_display_name() != behavior.get_display_name()):
				continue
			return copies.training_copy_of(play, copies.override_algorithm, copies.algorithm).algorithm_or(inherited)
	return behavior.algorithm_or(inherited)
