extends RefCounted
## Whether a model was trained for what an agent sees and does. Preloaded, no class_name.

const RLInferenceSource := preload("res://addons/godot_rl/runtime/agents/inference_source.gd")
const SpecKeys := preload("res://addons/godot_rl/runtime/agents/spec_keys.gd")


## The actions are compared first: only an agent that has them is asked for its observations.
static func is_for(model: RLModel, core: RefCounted) -> bool:
	var actions: RLActionSet = core.action_set()
	if actions == null or not _has_actions(model.header, actions.schema()):
		return false
	var spec: Dictionary = core.observation_spec()
	var size: int = spec[SpecKeys.RLObservationSpec.SIZE]
	if not _reads(model.header, spec, size):
		return false
	var problems: Array[RLDiagnostic] = []
	return RLInferenceSource.new().bind(model, actions.schema(), size, true, 0, problems)


static func _has_actions(header: RLModelHeader, schema: RLSchema) -> bool:
	return header.actions.size() == schema.fields.size() and header.branches().all(func(branch: RLActionBranch) -> bool:
		return branch.name.is_empty() or schema.fields.any(func(field: RLField) -> bool: return field.name == branch.name))


## The same inputs in size and shape. Their names may differ: a sensor or a value renamed after the training is nothing to the network.
static func _reads(header: RLModelHeader, spec: Dictionary, size: int) -> bool:
	if size != header.observation_size:
		return false
	var tensors: Array = spec[SpecKeys.RLObservationSpec.TENSORS]
	var read := header.observation_inputs.filter(func(input: Dictionary) -> bool: return input["name"] != RLInputs.VECTOR)
	if read.size() != tensors.size():
		return false
	for i in tensors.size():
		if read[i]["shape"] != tensors[i][SpecKeys.RLObservationSpec.TENSOR_SHAPE]:
			return false
	return true


## Whether the agent also names what it sees as the model does. Where both kinds are in a scene, only these are what it was trained for.
static func has_same_names(model: RLModel, core: RefCounted) -> bool:
	var spec: Dictionary = core.observation_spec()
	var names: PackedStringArray = spec[SpecKeys.RLObservationSpec.NAMES]
	if not names.is_empty() and not model.header.observation_names.is_empty() and names != model.header.observation_names:
		return false
	var read := model.header.observation_inputs.filter(func(input: Dictionary) -> bool: return input["name"] != RLInputs.VECTOR)
	var tensors: Array = spec[SpecKeys.RLObservationSpec.TENSORS]
	return range(tensors.size()).all(func(i: int) -> bool:
		return String(read[i]["name"]) == String(tensors[i][SpecKeys.RLObservationSpec.TENSOR_NAME]))
