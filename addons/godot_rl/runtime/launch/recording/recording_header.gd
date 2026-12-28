extends RefCounted
## The JSON header of a recording: what the agents see and do, in the form of a model header, and the model that played.
## The C# reader (core/Tools/Recordings) reads the same keys. Preloaded, no class_name.

const CoreJson := preload("res://addons/godot_rl/runtime/inference/core_json.gd")
const ModelRun := preload("res://addons/godot_rl/runtime/inference/model_run.gd")
const SpecKeys := preload("res://addons/godot_rl/runtime/agents/spec_keys.gd")

const OBSERVATION := "observation"
const ACTIONS := "actions"
## Null when no model played.
const MODEL := "model"
const BEHAVIOR := "behavior"
const SCENE := "scene"
## UTC, as 2026-12-27T10:00:00Z.
const CREATED := "created"
## How many agents the recorded behavior had when the recording began.
const AGENTS := "agents"
## The observations are as the network gets them, not as the game wrote them.
const SCALED := "scaled"


class RLModelKeys:
	const FILE := "file"
	## The hash of the network in the model's signature.
	const SIGNATURE := "signature"
	## SHA-256 of the weights as they are in the model file.
	const WEIGHTS := "weights"
	## The name of the run the model is from. Only when it is known.
	const RUN := "run"
	## Whether the model brings its observations to one scale itself, so that their ranges matter little to it.
	const SCALES_INPUTS := "scales_inputs"


class RLInputKeys:
	const SIZE := "size"
	const NAMES := "names"
	## For each value of the vector the [low, high] that was scaled to -1..1; null for one that is as the game gave it.
	const RANGES := "ranges"
	const INPUTS := "inputs"
	const NAME := "name"
	const SHAPE := "shape"
	## Only when true.
	const IMAGE := "image"
	## The [low, high] of a tensor that was scaled to -1..1. Only when it was.
	const RANGE := "range"


## `core` is the first agent recorded; `model` is model_of(), or null.
static func text_for(core: RefCounted, model: Variant, scene: String, agents: int) -> String:
	return CoreJson.text_of({
		OBSERVATION: observation_of(core.observation_spec(), core.observation_writer()),
		ACTIONS: core.action_spec()[SpecKeys.RLActionBranchKeys.BRANCHES],
		MODEL: model,
		BEHAVIOR: behavior_of(core),
		SCENE: scene,
		CREATED: Time.get_datetime_string_from_system(true) + "Z",
		AGENTS: agents,
		SCALED: true,
	})


## The name of the agent's behavior; empty without one.
static func behavior_of(core: RefCounted) -> String:
	var behavior: RLBehavior = core.behavior()
	return behavior.get_display_name() if behavior != null else ""


## `file` is where the model was read from.
static func model_of(model: RLModel, file: String) -> Dictionary:
	var entry := {
		RLModelKeys.FILE: file.get_file(),
		RLModelKeys.SIGNATURE: String(model.header.signature.get("network", "")),
		RLModelKeys.WEIGHTS: _hash(model.weights.to_byte_array()),
		RLModelKeys.SCALES_INPUTS: model.header.scales_inputs(),
	}
	var run := ModelRun.name_of(model.header.metadata, file)
	if not run.is_empty():
		entry[RLModelKeys.RUN] = run
	return entry


## `writer` wrote the observations of `spec`.
static func observation_of(spec: Dictionary, writer: RLObservationWriter) -> Dictionary:
	var inputs: Array[Dictionary] = []
	var in_tensors := 0
	var tensors: Array = spec[SpecKeys.RLObservationSpec.TENSORS]
	for i in tensors.size():
		var tensor: Dictionary = tensors[i]
		var shape: PackedInt32Array = tensor[SpecKeys.RLObservationSpec.TENSOR_SHAPE]
		in_tensors += RLModelHeader.RLJsonReader.product(shape)
		var input := {RLInputKeys.NAME: String(tensor[SpecKeys.RLObservationSpec.TENSOR_NAME]), RLInputKeys.SHAPE: shape}
		if tensor[SpecKeys.RLObservationSpec.TENSOR_IS_IMAGE]:
			input[RLInputKeys.IMAGE] = true
		var key := writer.tensor_keys[writer.tensor_order()[i]]
		var scaled_from: Variant = _range_of(Vector2(key.low, key.high)) if key.scaled and not key.is_image else null
		if scaled_from != null:
			input[RLInputKeys.RANGE] = scaled_from
		inputs.append(input)
	var size: int = spec[SpecKeys.RLObservationSpec.SIZE]
	if size > in_tensors:
		inputs.push_front({RLInputKeys.NAME: String(RLInputs.VECTOR), RLInputKeys.SHAPE: [size - in_tensors]})
	return {RLInputKeys.SIZE: size, RLInputKeys.NAMES: spec[SpecKeys.RLObservationSpec.NAMES],
			RLInputKeys.RANGES: _ranges_of(writer), RLInputKeys.INPUTS: inputs}


static func _ranges_of(writer: RLObservationWriter) -> Array:
	return Array(writer.ranges).map(_range_of)


## Null for a value that was not scaled, and for ends that are infinite or the same as 32-bit floats: nothing can be scaled back with those.
static func _range_of(ends: Vector2) -> Variant:
	if ends == RLObservationWriter.NOT_SCALED or not ends.is_finite() or ends.x >= ends.y:
		return null
	return [ends.x, ends.y]


static func _hash(bytes: PackedByteArray) -> String:
	var hashing := HashingContext.new()
	hashing.start(HashingContext.HASH_SHA256)
	if not bytes.is_empty():
		hashing.update(bytes)
	return hashing.finish().hex_encode()
