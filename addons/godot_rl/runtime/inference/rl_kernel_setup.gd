class_name RLKernelSetup
extends RefCounted
## What a layer kernel gets in `setup()`: the layer's settings, its input sizes and its weights.
##
## A kernel that cannot run the node calls fail(); the graph then reports it and is not built.

## The layer as the model file describes it.
var node := {}
## Values per row of each input.
var input_sizes := PackedInt32Array()
## The shape of one row of each input, such as [height, width, channels] for a grid and [size] for a flat one.
##
## Its product is the matching input_sizes entry. Twin of KernelContext.Inputs.
var input_shapes: Array[PackedInt32Array] = []
## The model being loaded.
var model: RLModel
## The problems found so far; `fail()` adds to it.
var diagnostics: Array[RLDiagnostic] = []
## True after `fail()`, also from the helpers below.
var failed := false


## The layer's weights called `name`. Fails when there are none.
##
## Kernels name their parameters with consts equal to the C# ParamSpec names (LinearKernel.WEIGHT == Linear.Weight.Name).
func weights(name: StringName) -> PackedFloat32Array:
	var block: Dictionary = node.get("weights", {}).get(String(name), {})
	if block.is_empty():
		fail("The weights '%s' are missing." % name)
		return PackedFloat32Array()
	return model.block(RLModelHeader.int_of(block["offset"]), RLModelHeader.int_of(block["count"]))


## Whether the layer has weights called `name`, for an optional one such as a bias.
func has_weights(name: StringName) -> bool:
	return node.get("weights", {}).has(String(name))


## The weights called `name`, which must hold exactly `count` values.
func weights_of_size(name: StringName, count: int) -> PackedFloat32Array:
	var values := weights(name)
	if not failed and values.size() != count:
		fail("The weights '%s' hold %d values, expected %d." % [name, values.size(), count])
	return values


## The layer's name in the model, for messages.
func node_id() -> String:
	return String(node.get("id", ""))


## A whole-number setting of the layer; `fallback` when the layer does not have it.
func whole(key: String, fallback := 0) -> int:
	var value: Variant = node.get(key, fallback)
	if not (value is float or value is int) or float(value) != roundf(float(value)):
		fail("'%s' must be a whole number, got %s." % [key, value])
		return fallback
	return RLModelHeader.int_of(value)


## A number setting of the layer; `fallback` when the layer does not have it.
func number(key: String, fallback: float) -> float:
	var value: Variant = node.get(key, fallback)
	if not (value is float or value is int):
		fail("'%s' must be a number, got %s." % [key, value])
		return fallback
	return float(value)


## A text setting of the layer; `fallback` when the layer does not have it.
func text(key: String, fallback := "") -> StringName:
	var value: Variant = node.get(key, fallback)
	if not (value is String or value is StringName):
		fail("'%s' must be text, got %s." % [key, value])
		return StringName(fallback)
	return StringName(value)


## Fails and returns false unless the layer has exactly `count` inputs.
func require_inputs(count: int) -> bool:
	if input_sizes.size() != count:
		fail("Expected %d inputs, got %d." % [count, input_sizes.size()])
		return false
	return true


## Stops the load: `message` is reported with the layer's name, and the model gets no policy.
func fail(message: String) -> void:
	failed = true
	diagnostics.append(RLDiagnostic.make(RLDiagnostic.RLSeverity.ERROR, RLModel.BAD_HEADER,
			"graph.nodes.%s" % node_id(), message))
