@tool
class_name RLModelHeader
extends Resource
## What a model expects and how it was made: observations, actions, network, training.

# docs: internal
## How the nodes that scale the observations are named (GodotRL.Data.ObservationNormalizer.Nodes; a test compares them).
class RLNormalizerNodes:
	const PREFIX := "norm"
	const MEAN_SUFFIX := "_mean"
	const OP := "constant"

# docs: internal
## The metadata key of the behavior a run trained (GodotRL.Training.Session.ModelOrigin.Behavior; a test compares them).
const ORIGIN_BEHAVIOR := "origin_behavior"

## The version of the file format.
@export var version := 0
## `final`, or `intermediate` for a model saved on the way, such as at the end of a lesson.
@export var level := &"final"
## How many observation values the model reads at each decision.
@export var observation_size := 0
## One name per observation value, when the file has them.
@export var observation_names := PackedStringArray()
## The parts of an observation row, each with a `name` and a `shape`, in row order.
##
## The vector first, then the tensors by name, whatever the file lists first; a plain vector is
## {"name": &"vector", "shape": [size]}.
@export var observation_inputs: Array[Dictionary] = []
## One dictionary per action, with its `name`, `kind` (discrete or continuous), `head` and `size`, and where the file
## has them `low`, `high` and `labels`.
@export var actions: Array[Dictionary] = []
## The network as a list of nodes, each with its `op`, its inputs and where its weights are.
##
## {"graph_version", "inputs", "nodes": [{"id", "op", "inputs", ...settings, "weights": {param: {"offset", "count"}}}],
## "outputs"}
@export var graph := {}
## Settings the model lists for playing it, each with `name`, `default`, `min` and `max`. Agents do not read them.
@export var settings: Array[Dictionary] = []
## What the model was made for, to tell whether two models fit the same agent.
@export var signature := {}
## How many weights the model holds.
@export var weight_count := 0
## The decision rate the model was trained at; null when the file does not say.
@export var training: RLTrainingConditions
## Text about where the model came from, such as its run and reward.
@export var metadata := {}


# docs: internal
## From the header JSON (Godot reads JSON numbers as floats; ints are converted here, once).
static func from_json(data: Dictionary, diagnostics: Array[RLDiagnostic] = []) -> RLModelHeader:
	var reader := RLJsonReader.new(diagnostics)
	var header := RLModelHeader.new()
	header.version = reader.whole(data, "format", "format")
	header.level = StringName(reader.text(data, "level", "level", "final"))
	header.weight_count = reader.whole(data, "weight_count", "weight_count")
	header.metadata = reader.dictionary(data, "metadata", "metadata", false)
	header.signature = reader.dictionary(data, "signature", "signature", false)
	header._read_observation(reader.dictionary(data, "observation", "observation"), reader)
	header._read_actions(reader.list(data, "actions", "actions"), reader)
	header._read_settings(reader.list(data, "settings", "settings", false), reader)
	header._read_graph(reader.dictionary(data, "graph", "graph"), reader)
	if data.has("training"):
		header.training = RLTrainingConditions.read(reader.dictionary(data, "training", "training"), reader)
	if reader.failed:
		return null
	return header


# docs: internal
## Godot's JSON parser returns every number as float.
static func int_of(value: Variant) -> int:
	return int(round(float(value)))


## The name of the behavior the model was trained as; empty when the file does not say.
func trained_as() -> String:
	return String(metadata.get(ORIGIN_BEHAVIOR, ""))


# docs: internal
## Whether the model brings its observations to one scale before its first layer.
func scales_inputs() -> bool:
	return graph["nodes"].any(func(node: Dictionary) -> bool:
		return node["op"] == RLNormalizerNodes.OP and node["id"].begins_with(RLNormalizerNodes.PREFIX) and node["id"].ends_with(RLNormalizerNodes.MEAN_SUFFIX))


# docs: internal
## The action branches in header order.
func branches() -> Array[RLActionBranch]:
	var result: Array[RLActionBranch] = []
	for action in actions:
		result.append(RLActionBranch.from_dict(action))
	return result


## Where each observation part starts in a row, by the part's name.
func observation_offsets() -> Dictionary:
	var offsets := {}
	var offset := 0
	for input in observation_inputs:
		offsets[input["name"]] = offset
		offset += RLJsonReader.product(input["shape"])
	return offsets


func _read_observation(data: Dictionary, reader: RLJsonReader) -> void:
	observation_size = reader.whole(data, "size", "observation.size")
	observation_names = PackedStringArray(reader.list(data, "names", "observation.names", false))
	var inputs := reader.list(data, "inputs", "observation.inputs", false)
	if inputs.is_empty():
		inputs = [{"name": "vector", "shape": [observation_size]}]
	var total := 0
	for i in inputs.size():
		var path := "observation.inputs[%d]" % i
		var input := reader.entry(inputs[i], path)
		var shape := reader.shape(input, "shape", path + ".shape")
		observation_inputs.append({"name": StringName(reader.text(input, "name", path + ".name")), "shape": shape})
		total += RLJsonReader.product(shape)
	if not reader.failed and total != observation_size:
		reader.fail("observation", "The inputs hold %d values but the size is %d." % [total, observation_size])
	observation_inputs.sort_custom(_comes_first)


## The row's order, as the trainer writes it: the vector first, then the tensors by name.
static func _comes_first(a: Dictionary, b: Dictionary) -> bool:
	var a_is_vector: bool = a["name"] == RLInputs.VECTOR
	var b_is_vector: bool = b["name"] == RLInputs.VECTOR
	if a_is_vector != b_is_vector:
		return a_is_vector
	return String(a["name"]) < String(b["name"])


func _read_actions(list: Array, reader: RLJsonReader) -> void:
	for i in list.size():
		var path := "actions[%d]" % i
		var action := reader.entry(list[i], path)
		var kind := reader.text(action, "kind", path + ".kind")
		if kind != "discrete" and kind != "continuous" and not reader.failed:
			reader.fail(path + ".kind", "Unknown kind '%s' (discrete or continuous)." % kind)
		reader.text(action, "name", path + ".name")
		reader.text(action, "head", path + ".head")
		var size := reader.whole(action, "size", path + ".size")
		if size < 1 and not reader.failed:
			reader.fail(path + ".size", "A branch needs at least one value.")
		var parsed := action.duplicate()
		parsed["size"] = size
		actions.append(parsed)


func _read_settings(list: Array, reader: RLJsonReader) -> void:
	for i in list.size():
		var path := "settings[%d]" % i
		var setting := reader.entry(list[i], path)
		reader.text(setting, "name", path + ".name")
		settings.append(setting)


func _read_graph(data: Dictionary, reader: RLJsonReader) -> void:
	graph = data
	var graph_version := reader.whole(data, "graph_version", "graph.graph_version")
	if graph_version != RLCatalog.GRAPH_VERSION and not reader.failed:
		reader.fail("graph.graph_version", "Graph version %d; this build reads %d." % [graph_version, RLCatalog.GRAPH_VERSION])
	reader.list(data, "inputs", "graph.inputs")
	reader.list(data, "outputs", "graph.outputs")
	var blocks: Array[Vector2i] = []
	var nodes := reader.list(data, "nodes", "graph.nodes")
	for i in nodes.size():
		var node := reader.entry(nodes[i], "graph.nodes[%d]" % i)
		var path := "graph.nodes.%s" % reader.text(node, "id", "graph.nodes[%d].id" % i)
		reader.text(node, "op", path + ".op")
		var weights := reader.dictionary(node, "weights", path + ".weights", false)
		for parameter: String in weights:
			var block_path := "%s.weights.%s" % [path, parameter]
			var block := reader.entry(weights[parameter], block_path)
			var offset := reader.whole(block, "offset", block_path + ".offset")
			var count := reader.whole(block, "count", block_path + ".count")
			if (offset < 0 or count < 0 or offset + count > weight_count) and not reader.failed:
				reader.fail(block_path, "The block [%d, %d) lies outside the %d weights." % [offset, offset + count, weight_count])
			blocks.append(Vector2i(offset, count))
	if not reader.failed:
		_check_blocks_cover_the_weights(blocks, reader)


func _check_blocks_cover_the_weights(blocks: Array[Vector2i], reader: RLJsonReader) -> void:
	blocks.sort_custom(func(a: Vector2i, b: Vector2i) -> bool: return a.x < b.x)
	var end := 0
	for block in blocks:
		if block.x < end:
			reader.fail("graph", "Two weight blocks overlap at weight %d." % block.x)
			return
		if block.x > end:
			reader.fail("graph", "The weights [%d, %d) belong to no node." % [end, block.x])
			return
		end = block.x + block.y
	if end != weight_count:
		reader.fail("graph", "The weights [%d, %d) belong to no node." % [end, weight_count])


## Typed reads from parsed JSON. Each problem is a BAD_HEADER diagnostic naming its path.
class RLJsonReader:
	extends RefCounted

	var diagnostics: Array[RLDiagnostic]
	var failed := false


	func _init(diagnostics_: Array[RLDiagnostic]) -> void:
		diagnostics = diagnostics_


	func fail(path: String, message: String) -> void:
		failed = true
		diagnostics.append(RLDiagnostic.make(RLDiagnostic.RLSeverity.ERROR, RLModel.BAD_HEADER, path, message))


	func whole(data: Dictionary, key: String, path: String) -> int:
		var value: Variant = data.get(key)
		if not (value is float or value is int) or float(value) != roundf(float(value)):
			fail(path, "Expected a whole number, got %s." % [value])
			return 0
		return RLModelHeader.int_of(value)


	func number(data: Dictionary, key: String, path: String, fallback: float) -> float:
		var value: Variant = data.get(key, fallback)
		if not (value is float or value is int):
			fail(path, "Expected a number, got %s." % [value])
			return fallback
		return float(value)


	func text(data: Dictionary, key: String, path: String, fallback: Variant = null) -> String:
		var value: Variant = data.get(key, fallback)
		if not (value is String or value is StringName):
			fail(path, "Expected text, got %s." % [value])
			return ""
		return String(value)


	func dictionary(data: Dictionary, key: String, path: String, required := true) -> Dictionary:
		var value: Variant = data.get(key)
		if value == null and not required:
			return {}
		return entry(value, path)


	func list(data: Dictionary, key: String, path: String, required := true) -> Array:
		var value: Variant = data.get(key)
		if value == null and not required:
			return []
		if not value is Array:
			fail(path, "Expected a list.")
			return []
		return value


	func entry(value: Variant, path: String) -> Dictionary:
		if not value is Dictionary:
			fail(path, "Expected an object.")
			return {}
		return value


	func shape(data: Dictionary, key: String, path: String) -> PackedInt32Array:
		var dims := PackedInt32Array()
		var value: Variant = data.get(key)
		if not value is Array or (value as Array).is_empty():
			fail(path, "Expected a list of dimensions.")
			return dims
		for d: Variant in value:
			if not (d is float or d is int) or float(d) < 1.0 or float(d) != roundf(float(d)):
				fail(path, "Every dimension must be a whole number of at least 1.")
				return PackedInt32Array()
			dims.append(RLModelHeader.int_of(d))
		return dims


	static func product(dims: PackedInt32Array) -> int:
		var n := 1
		for d in dims:
			n *= d
		return n
