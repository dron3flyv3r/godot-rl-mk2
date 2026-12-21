@tool
extends "res://addons/godot_rl/editor/network/previews/network_preview_source.gd"
## The editor's network previews, in two C# steps: the observations the scene's agents declare for the behavior
## (ObservationInspection.Inspect(Node root, Resource behavior) -> {spec, problems}), then the behavior's network traced
## with that spec (NetworkInspection.Trace(Resource behavior, Dictionary spec) -> the trace form NetworkReader.of_trace
## reads). Without .NET, or before the C# side has either method, there is no preview (null).
## Preloaded, no class_name.

const NetworkInspection := preload("res://addons/godot_rl/editor/network/network_inspection.gd")
const NetworkReader := preload("res://addons/godot_rl/editor/network/network_reader.gd")
const NetworkProblem := preload("res://addons/godot_rl/editor/network/network_problem.gd")

const OBSERVATION_INSPECTION := "res://addons/godot_rl/training/Inspector/ObservationInspection.cs"
const INSPECT := &"Inspect"
const TRACE := &"Trace"


## ObservationInspection.Inspect's answer.
class InspectionKeys:
	const SPEC := "spec"
	const PROBLEMS := "problems"


func preview(behavior: RLBehavior, context: RLEditorContext) -> NetworkDocument:
	var root := context.edited_scene_root()
	if root == null or not can_trace():
		return null
	var inspected := inspect_observations(root, behavior)
	var spec: Dictionary = inspected.get(InspectionKeys.SPEC, {})
	if spec.is_empty():
		return _without_observations(behavior, inspected.get(InspectionKeys.PROBLEMS, []))
	return NetworkReader.of_trace(trace_network(behavior, spec), behavior.get_display_name())


func can_trace() -> bool:
	var network := NetworkInspection.instance()
	return network != null and network.has_method(TRACE) and _observation_inspection() != null


## {spec: the observation_spec() form, {} when there is none; problems: RLDiagnostic dictionaries}.
func inspect_observations(root: Node, behavior: RLBehavior) -> Dictionary:
	return _observation_inspection().call(INSPECT, root, behavior)


## The trace form (NetworkReader.TraceKeys) of the behavior's network fed `spec`.
func trace_network(behavior: RLBehavior, spec: Dictionary) -> Dictionary:
	return NetworkInspection.instance().call(TRACE, behavior, spec)


static func _observation_inspection() -> Object:
	if not ClassDB.class_exists(&"CSharpScript") or not ResourceLoader.exists(OBSERVATION_INSPECTION):
		return null
	var inspection: Object = load(OBSERVATION_INSPECTION).new()
	return inspection if inspection != null and inspection.has_method(INSPECT) else null


static func _without_observations(behavior: RLBehavior, problems: Array) -> NetworkDocument:
	if problems.is_empty():
		return null
	var diagnostic := RLDiagnostic.from_dict(problems[0])
	var document := NetworkDocument.new()
	document.behavior = behavior.get_display_name()
	document.problem = NetworkProblem.make(diagnostic.code, diagnostic.message, diagnostic.path)
	return document
