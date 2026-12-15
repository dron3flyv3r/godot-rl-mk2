class_name RLPolicy
extends RefCounted
## A loaded model on the GDScript runtime (web and non-.NET builds): kernel graph and action layout.

var model: RLModel
var graph: RLKernelGraph
var layout: RLActionLayout


static func from_model(model_: RLModel, diagnostics: Array[RLDiagnostic] = []) -> RLPolicy:
	push_error("RLPolicy.from_model: not implemented")
	return null


## observations [rows * obs], masks [rows * mask] -> actions [rows * values] in agent units. With
## memory, reads `state` [rows * graph.state_size]; the next state is graph.next_state().
func act(observations: PackedFloat32Array, masks: PackedByteArray, rows: int, deterministic: bool,
		temperature: float, rng: RandomNumberGenerator, state := PackedFloat64Array()) -> PackedFloat32Array:
	push_error("RLPolicy.act: not implemented")
	return PackedFloat32Array()


## The policy head's parameter rows (logits, means and log stds), for goldens and previews.
func parameters(observations: PackedFloat32Array, rows: int) -> PackedFloat64Array:
	return graph.run(observations, rows)
