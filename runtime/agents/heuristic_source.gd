extends "res://addons/godot_rl/runtime/agents/action_source.gd"
## The heuristic action source: the agent's _heuristic() fills its action set; continuous values are
## clamped into their range, and a forbidden choice becomes the nearest allowed one (warned once per
## agent and field). Preloaded, no class_name.

## Warning: Your _heuristic() picked a choice the mask forbids; the nearest allowed choice is used instead.
## Fix: In _heuristic(), pick only choices that are allowed in that moment.
const CHOICE_FORBIDDEN := &"agent.heuristic_choice_forbidden"


func act(runtime: RefCounted, _observation: PackedFloat32Array, mask: PackedByteArray) -> PackedFloat32Array:
	var body: Node = runtime.body()
	body._heuristic()
	var actions: RLActionSet = runtime.action_set()
	var values := actions.get_values()
	for field in actions.schema().fields:
		if field.space_discrete:
			var choice := clampi(roundi(values[field.offset]), 0, field.choices - 1)
			var allowed := nearest_allowed(mask, field.mask_offset, field.choices, choice)
			if allowed != choice and allowed >= 0:
				RLLog.warn_once(CHOICE_FORBIDDEN, "The heuristic picked a forbidden choice; using the nearest allowed one.",
						"%s.%s" % [body.get_path(), field.name])
				choice = allowed
			values[field.offset] = choice
		else:
			for k in field.size:
				values[field.offset + k] = clampf(values[field.offset + k], field.low, field.high)
	return values
