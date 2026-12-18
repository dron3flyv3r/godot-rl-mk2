class_name RLPolicy
extends RefCounted
## A loaded model on the GDScript runtime (web and non-.NET builds): kernel graph and action layout.
## Shared by every agent that acts with the model; each agent keeps its own RLPolicyAgent.

var model: RLModel
var graph: RLKernelGraph
var layout: RLActionLayout

var _actions := PackedFloat32Array()
var _fresh_state := PackedFloat64Array()


static func from_model(model_: RLModel, diagnostics: Array[RLDiagnostic] = []) -> RLPolicy:
	var layout_ := RLActionLayout.build(model_.header.branches(), diagnostics)
	if layout_ == null:
		return null
	var graph_ := RLKernelGraph.build(model_, diagnostics)
	if graph_ == null:
		return null
	if graph_.output_size != layout_.parameter_size:
		diagnostics.append(RLDiagnostic.make(RLDiagnostic.Severity.ERROR, RLModel.BAD_HEADER, "graph.outputs.policy",
				"The policy output has %d values per row, the action heads need %d."
				% [graph_.output_size, layout_.parameter_size]))
		return null
	var policy := RLPolicy.new()
	policy.model = model_
	policy.graph = graph_
	policy.layout = layout_
	return policy


## A new agent of this policy with its own rng (seeded) and memory.
func new_agent(seed_: int) -> RLPolicyAgent:
	var agent := RLPolicyAgent.new(self)
	agent.rng.seed = seed_
	return agent


## observations [rows * obs], masks [rows * mask] (empty: every choice allowed) -> actions
## [rows * values] in agent units. With memory, reads `state` [rows * graph.state_size]; the next
## state is graph.next_state(). The returned array is the policy's own and is overwritten by the next act.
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


## The policy head's parameter rows (logits, means and log stds), for goldens and previews; memory starts fresh.
func parameters(observations: PackedFloat32Array, rows: int) -> PackedFloat64Array:
	if graph.state_size > 0 and _fresh_state.size() != rows * graph.state_size:
		_fresh_state = graph.reset_state(rows)
	return graph.run(observations, rows, _fresh_state)
