extends RLPolicyGraph
## The model's network on the C# kernels, the ones training uses. The C# side is reached by script path, so a game without
## .NET loads this file too and gets no graph from it. Preloaded, no class_name.

const CoreJson := preload("res://addons/godot_rl/runtime/inference/core_json.gd")

## Warning: The game has .NET, but its C# side cannot run the model, so the model plays in GDScript, which is slower.
## Fix: Give a layer of your own a C# kernel, or export the model again from its run. The message says what is wrong.
const CSHARP_UNAVAILABLE := &"inference.csharp_unavailable"

## Error: A C# layer or operation of the model failed on an observation, so the agent repeats its last actions.
## Fix: Make the C# code the message names accept every value the agent can observe.
const CSHARP_FAILED := &"inference.csharp_failed"

## How the C# side is reached. Mirrors GodotRL.Bridge.PolicyGraph.Names.
class RLBridge:
	const SCRIPT := "res://addons/godot_rl/runtime_cs/Bridge/PolicyGraph.cs"
	const LOAD := &"Load"
	const RUN := &"Run"
	const NEXT_STATE := &"NextState"
	const RESET_STATE := &"ResetState"
	const FAILURE := &"Failure"
	const INPUT_SIZE := &"InputSize"
	const STATE_SIZE := &"StateSize"
	const OUTPUT_SIZE := &"OutputSize"


var _graph: RefCounted
var _label := ""


## True in a game with .NET whose C# project is built. Not in the editor: a build there reloads the C# side, and a graph
## that a tool script holds would lose its network. A script without its class has no base type; asking it
## can_instantiate() would log an error.
static func available() -> bool:
	if Engine.is_editor_hint() or not ClassDB.class_exists(&"CSharpScript") or not ResourceLoader.exists(RLBridge.SCRIPT):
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
	diagnostics.append(RLDiagnostic.make(RLDiagnostic.RLSeverity.WARNING, CSHARP_UNAVAILABLE, _label_of(model), problem))
	return null


func next_state() -> PackedFloat64Array:
	return _graph.call(RLBridge.NEXT_STATE) if state_size > 0 else PackedFloat64Array()


func reset_state(rows: int) -> PackedFloat64Array:
	return _graph.call(RLBridge.RESET_STATE, rows) if state_size > 0 else PackedFloat64Array()


func _compute(observations: PackedFloat32Array, rows: int, state: PackedFloat64Array) -> PackedFloat64Array:
	var output: PackedFloat64Array = _graph.call(RLBridge.RUN, observations, rows, state)
	if output.is_empty():
		RLLog.error_once(CSHARP_FAILED, _graph.get(RLBridge.FAILURE), _label)
	return output


## What is wrong; empty when the C# side can run the model. It runs once here, on zeros, so .NET compiles the kernels while the
## game loads and not in an agent's first decision.
func _load(model: RLModel) -> String:
	_label = _label_of(model)
	_graph = load(RLBridge.SCRIPT).new()
	var problem: String = _graph.call(RLBridge.LOAD, CoreJson.text_of(model.header.graph), model.weights)
	if not problem.is_empty():
		return problem
	input_size = _graph.get(RLBridge.INPUT_SIZE)
	state_size = _graph.get(RLBridge.STATE_SIZE)
	output_size = _graph.get(RLBridge.OUTPUT_SIZE)
	var zeros := PackedFloat32Array()
	zeros.resize(input_size)
	var output: PackedFloat64Array = _graph.call(RLBridge.RUN, zeros, 1, reset_state(1))
	return _graph.get(RLBridge.FAILURE) if output.is_empty() else ""


## The model's file, or for one made from bytes, a name no other model has.
static func _label_of(model: RLModel) -> String:
	if not model.resource_path.is_empty():
		return model.resource_path
	var behavior := model.header.trained_as()
	return "model %s%08x" % [behavior + " " if not behavior.is_empty() else "", hash([model.header.graph, model.weights])]


## The C# kernels read a row's parts in the graph's order, so it must be the row's own.
static func _input_problem(header: RLModelHeader) -> String:
	var row := header.observation_inputs.map(func(input: Dictionary) -> String: return String(input["name"]))
	var inputs := (header.graph.get("inputs", []) as Array).map(func(input: Dictionary) -> String: return String(input.get("name", "")))
	return "" if row == inputs else "The network reads the observation parts %s; the row holds %s." % [inputs, row]
