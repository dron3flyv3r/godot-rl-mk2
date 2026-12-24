@tool
class_name RLRunUpdateSize
extends RLRunSection
## How big each update is (run.json and status section "update_size"): Steps per update as set, the per-agent step
## floor and how it is set, the agents counted, and the steps an update actually uses (more than Steps per update when
## agents × floor is larger). Absent (every value null or zero) for a trainer without an update size.


class RLKeys:
	const SECTION := "update_size"
	const STEPS_PER_UPDATE := "steps_per_update"
	const FLOOR_MODE := "floor_mode"
	const FLOOR := "floor"
	const AGENTS := "agents"
	const USED_PER_UPDATE := "used_per_update"


## How the floor is set. Mirrors GodotRL.Data.StepFloorMode.
enum FloorMode { AUTO, OFF, FIXED }

var steps_per_update: Variant = null
var floor_mode := FloorMode.AUTO
## Steps per agent; 0 for none.
var floor_steps := 0
var agents := 0
var used_per_update: Variant = null


func key() -> StringName:
	return RLKeys.SECTION


func read(data: Dictionary) -> void:
	steps_per_update = whole_or_null(data.get(RLKeys.STEPS_PER_UPDATE))
	floor_mode = FloorMode.get(text_of(data, RLKeys.FLOOR_MODE, "auto").to_upper(), FloorMode.AUTO)
	floor_steps = int(data.get(RLKeys.FLOOR, 0))
	agents = int(data.get(RLKeys.AGENTS, 0))
	used_per_update = whole_or_null(data.get(RLKeys.USED_PER_UPDATE))


## True when the floor made the update bigger than Steps per update.
func floor_raises_update() -> bool:
	return steps_per_update != null and used_per_update != null and int(used_per_update) > int(steps_per_update)


func steps_per_agent() -> int:
	return floori(float(used_per_update) / agents) if used_per_update != null and agents > 0 else 0
