@tool
extends "res://addons/godot_rl/editor/network/previews/network_preview_source.gd"
## The editor's network previews: the behavior's network traced by C# as a run would train it, from what the scene's
## agents declare (NetworkInspection.Trace(Node root, Resource behavior, Resource algorithm) -> the trace form
## NetworkReader.of_trace reads; {} when no agent of the scene plays the behavior), with the algorithm in force in the
## edited scene. Without .NET there is no preview (null). Preloaded, no class_name.

const NetworkInspection := preload("res://addons/godot_rl/editor/network/network_inspection.gd")
const NetworkReader := preload("res://addons/godot_rl/editor/network/network_reader.gd")
const EditedScene := preload("res://addons/godot_rl/editor/inspectors/support/edited_scene.gd")
const Contract := preload("res://addons/godot_rl/runtime/rl_contract.gd")


func preview(behavior: RLBehavior, context: RLEditorContext) -> NetworkDocument:
	var root := context.edited_scene_root()
	if root == null or not can_trace():
		return null
	var answer := trace_network(root, behavior, algorithm_in_force(behavior, root, context))
	if answer.is_empty():
		return null
	return NetworkReader.of_trace(answer, behavior.get_display_name())


func can_trace() -> bool:
	var inspection := NetworkInspection.instance()
	return inspection != null and inspection.has_method(NetworkInspection.Bridge.TRACE)


## The trace form (NetworkReader.TraceKeys) of the network `behavior` trains with below `root`.
func trace_network(root: Node, behavior: RLBehavior, algorithm: Resource) -> Dictionary:
	return NetworkInspection.instance().call(NetworkInspection.Bridge.TRACE, root, behavior, algorithm)


## The algorithm config `behavior` trains with in the edited scene, as a run picks it: the arena copies node's that
## trains it (RLArenaCopies.training_copy_of), else the behavior's own while it overrides, else the Academy's default.
static func algorithm_in_force(behavior: RLBehavior, root: Node, context: RLEditorContext) -> Resource:
	var academy := EditedScene.academy_for(context)
	var inherited: Resource = academy.default_algorithm if academy != null else null
	for copies in EditedScene.nodes_where(root, func(node: Node) -> bool: return node.has_method(Contract.ArenaCopies.PROTOCOL)):
		var play: RLBehavior = copies.get(Contract.ArenaCopies.PLAY_BEHAVIOR)
		if play != null and (play == behavior or play.get_display_name() == behavior.get_display_name()):
			return copies.training_copy_of(play, copies.override_algorithm, copies.algorithm).algorithm_or(inherited)
	return behavior.algorithm_or(inherited)
