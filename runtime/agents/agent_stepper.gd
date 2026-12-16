extends Node
## Ticks every GDScript agent in two phases per physics tick (close all, then begin/decide/end), after
## all game code. Created lazily by the first agent (ensure()) and found under Contract.Meta.GD_STEPPER.
## Without .NET it ticks itself; when training, the C# stepper takes over and calls the batch methods
## once per phase per tick. Packed results are reused between ticks. Preloaded, no class_name.
##
## An agent's stepper index is its slot in agents(); a released slot stays null and is never reused, so
## an index names one agent for the stepper's life.

const Contract := preload("res://addons/godot_rl/runtime/rl_contract.gd")
const PRIORITY := 1_000_000_000
const SCRIPT_PATH := "res://addons/godot_rl/runtime/agents/agent_stepper.gd"

var _agents: Array[Node] = []
var _cores: Array[RefCounted] = []
var _driven_externally := false
var _version := 0
## Ticks run (close_all calls).
var ticks := 0
## Batch calls by method name (Contract.Stepper): how often each phase ran.
var batch_calls := {}

var _closed_agents := PackedInt32Array()
var _closed_rewards := PackedFloat32Array()
var _closed_outcomes := PackedInt32Array()
var _closed_final_observations := PackedFloat32Array()
var _closed_episodes := []
var _closed := []

var _decision_agents := PackedInt32Array()
var _decision_observations := PackedFloat32Array()
var _decision_masks := PackedByteArray()
var _decision_stages := PackedInt32Array()
var _decision_table_versions := PackedInt32Array()
var _decisions := []

## Two record sets: one fills while the other is handed out by take_records().
var _records := [_new_records(), _new_records()]
var _filling := 0
## Metric name -> reduce * FORMATS + format, as last declared to C# (sent again only when it changes).
var _declared := {}
const FORMATS := 16


func _init() -> void:
	process_physics_priority = PRIORITY
	_closed.resize(Contract.CloseSlot.COUNT)
	_closed[Contract.CloseSlot.AGENTS] = _closed_agents
	_closed[Contract.CloseSlot.REWARDS] = _closed_rewards
	_closed[Contract.CloseSlot.OUTCOMES] = _closed_outcomes
	_closed[Contract.CloseSlot.FINAL_OBSERVATIONS] = _closed_final_observations
	_closed[Contract.CloseSlot.EPISODES] = _closed_episodes
	_decisions.resize(Contract.DecisionSlot.COUNT)
	_decisions[Contract.DecisionSlot.AGENTS] = _decision_agents
	_decisions[Contract.DecisionSlot.OBSERVATIONS] = _decision_observations
	_decisions[Contract.DecisionSlot.MASKS] = _decision_masks
	_decisions[Contract.DecisionSlot.STAGES] = _decision_stages
	_decisions[Contract.DecisionSlot.TABLE_VERSIONS] = _decision_table_versions


## The stepper of this process. The first call creates it; it joins the tree root on the next physics
## frame (before any node's physics), since the root may be busy adding the scene that holds the agent.
static func ensure(tree: SceneTree) -> Node:
	var stepper := current()
	if stepper != null:
		return stepper
	stepper = load(SCRIPT_PATH).new()
	stepper.name = "RLAgentStepper"
	Engine.set_meta(Contract.Meta.GD_STEPPER, stepper)
	tree.physics_frame.connect(stepper._join.bind(tree.root), CONNECT_ONE_SHOT)
	return stepper


## The stepper of this process; null before the first agent.
static func current() -> Node:
	if not Engine.has_meta(Contract.Meta.GD_STEPPER):
		return null
	var stepper: Variant = Engine.get_meta(Contract.Meta.GD_STEPPER)
	return stepper if is_instance_valid(stepper) else null


func _join(root: Window) -> void:
	if not is_inside_tree():
		root.add_child(self)


func _notification(what: int) -> void:
	if what == NOTIFICATION_PREDELETE and current() == self:
		Engine.remove_meta(Contract.Meta.GD_STEPPER)


func claim(agent: Node) -> int:
	var index := _agents.find(agent)
	if index >= 0:
		return index
	_agents.append(agent)
	_cores.append(agent.call(Contract.Agent.CORE))
	_version += 1
	return _agents.size() - 1


func release(agent: Node) -> void:
	var index := _agents.find(agent)
	if index < 0:
		return
	_agents[index] = null
	_cores[index] = null
	_version += 1


## Every agent by stepper index; null where an agent was released.
func agents() -> Array[Node]:
	return _agents


## Changes whenever an agent is claimed or released.
func version() -> int:
	return _version


## The C# stepper drives this one from now on (true) or no longer (false). A change starts the records afresh:
## metrics are declared again with their next record.
func set_driven_externally(value: bool) -> void:
	if value == _driven_externally:
		return
	_driven_externally = value
	_declared.clear()
	_clear_records(_records[0])
	_clear_records(_records[1])


func is_driven_externally() -> bool:
	return _driven_externally


## Phase 1 for every agent. Columns: Contract.CloseSlot, for the external agents' closed steps.
func close_all() -> Array:
	_count(Contract.Stepper.CLOSE_ALL)
	ticks += 1
	_closed_agents.resize(0)
	_closed_rewards.resize(0)
	_closed_outcomes.resize(0)
	_closed_final_observations.resize(0)
	_closed_episodes.clear()
	for i in _cores.size():
		var core := _cores[i]
		if core == null:
			continue
		core.tick_close()
		if not core.closed_step or not core.is_external():
			continue
		_closed_agents.append(i)
		_closed_rewards.append(core.close_reward)
		_closed_outcomes.append(core.close_outcome)
		if core.close_outcome != Contract.StepOutcome.CONTINUED:
			_closed_final_observations.append_array(core.final_observation())
		if core.ended_summary != null:
			_closed_episodes.append(core.ended_summary.to_slots())
	return _closed


## Phase 2a: begins and observes every agent; locally decided agents act. Columns: Contract.DecisionSlot,
## for the externally decided agents only.
func begin_all() -> Array:
	_count(Contract.Stepper.BEGIN_ALL)
	_decision_agents.resize(0)
	_decision_observations.resize(0)
	_decision_masks.resize(0)
	_decision_stages.resize(0)
	_decision_table_versions.resize(0)
	for i in _cores.size():
		var core := _cores[i]
		if core == null:
			continue
		core.tick_begin()
		if not core.awaits_actions():
			continue
		_decision_agents.append(i)
		_decision_observations.append_array(core.observation())
		_decision_masks.append_array(core.mask())
		_decision_stages.append(core.draw_stage())
		_decision_table_versions.append(core.draw_table_version())
	return _decisions


## Phase 2b: actions in agent units, concatenated in DecisionSlot.AGENTS order.
func apply_actions(values: PackedFloat32Array) -> void:
	_count(Contract.Stepper.APPLY_ACTIONS)
	var offset := 0
	for i in _decision_agents:
		var core := _cores[i]
		if core == null:
			continue
		var size: int = core.action_size()
		if offset + size > values.size():
			break
		core.receive_actions(values, offset)
		offset += size
	if offset != values.size():
		RLLog.error_once(Contract.DiagnosticCodes.CONTRACT_DECISION_LENGTH,
				"Got %d action values for agents that take %d." % [values.size(), offset])


## Phase 2c: _on_actions() and step counts.
func end_all() -> void:
	_count(Contract.Stepper.END_ALL)
	for core in _cores:
		if core != null:
			core.tick_end()


## Game metrics since the last call. Columns: Contract.RecordSlot. Valid until the next call.
func take_records() -> Array:
	_count(Contract.Stepper.TAKE_RECORDS)
	var handed: Array = _records[_filling]
	_filling = 1 - _filling
	_clear_records(_records[_filling])
	return handed


## A game metric of agent `index`; kept only while the C# stepper drives (it reads them per tick). The metric's
## reduce, format and label go with the first record of its name (RLMetric.Reduce and RLMetric.MetricFormat values).
func queue_record(index: int, metric: StringName, reduce: int, format: int, label: String, value: float,
		table_version: int) -> void:
	if not _driven_externally:
		return
	var records: Array = _records[_filling]
	var metadata := reduce * FORMATS + format
	if _declared.get(metric, -1) != metadata:
		_declared[metric] = metadata
		records[Contract.RecordSlot.DECLARED_METRICS].append(metric)
		records[Contract.RecordSlot.DECLARED_REDUCES].append(reduce)
		records[Contract.RecordSlot.DECLARED_FORMATS].append(format)
		records[Contract.RecordSlot.DECLARED_LABELS].append(label)
	records[Contract.RecordSlot.AGENTS].append(index)
	records[Contract.RecordSlot.METRICS].append(metric)
	records[Contract.RecordSlot.VALUES].append(value)
	records[Contract.RecordSlot.TABLE_VERSIONS].append(table_version)


## The self-driven tick (no C# stepper): close_all, begin_all, end_all.
func tick() -> void:
	close_all()
	begin_all()
	end_all()


func _physics_process(_delta: float) -> void:
	if not _driven_externally:
		tick()


func _count(method: StringName) -> void:
	batch_calls[method] = batch_calls.get(method, 0) + 1


static func _new_records() -> Array:
	var records := []
	records.resize(Contract.RecordSlot.COUNT)
	records[Contract.RecordSlot.AGENTS] = PackedInt32Array()
	records[Contract.RecordSlot.METRICS] = PackedStringArray()
	records[Contract.RecordSlot.VALUES] = PackedFloat32Array()
	records[Contract.RecordSlot.TABLE_VERSIONS] = PackedInt32Array()
	records[Contract.RecordSlot.DECLARED_METRICS] = PackedStringArray()
	records[Contract.RecordSlot.DECLARED_REDUCES] = PackedInt32Array()
	records[Contract.RecordSlot.DECLARED_FORMATS] = PackedInt32Array()
	records[Contract.RecordSlot.DECLARED_LABELS] = PackedStringArray()
	return records


static func _clear_records(records: Array) -> void:
	for column in records:
		column.resize(0)
