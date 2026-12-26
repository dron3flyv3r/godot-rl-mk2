@tool
class_name RLRunShape
extends RLRunSection
## What a run trains (run.json and status section "shape"): the observation size, the action branches and their
## sizes, and when known the conditions its agents decide under: decision period, repeated actions and physics tick
## rate (null when the agents differed or the run had no engine).


class RLKeys:
	const SECTION := "shape"
	const OBSERVATION_SIZE := "observation_size"
	const ACTION_BRANCHES := "action_branches"
	const ACTION_SIZES := "action_sizes"
	const CONTINUOUS_ACTIONS := "continuous_actions"
	const DECISION_PERIOD := "decision_period"
	const REPEAT_ACTIONS := "repeat_actions"
	const PHYSICS_TICKS_PER_SECOND := "physics_ticks_per_second"
	const ON_REQUEST := "on_request"


var observation_size := 0
var action_branches := 0
var action_sizes := PackedInt32Array()
## How many continuous values the agents choose; null in a run from before this was written.
var continuous_actions: Variant = null
var decision_period: Variant = null
var repeat_actions: Variant = null
var physics_ticks_per_second: Variant = null
## The agents decided only when the game asked.
var on_request := false


func key() -> StringName:
	return RLKeys.SECTION


func read(data: Dictionary) -> void:
	observation_size = int(data.get(RLKeys.OBSERVATION_SIZE, 0))
	action_branches = int(data.get(RLKeys.ACTION_BRANCHES, 0))
	action_sizes = PackedInt32Array(data.get(RLKeys.ACTION_SIZES, []))
	continuous_actions = whole_or_null(data.get(RLKeys.CONTINUOUS_ACTIONS))
	decision_period = whole_or_null(data.get(RLKeys.DECISION_PERIOD))
	var repeat: Variant = data.get(RLKeys.REPEAT_ACTIONS)
	repeat_actions = repeat if repeat is bool else null
	physics_ticks_per_second = whole_or_null(data.get(RLKeys.PHYSICS_TICKS_PER_SECOND))
	on_request = data.get(RLKeys.ON_REQUEST, false) == true


## Decisions per second ("15 decisions/s"); null when the conditions are unknown or the game asked.
func decisions_per_second() -> Variant:
	if on_request or decision_period == null or physics_ticks_per_second == null:
		return null
	return float(physics_ticks_per_second) / int(decision_period)
