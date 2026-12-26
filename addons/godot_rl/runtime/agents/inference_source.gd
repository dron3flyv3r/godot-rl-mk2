extends "res://addons/godot_rl/runtime/agents/action_source.gd"
## The inference action source: a trained model, run by the policy the model shares (no .NET needed). bind()
## matches the model to the agent once per model: observation size, then branches by name (by position
## when the model's branches are unnamed) with the same kind, size and option names; a continuous range that differs
## is rescaled (warned once). act() reorders masks into the model's order and values back into the
## agent's. Preloaded, no class_name.

## Error: The model reads a different number of observation values than the agent writes.
## Fix: Play a model trained with this agent's observations, or train again after you changed what the agent observes.
const OBSERVATION_SIZE := &"binding.observation_size"
## Error: The model was trained with a different number of actions than the agent has.
## Fix: Play a model trained with this agent's actions, or train again after you changed the actions.
const BRANCH_COUNT := &"binding.branch_count"
## Error: The model has an action the agent does not have (it was renamed or removed).
## Fix: Play a model trained with this agent's actions, or train again after you changed the actions.
const MISSING_BRANCH := &"binding.missing_branch"
## Error: One of the model's actions differs from the agent's action of that name in kind or size (for example a choice
## with another number of options).
## Fix: Play a model trained with this agent's actions, or train again after you changed the actions.
const BRANCH_KIND := &"binding.branch_kind"
## Error: The options of a choice have other names, or another order, than when the model was trained, so the model would pick
## the wrong ones.
## Fix: Set the options (the enum's members) back to the names and order the model was trained with, or train again.
const CHOICE_OPTIONS := &"binding.choice_options"
## Warning: The model was trained with another range for a range action than the agent declares; its values are rescaled
## to the agent's range.
## Fix: Train again with the agent's range, or set the range back to the one the model was trained with.
const RANGE_RESCALED := &"binding.range_rescaled"

var model: RLModel
var agent: RLPolicyAgent
## The agent's field of each model branch, in model order.
var _fields: Array[RLField] = []
var _model_mask := PackedByteArray()
var _values := PackedFloat32Array()


## False (with diagnostics) when the model does not fit the agent.
func bind(model_: RLModel, actions: RLSchema, observation_size: int, deterministic: bool, seed_: int,
		diagnostics: Array[RLDiagnostic]) -> bool:
	model = model_
	var path := model.resource_path if not model.resource_path.is_empty() else "model"
	var policy := model.shared_policy(diagnostics)
	if policy == null:
		return false
	if model.header.observation_size != observation_size:
		return _refuse(diagnostics, OBSERVATION_SIZE, path, "The model reads %d observation values; the agent writes %d."
				% [model.header.observation_size, observation_size])
	var slots := policy.layout.slots
	if slots.size() != actions.fields.size():
		return _refuse(diagnostics, BRANCH_COUNT, path, "The model has %d action branches; the agent has %d."
				% [slots.size(), actions.fields.size()])
	var by_name := slots.all(func(slot: RLActionLayout.RLSlot) -> bool: return not slot.branch.name.is_empty())
	for i in slots.size():
		var branch := slots[i].branch
		var field := _field_named(actions, branch.name) if by_name else actions.fields[i]
		if field == null:
			return _refuse(diagnostics, MISSING_BRANCH, path, "The agent has no action '%s'." % branch.name)
		if not _same_shape(branch, field):
			return _refuse(diagnostics, BRANCH_KIND, "%s.%s" % [path, branch.name],
					"The model's branch and the agent's field differ in kind or size.")
		var option := _first_other_option(branch, field)
		if option >= 0:
			return _refuse(diagnostics, CHOICE_OPTIONS, "%s.%s" % [path, branch.name],
					"Option %d was '%s' when the model was trained; the agent's is '%s'."
					% [option, branch.labels[option], field.labels[option]])
		if not field.space_discrete and (branch.low != field.low or branch.high != field.high):
			RLLog.warn_once(RANGE_RESCALED, "The model acts in %s..%s; values are rescaled to %s..%s."
					% [branch.low, branch.high, field.low, field.high], "%s.%s" % [path, branch.name])
		_fields.append(field)
	agent = policy.new_agent(seed_)
	agent.deterministic = deterministic
	_model_mask.resize(policy.layout.mask_size)
	_values.resize(actions.size())
	for field in _fields:
		if not field.space_discrete:
			for k in field.size:
				_values[field.offset + k] = clampf(0.0, field.low, field.high)
	return true


## When the network could not run (which is then logged), the last actions again, as far as the mask still allows them.
func act(_runtime: RefCounted, observation: PackedFloat32Array, mask: PackedByteArray) -> PackedFloat32Array:
	var slots := agent.policy.layout.slots
	for i in slots.size():
		for c in slots[i].mask_size:
			_model_mask[slots[i].mask + c] = mask[_fields[i].mask_offset + c]
	var actions := agent.act(observation, _model_mask)
	if actions.is_empty():
		_keep_choices_allowed(mask)
		return _values
	for i in slots.size():
		var slot := slots[i]
		var field := _fields[i]
		for k in field.size:
			var value := actions[slot.value + k]
			if not field.space_discrete and slot.branch.high != slot.branch.low:
				value = field.low + (value - slot.branch.low) * (field.high - field.low) / (slot.branch.high - slot.branch.low)
			_values[field.offset + k] = value
	return _values


func _keep_choices_allowed(mask: PackedByteArray) -> void:
	for field in _fields:
		if field.space_discrete:
			_values[field.offset] = nearest_allowed(mask, field.mask_offset, field.choices, int(_values[field.offset]))


func reset_memory() -> void:
	agent.reset_memory()


static func _field_named(actions: RLSchema, name: StringName) -> RLField:
	for field in actions.fields:
		if field.name == name:
			return field
	return null


static func _same_shape(branch: RLActionBranch, field: RLField) -> bool:
	if (branch.kind == RLActionBranch.RLActionBranchKind.DISCRETE) != field.space_discrete:
		return false
	return branch.size == (field.choices if field.space_discrete else field.size)


## The first option whose name differs between the model and the agent; -1 when none does, or when either has numbered
## options without names.
static func _first_other_option(branch: RLActionBranch, field: RLField) -> int:
	if branch.labels.size() != field.labels.size():
		return -1
	for i in field.labels.size():
		if branch.labels[i] != field.labels[i]:
			return i
	return -1


static func _refuse(diagnostics: Array[RLDiagnostic], code: StringName, path: String, message: String) -> bool:
	diagnostics.append(RLDiagnostic.make(RLDiagnostic.RLSeverity.ERROR, code, path, message))
	return false
