@tool
extends "res://addons/godot_rl/editor/network/previews/network_preview_source.gd"
## The editor's network previews: the behavior's network traced by C# as a run would train it, from what the agents of
## its scene (BehaviorScene, the same as "What the agents send" reads) declare (NetworkInspection.Trace(Node root, Resource behavior, Resource algorithm) -> the trace form
## NetworkReader.of_trace reads; {} when no agent of the scene plays the behavior), with the algorithm in force in the
## edited scene. A scene with no algorithm for the behavior (a play scene without an Academy, the behavior not
## overriding) traces it with the algorithm of the scene the behavior's model was trained in (ModelTrainingScene), and
## warns that the heads may differ; when that scene is not known it shows the network of the model, else says where the
## network shows: that is no problem of the network. Without .NET there is no preview (null). Preloaded, no class_name.

const NetworkInspection := preload("res://addons/godot_rl/editor/network/network_inspection.gd")
const NetworkReader := preload("res://addons/godot_rl/editor/network/network_reader.gd")
const EditedScene := preload("res://addons/godot_rl/editor/inspectors/support/edited_scene.gd")
const RLBehaviorScene := preload("res://addons/godot_rl/editor/inspectors/support/behavior_scene.gd")
const AlgorithmInForce := preload("res://addons/godot_rl/editor/network/previews/algorithm_in_force.gd")
const ModelTrainingScene := preload("res://addons/godot_rl/editor/network/previews/model_training_scene.gd")
const RLContract := preload("res://addons/godot_rl/runtime/rl_contract.gd")

const PLAYS_MODEL := "The network of %s, which the behavior plays. This scene has no Academy and the scene the model was trained in is not known, so changes to the Network field show in the training scene."
const HEADS_FROM_TRAINING := "No Academy in this scene: the heads are the ones %s gives, where the model was trained. They may differ if its algorithm changed since."
const NO_ACADEMY := "This scene has no Academy, so the algorithm that shapes the network is not known here. Open the training scene to see the network, or give the behavior a model to play."


func preview(behavior: RLBehavior, context: RLEditorContext) -> RLNetworkDocument:
	var root := context.edited_scene_root()
	if root == null or not can_trace():
		return null
	var algorithm := algorithm_in_force(behavior, root, context)
	var heads_from := ""
	if algorithm == null and behavior.model != null:
		heads_from = ModelTrainingScene.path_of(behavior.model)
		algorithm = ModelTrainingScene.algorithm_of(heads_from, behavior)
		if algorithm == null:
			return _played_model(behavior)
	var scene: RLBehaviorScene = RLBehaviorScene.of(root, behavior)
	var answer := trace_network(scene.root, behavior, algorithm)
	scene.release()
	if answer.is_empty():
		return null
	if algorithm == null and EditedScene.academy_for(context) == null and _failed_for_lack_of_algorithm(answer):
		return _without_academy(behavior)
	var document := NetworkReader.of_trace(answer, behavior.get_display_name())
	if not heads_from.is_empty():
		document.warning = HEADS_FROM_TRAINING % heads_from.get_file()
	return document


func can_trace() -> bool:
	var inspection := NetworkInspection.instance()
	return inspection != null and inspection.has_method(NetworkInspection.RLBridge.TRACE)


## The trace form (NetworkReader.RLTraceKeys) of the network `behavior` trains with below `root`.
func trace_network(root: Node, behavior: RLBehavior, algorithm: Resource) -> Dictionary:
	return NetworkInspection.instance().call(NetworkInspection.RLBridge.TRACE, root, behavior, algorithm)


## The algorithm config `behavior` trains with in the edited scene (AlgorithmInForce), below `root`.
static func algorithm_in_force(behavior: RLBehavior, root: Node, context: RLEditorContext) -> Resource:
	return AlgorithmInForce.below(behavior, root, EditedScene.academy_for(context))


static func _played_model(behavior: RLBehavior) -> RLNetworkDocument:
	var document := NetworkReader.of_model(behavior.model)
	document.behavior = behavior.get_display_name()
	document.description = PLAYS_MODEL % behavior.model.resource_path.get_file()
	return document


static func _failed_for_lack_of_algorithm(answer: Dictionary) -> bool:
	var error: Dictionary = answer.get(NetworkReader.RLTraceKeys.ERROR, {})
	return StringName(error.get(NetworkReader.RLTraceKeys.CODE, "")) == RLContract.RLDiagnosticCodes.BEHAVIOR_NO_ALGORITHM


static func _without_academy(behavior: RLBehavior) -> RLNetworkDocument:
	var document := RLNetworkDocument.new()
	document.behavior = behavior.get_display_name()
	document.description = NO_ACADEMY
	return document
