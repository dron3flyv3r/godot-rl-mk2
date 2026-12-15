class_name RLKernelSetup
extends RefCounted
## What a layer kernel is set up with: the node's dictionary, its input sizes, its weights by name.

var node := {}
var input_sizes := PackedInt32Array()
var model: RLModel
var diagnostics: Array[RLDiagnostic] = []


## The node's weights of parameter `name` (its {offset, count} block). Kernels name their parameters
## with consts equal to the C# ParamSpec names (LinearKernel.WEIGHT == Linear.Weight.Name).
func weights(name: StringName) -> PackedFloat32Array:
	push_error("RLKernelSetup.weights: not implemented")
	return PackedFloat32Array()


func has_weights(name: StringName) -> bool:
	return node.get("weights", {}).has(String(name))
