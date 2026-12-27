extends RefCounted
## The JSON header of a recording: what the agents see and do, in the form of a model header, and the model that played.
## The C# reader (core/Tools/Recordings) reads the same keys. Preloaded, no class_name.

const CoreJson := preload("res://addons/godot_rl/runtime/inference/core_json.gd")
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


class RLInputKeys:
	const SIZE := "size"
	const NAMES := "names"
	const INPUTS := "inputs"
	const NAME := "name"
	const SHAPE := "shape"
	## Only when true.
	const IMAGE := "image"


## `core` is the first agent recorded.
static func text_for(core: RefCounted, model: Dictionary, scene: String, agents: int) -> String:
	return CoreJson.text_of({
		OBSERVATION: observation_of(core.observation_spec()),
		ACTIONS: core.action_spec()[SpecKeys.RLActionBranchKeys.BRANCHES],
		MODEL: model if not model.is_empty() else null,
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
	return {
		RLModelKeys.FILE: file.get_file(),
		RLModelKeys.SIGNATURE: String(model.header.signature.get("network", "")),
		RLModelKeys.WEIGHTS: _hash(model.weights.to_byte_array()),
	}


static func observation_of(spec: Dictionary) -> Dictionary:
	var inputs: Array[Dictionary] = []
	var in_tensors := 0
	for tensor: Dictionary in spec[SpecKeys.RLObservationSpec.TENSORS]:
		var shape: PackedInt32Array = tensor[SpecKeys.RLObservationSpec.TENSOR_SHAPE]
		in_tensors += RLModelHeader.RLJsonReader.product(shape)
		var input := {RLInputKeys.NAME: String(tensor[SpecKeys.RLObservationSpec.TENSOR_NAME]), RLInputKeys.SHAPE: shape}
		if tensor[SpecKeys.RLObservationSpec.TENSOR_IS_IMAGE]:
			input[RLInputKeys.IMAGE] = true
		inputs.append(input)
	var size: int = spec[SpecKeys.RLObservationSpec.SIZE]
	if size > in_tensors:
		inputs.push_front({RLInputKeys.NAME: String(RLInputs.VECTOR), RLInputKeys.SHAPE: [size - in_tensors]})
	return {RLInputKeys.SIZE: size, RLInputKeys.NAMES: spec[SpecKeys.RLObservationSpec.NAMES], RLInputKeys.INPUTS: inputs}


static func _hash(bytes: PackedByteArray) -> String:
	var hashing := HashingContext.new()
	hashing.start(HashingContext.HASH_SHA256)
	if not bytes.is_empty():
		hashing.update(bytes)
	return hashing.finish().hex_encode()
