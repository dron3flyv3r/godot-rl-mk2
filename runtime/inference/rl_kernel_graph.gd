class_name RLKernelGraph
extends RefCounted
## The model's graph as GDScript kernels in node order. Twin of GodotRL.Inference.KernelGraph.

var input_size := 0
## Floats of one row's state: the memory kernels' state sizes in node order; 0 without memory.
var state_size := 0


## Diagnostics name a node whose op has no GDScript kernel (inference.no_kernel).
static func build(model: RLModel, diagnostics: Array[RLDiagnostic] = []) -> RLKernelGraph:
	push_error("RLKernelGraph.build: not implemented")
	return null


## observations [rows * input_size] -> the policy head's parameter rows. With memory, reads `state`
## [rows * state_size] and leaves the next state in next_state().
func run(observations: PackedFloat32Array, rows: int, state := PackedFloat64Array()) -> PackedFloat64Array:
	push_error("RLKernelGraph.run: not implemented")
	return PackedFloat64Array()


## The state the last run() produced; empty without memory.
func next_state() -> PackedFloat64Array:
	return PackedFloat64Array()


## Fresh state rows (episode start).
func reset_state(rows: int) -> PackedFloat64Array:
	push_error("RLKernelGraph.reset_state: not implemented")
	return PackedFloat64Array()
