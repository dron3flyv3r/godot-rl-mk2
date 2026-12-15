extends Node
## Ticks every GDScript agent in two phases per physics tick (close all, then begin/decide/end), after
## all game code. Created lazily by the first agent (ensure()) and found under Contract.Meta.GD_STEPPER.
## Without .NET it ticks itself; when training, the C# stepper takes over and calls the batch methods
## once per phase per tick. Packed results are reused between ticks. Preloaded, no class_name.

const Contract := preload("res://addons/godot_rl/runtime/rl_contract.gd")
const PRIORITY := 1_000_000_000

var _agents: Array[Node] = []
var _driven_externally := false


func _init() -> void:
	process_physics_priority = PRIORITY


## The stepper of this process, created under the tree root on first use.
static func ensure(tree: SceneTree) -> Node:
	push_error("agent_stepper.ensure: not implemented")
	return null


func claim(agent: Node) -> int:
	if not _agents.has(agent):
		_agents.append(agent)
	return _agents.find(agent)


func release(agent: Node) -> void:
	_agents.erase(agent)


func agents() -> Array[Node]:
	return _agents


## The C# stepper drives this one from now on.
func set_driven_externally(value: bool) -> void:
	_driven_externally = value


## Phase 1 for every agent. Columns: Contract.CloseSlot.
func close_all() -> Array:
	push_error("agent_stepper.close_all: not implemented")
	return []


## Phase 2a: begins and observes every agent; locally decided agents act. Columns: Contract.DecisionSlot,
## for the externally decided agents only.
func begin_all() -> Array:
	push_error("agent_stepper.begin_all: not implemented")
	return []


## Phase 2b: actions in agent units, concatenated in DecisionSlot.AGENTS order.
func apply_actions(values: PackedFloat32Array) -> void:
	push_error("agent_stepper.apply_actions: not implemented")


## Phase 2c: _on_actions(), step counts, max-steps truncation.
func end_all() -> void:
	push_error("agent_stepper.end_all: not implemented")


## Game metrics since the last call. Columns: Contract.RecordSlot.
func take_records() -> Array:
	push_error("agent_stepper.take_records: not implemented")
	return []


## The self-driven tick (no C# stepper): close_all, begin_all, end_all.
func tick() -> void:
	push_error("agent_stepper.tick: not implemented")
