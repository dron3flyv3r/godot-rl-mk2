extends RLPolicyGraph
## The model's network on the C# kernels, the ones training uses. The C# side is reached by script path, so a game without
## .NET loads this file too and gets no graph from it. Preloaded, no class_name.

const CoreJson := preload("res://addons/godot_rl/runtime/inference/core_json.gd")

## Warning: The game has .NET, but its C# side cannot run the model, so the model plays in GDScript, which is slower.
## Fix: Give a layer of your own a C# kernel, or export the model again from its run. The message says what is wrong.
const CSHARP_UNAVAILABLE := &"inference.csharp_unavailable"

## How the C# side is reached. Mirrors GodotRL.Bridge.PolicyGraph.Names.
class RLBridge:
	const SCRIPT := "res://addons/godot_rl/runtime_cs/Bridge/PolicyGraph.cs"
	const LOAD := &"Load"
	const RUN := &"Run"
	const NEXT_STATE := &"NextState"
	const RESET_STATE := &"ResetState"
	const INPUT_SIZE := &"InputSize"
	const STATE_SIZE := &"StateSize"
	const OUTPUT_SIZE := &"OutputSize"


var _graph: RefCounted


## True in a game (or editor) with .NET whose C# project is built. A script without its class has no base type; asking it
## can_instantiate() would log an error.
static func available() -> bool:
	if not ClassDB.class_exists(&"CSharpScript") or not ResourceLoader.exists(RLBridge.SCRIPT):
		return false
	return not (load(RLBridge.SCRIPT) as Script).get_instance_base_type().is_empty()


## Null where there is no .NET, and when the C# side cannot run the model; `diagnostics` then says why.
static func build(model: RLModel, diagnostics: Array[RLDiagnostic] = []) -> RLPolicyGraph:
	if not available():
		return null
	var problem := _input_problem(model.header)
	if problem.is_empty():
		var made: RLPolicyGraph = new()
		problem = made._load(model)
		if problem.is_empty():
			return made
	var path := model.resource_path if not model.resource_path.is_empty() else "model"
	diagnostics.append(RLDiagnostic.make(RLDiagnostic.RLSeverity.WARNING, CSHARP_UNAVAILABLE, path, problem))
	return null


func next_state() -> PackedFloat64Array:
	return _graph.call(RLBridge.NEXT_STATE) if state_size > 0 else PackedFloat64Array()


func reset_state(rows: int) -> PackedFloat64Array:
	return _graph.call(RLBridge.RESET_STATE, rows) if state_size > 0 else PackedFloat64Array()


func _compute(observations: PackedFloat32Array, rows: int, state: PackedFloat64Array) -> PackedFloat64Array:
	return _graph.call(RLBridge.RUN, observations, rows, state)


## What is wrong; empty when the C# side can run the model.
func _load(model: RLModel) -> String:
	_graph = load(RLBridge.SCRIPT).new()
	var problem: String = _graph.call(RLBridge.LOAD, CoreJson.text_of(model.header.graph), model.weights)
	if problem.is_empty():
		input_size = _graph.get(RLBridge.INPUT_SIZE)
		state_size = _graph.get(RLBridge.STATE_SIZE)
		output_size = _graph.get(RLBridge.OUTPUT_SIZE)
	return problem


## The C# kernels read a row's parts in the graph's order, so it must be the row's own.
static func _input_problem(header: RLModelHeader) -> String:
	var row := header.observation_inputs.map(func(input: Dictionary) -> String: return String(input["name"]))
	var inputs := (header.graph.get("inputs", []) as Array).map(func(input: Dictionary) -> String: return String(input.get("name", "")))
	return "" if row == inputs else "The network reads the observation parts %s; the row holds %s." % [inputs, row]
