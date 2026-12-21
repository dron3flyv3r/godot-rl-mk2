class_name RLKernelSetup
extends RefCounted
## What a layer kernel is set up with: the node's dictionary, its input sizes and shapes, its weights by name.
## A kernel that cannot run the node calls fail(); the graph then reports it and is not built.

var node := {}
var input_sizes := PackedInt32Array()
## Each input's per-row shape ([height, width, channels] for a grid, [size] for a flat input); its product is the
## matching input_sizes entry. Twin of KernelContext.Inputs.
var input_shapes: Array[PackedInt32Array] = []
var model: RLModel
var diagnostics: Array[RLDiagnostic] = []
var failed := false


## The node's weights of parameter `name` (its {offset, count} block). Kernels name their parameters
## with consts equal to the C# ParamSpec names (LinearKernel.WEIGHT == Linear.Weight.Name).
func weights(name: StringName) -> PackedFloat32Array:
	var block: Dictionary = node.get("weights", {}).get(String(name), {})
	if block.is_empty():
		fail("The weights '%s' are missing." % name)
		return PackedFloat32Array()
	return model.block(RLModelHeader.int_of(block["offset"]), RLModelHeader.int_of(block["count"]))


func has_weights(name: StringName) -> bool:
	return node.get("weights", {}).has(String(name))


## The weights of `name`, which must hold exactly `count` values.
func weights_of_size(name: StringName, count: int) -> PackedFloat32Array:
	var values := weights(name)
	if not failed and values.size() != count:
		fail("The weights '%s' hold %d values, expected %d." % [name, values.size(), count])
	return values


func node_id() -> String:
	return String(node.get("id", ""))


## A whole-number setting of the node.
func whole(key: String, fallback := 0) -> int:
	var value: Variant = node.get(key, fallback)
	if not (value is float or value is int) or float(value) != roundf(float(value)):
		fail("'%s' must be a whole number, got %s." % [key, value])
		return fallback
	return RLModelHeader.int_of(value)


func number(key: String, fallback: float) -> float:
	var value: Variant = node.get(key, fallback)
	if not (value is float or value is int):
		fail("'%s' must be a number, got %s." % [key, value])
		return fallback
	return float(value)


func text(key: String, fallback := "") -> StringName:
	var value: Variant = node.get(key, fallback)
	if not (value is String or value is StringName):
		fail("'%s' must be text, got %s." % [key, value])
		return StringName(fallback)
	return StringName(value)


func require_inputs(count: int) -> bool:
	if input_sizes.size() != count:
		fail("Expected %d inputs, got %d." % [count, input_sizes.size()])
		return false
	return true


func fail(message: String) -> void:
	failed = true
	diagnostics.append(RLDiagnostic.make(RLDiagnostic.Severity.ERROR, RLModel.BAD_HEADER,
			"graph.nodes.%s" % node_id(), message))
