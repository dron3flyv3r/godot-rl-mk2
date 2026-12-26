class_name RLPolicy
extends RefCounted
## A model that is ready to run. It works in every build of Godot, the web included.
##
## Network graph and action layout. Shared by every agent that acts with the model; each agent keeps its own
## RLPolicyAgent.

const CsharpGraph := preload("res://addons/godot_rl/runtime/inference/csharp_graph.gd")

## The model this policy runs.
var model: RLModel
# docs: internal
var graph: RLPolicyGraph
# docs: internal
var layout: RLActionLayout

var _actions := PackedFloat32Array()
var _fresh_state := PackedFloat64Array()


## Makes a policy of its own for `model` that runs in GDScript, also in a .NET game. Null when the model cannot run so;
## `diagnostics` then says why. To play a model, `RLModel.shared_policy()` is what you want: it is faster in a .NET game.
static func from_model(model_: RLModel, diagnostics: Array[RLDiagnostic] = []) -> RLPolicy:
	var graph_ := RLKernelGraph.build(model_, diagnostics)
	return _of(model_, graph_, diagnostics) if graph_ != null else null


# docs: internal
## Makes a policy that runs in C# where the game has .NET and the C# side can run the model, else in GDScript. A .NET game
## that falls back to GDScript says so once per model.
static func fastest_of(model_: RLModel, diagnostics: Array[RLDiagnostic] = []) -> RLPolicy:
	var problems: Array[RLDiagnostic] = []
	var graph_ := CsharpGraph.build(model_, problems)
	if graph_ != null:
		return _of(model_, graph_, diagnostics)
	var policy := from_model(model_, diagnostics)
	if policy == null:
		diagnostics.append_array(problems)
		return null
	for problem in problems:
		RLLog.warn_once(problem.code, problem.message, problem.path)
	return policy


static func _of(model_: RLModel, graph_: RLPolicyGraph, diagnostics: Array[RLDiagnostic]) -> RLPolicy:
	var layout_ := RLActionLayout.build(model_.header.branches(), diagnostics)
	if layout_ == null:
		return null
	if graph_.output_size != layout_.parameter_size:
		diagnostics.append(RLDiagnostic.make(RLDiagnostic.RLSeverity.ERROR, RLModel.BAD_HEADER, "graph.outputs.policy",
				"The policy output has %d values per row, the action heads need %d."
				% [graph_.output_size, layout_.parameter_size]))
		return null
	var policy := RLPolicy.new()
	policy.model = model_
	policy.graph = graph_
	policy.layout = layout_
	return policy


## A policy agent (`RLPolicyAgent`), with its own random numbers (started from `seed`) and its own memory. Call its
## `act(observation, mask)` for the actions of one decision, and `reset_memory()` when an episode starts.
func new_agent(seed_: int) -> RLPolicyAgent:
	var agent := RLPolicyAgent.new(self)
	agent.rng.seed = seed_
	return agent


## The actions for `rows` observation rows laid end to end, in the order of the header's actions. An empty `masks`
## allows every choice. The array is reused by the next call: copy it to keep it.
##
## observations [rows * obs], masks [rows * mask] -> actions [rows * values] in agent units. With memory, reads `state`
## [rows * graph.state_size]; the next state is graph.next_state().
func act(observations: PackedFloat32Array, masks: PackedByteArray, rows: int, deterministic: bool,
		temperature: float, rng: RandomNumberGenerator, state := PackedFloat64Array()) -> PackedFloat32Array:
	if not masks.is_empty() and masks.size() != rows * layout.mask_size:
		RLLog.error("RLPolicy.act: expected %d mask bytes (%d rows of %d), got %d."
				% [rows * layout.mask_size, rows, layout.mask_size, masks.size()])
		return PackedFloat32Array()
	var parameters_ := graph.run(observations, rows, state)
	if parameters_.is_empty():
		return PackedFloat32Array()
	if _actions.size() != rows * layout.value_size:
		_actions.resize(rows * layout.value_size)
	for r in rows:
		for slot in layout.slots:
			slot.kernel.act(parameters_, r * layout.parameter_size + slot.params, masks, r * layout.mask_size + slot.mask,
					deterministic, temperature, rng, _actions, r * layout.value_size + slot.value)
	return _actions


## The network's raw output for `rows` rows, before actions are picked (such as one score per choice). Use it to check
## a kernel against the numbers you expect. Memory starts empty.
func parameters(observations: PackedFloat32Array, rows: int) -> PackedFloat64Array:
	if graph.state_size > 0 and _fresh_state.size() != rows * graph.state_size:
		_fresh_state = graph.reset_state(rows)
	return graph.run(observations, rows, _fresh_state)
