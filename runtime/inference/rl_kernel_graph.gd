class_name RLKernelGraph
extends RefCounted
## The model's graph as GDScript kernels in node order. Twin of GodotRL.Inference.KernelGraph.

var input_size := 0


## Diagnostics name a node whose op has no GDScript kernel (inference.no_kernel).
static func build(model: RLModel, diagnostics: Array[RLDiagnostic] = []) -> RLKernelGraph:
	push_error("RLKernelGraph.build: not implemented")
	return null


## observations [rows * input_size] -> the policy head's parameter rows.
func run(observations: PackedFloat32Array, rows: int) -> PackedFloat64Array:
	push_error("RLKernelGraph.run: not implemented")
	return PackedFloat64Array()
