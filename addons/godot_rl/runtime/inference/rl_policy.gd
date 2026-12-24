class_name RLPolicy
extends RefCounted
## A model that is ready to run. It works in every build of Godot, the web included.
##
## Kernel graph and action layout. Shared by every agent that acts with the model; each agent keeps its own
## RLPolicyAgent.

## The model this policy runs.
var model: RLModel
# docs: internal
var graph: RLKernelGraph
# docs: internal
var layout: RLActionLayout

var _actions := PackedFloat32Array()
var _fresh_state := PackedFloat64Array()


## Makes a policy of its own for `model`. Null when the model cannot run; `diagnostics` then says why. Usually
## `RLModel.shared_policy()` is what you want.
static func from_model(model_: RLModel, diagnostics: Array[RLDiagnostic] = []) -> RLPolicy:
	var layout_ := RLActionLayout.build(model_.header.branches(), diagnostics)
	if layout_ == null:
		return null
	var graph_ := RLKernelGraph.build(model_, diagnostics)
	if graph_ == null:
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
