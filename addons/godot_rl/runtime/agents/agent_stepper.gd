extends Node
## Ticks every GDScript agent in two phases per physics tick (close all, then begin/decide/end), after
## all game code. Created lazily by the first agent (ensure()) and found under RLContract.RLMeta.GD_STEPPER.
## Without .NET it ticks itself; when training, the C# stepper takes over and calls the batch methods
## once per phase per tick. Packed results are reused between ticks. Preloaded, no class_name.
##
## An agent's stepper index is its slot in agents(). A released slot is null until the next claim takes
## it, so an index names one agent for as long as version() stays the same.

## Every agent that decides in this tick has its actions and has not acted on them yet. Only while the agents play: a
## training session gives its agents their actions itself.
signal decided()

const RLContract := preload("res://addons/godot_rl/runtime/rl_contract.gd")
const PRIORITY := 1_000_000_000
const SCRIPT_PATH := "res://addons/godot_rl/runtime/agents/agent_stepper.gd"

## Ticks run (close_all calls). Arenas compare it to reset once per tick (RLEnvironment._may_begin).
var ticks := 0

var _agents: Array[Node] = []
var _cores: Array[RefCounted] = []
## Agent node -> its slot.
var _index_of := {}
## Released slots, taken again by the next claims.
var _free := PackedInt32Array()
var _driven_externally := false
var _turns_taken := 0
var _version := 0

var _closed_agents := PackedInt32Array()
var _closed_rewards := PackedFloat32Array()
var _closed_outcomes := PackedInt32Array()
var _closed_final_observations := PackedFloat32Array()
var _closed_episodes := []
## Team rewards wait here for the next close_all(): one paid while steps close counts from the tick on that they close in.
var _paid_teams := PackedInt64Array()
var _paid_amounts := PackedFloat32Array()
var _closed_paid_teams := PackedInt64Array()
var _closed_paid_amounts := PackedFloat32Array()
var _closed := []

var _decision_agents := PackedInt32Array()
var _decision_observations := PackedFloat32Array()
var _decision_masks := PackedByteArray()
var _decision_teams := PackedInt64Array()
## Teams whose match was reset wait here for the next begin_all().
var _over_teams := PackedInt64Array()
var _decision_over_teams := PackedInt64Array()
var _decision_matches := PackedInt64Array()
## Each deciding agent's action size, read at begin_all(), so apply_actions() keeps its rows aligned when
## an agent leaves in between.
var _decision_sizes := PackedInt32Array()
var _decisions := []

## Two record sets: one fills while the other is handed out by take_records().
var _records := [_new_records(), _new_records()]
var _filling := 0
## Metric name -> [reduce * FORMATS + format, id], as last declared to C# (declared again only when it changes).
var _declared := {}
## The id the next declared metric gets: its place in declaration order since the last take-over.
var _next_metric_id := 0
const FORMATS := 16


func _init() -> void:
	process_physics_priority = PRIORITY
	_closed.resize(RLContract.CloseSlot.COUNT)
	_closed[RLContract.CloseSlot.AGENTS] = _closed_agents
	_closed[RLContract.CloseSlot.REWARDS] = _closed_rewards
	_closed[RLContract.CloseSlot.OUTCOMES] = _closed_outcomes
	_closed[RLContract.CloseSlot.FINAL_OBSERVATIONS] = _closed_final_observations
	_closed[RLContract.CloseSlot.EPISODES] = _closed_episodes
	_closed[RLContract.CloseSlot.PAID_TEAMS] = _closed_paid_teams
	_closed[RLContract.CloseSlot.PAID_AMOUNTS] = _closed_paid_amounts
	_decisions.resize(RLContract.DecisionSlot.COUNT)
	_decisions[RLContract.DecisionSlot.AGENTS] = _decision_agents
	_decisions[RLContract.DecisionSlot.OBSERVATIONS] = _decision_observations
	_decisions[RLContract.DecisionSlot.MASKS] = _decision_masks
	_decisions[RLContract.DecisionSlot.TEAMS] = _decision_teams
	_decisions[RLContract.DecisionSlot.OVER_TEAMS] = _decision_over_teams
	_decisions[RLContract.DecisionSlot.MATCHES] = _decision_matches


## The stepper of this process. The first call creates it; it joins the tree root on the next physics
## frame (before any node's physics), since the root may be busy adding the scene that holds the agent.
static func ensure(tree: SceneTree) -> Node:
	var stepper := current()
	if stepper != null:
		return stepper
	stepper = load(SCRIPT_PATH).new()
	stepper.name = "RLAgentStepper"
	Engine.set_meta(RLContract.RLMeta.GD_STEPPER, stepper)
	tree.physics_frame.connect(stepper._join.bind(tree.root), CONNECT_ONE_SHOT)
	return stepper


## The stepper of this process; null before the first agent.
static func current() -> Node:
	if not Engine.has_meta(RLContract.RLMeta.GD_STEPPER):
		return null
	var stepper: Variant = Engine.get_meta(RLContract.RLMeta.GD_STEPPER)
	return stepper if is_instance_valid(stepper) else null


func _join(root: Window) -> void:
	if not is_inside_tree():
		root.add_child(self)
	RLGameLink.ensure(root)


func _notification(what: int) -> void:
	if what == NOTIFICATION_PREDELETE and current() == self:
		Engine.remove_meta(RLContract.RLMeta.GD_STEPPER)


## The agent's slot: a released one when there is one, else a new one at the end.
func claim(agent: Node) -> int:
	if _index_of.has(agent):
		return _index_of[agent]
	var index := _agents.size()
	if _free.is_empty():
		_agents.append(agent)
		_cores.append(agent.call(RLContract.RLAgentContract.CORE))
	else:
		index = _free[_free.size() - 1]
		_free.resize(_free.size() - 1)
		_agents[index] = agent
		_cores[index] = agent.call(RLContract.RLAgentContract.CORE)
	_index_of[agent] = index
	_version += 1
	return index


func release(agent: Node) -> void:
	if not _index_of.has(agent):
		return
	var index: int = _index_of[agent]
	_index_of.erase(agent)
	_agents[index] = null
	_cores[index] = null
	_free.append(index)
	_version += 1


## The next turn for an agent that spreads its decisions. Slots would not do: agents that spread may all sit a period apart.
func take_turn() -> int:
	_turns_taken += 1
	return _turns_taken


## Every agent by stepper index; null in a released slot no agent took again.
func agents() -> Array[Node]:
	return _agents


## Whether the agent of `core` is claimed now, so in the tree.
func has_core(core: RefCounted) -> bool:
	var index: int = core.stepper_index()
	return index >= 0 and index < _cores.size() and _cores[index] == core


## Changes whenever an agent is claimed or released.
func version() -> int:
	return _version


## The C# stepper drives this one from now on (true) or no longer (false). A change starts the records afresh:
## metrics are declared again (with new ids) with their next record.
func set_driven_externally(value: bool) -> void:
	if value == _driven_externally:
		return
	_driven_externally = value
	_declared.clear()
	_next_metric_id = 0
	_paid_teams.resize(0)
	_paid_amounts.resize(0)
	_over_teams.resize(0)
	_clear_records(_records[0])
	_clear_records(_records[1])


func is_driven_externally() -> bool:
	return _driven_externally


## Phase 1 for every agent. Columns: RLContract.CloseSlot, for the external agents' closed steps.
func close_all() -> Array:
	ticks += 1
	_closed_agents.resize(0)
	_closed_rewards.resize(0)
	_closed_outcomes.resize(0)
	_closed_final_observations.resize(0)
	_closed_episodes.clear()
	_take_paid()
	for core in _cores:
		if core != null:
			core.tick_close()
	for i in _cores.size():
		var core := _cores[i]
		if core == null:
			continue
		core.reopen_when_held()
		if not core.closed_step or not core.is_external():
			continue
		_closed_agents.append(i)
		_closed_rewards.append(core.close_reward)
		_closed_outcomes.append(core.close_outcome)
		if core.close_outcome != RLContract.StepOutcome.CONTINUED:
			_closed_final_observations.append_array(core.final_observation())
		if core.ended_summary != null:
			_closed_episodes.append(core.ended_summary.to_slots())
	return _closed


## Phase 2a: begins every agent, then observes with every one that decides; locally decided agents act. Columns: RLContract.DecisionSlot,
## for the externally decided agents only.
func begin_all() -> Array:
	_decision_agents.resize(0)
	_decision_observations.resize(0)
	_decision_masks.resize(0)
	_decision_teams.resize(0)
	_decision_matches.resize(0)
	_decision_sizes.resize(0)
	for core in _cores:
		if core != null:
			core.tick_begin()
	for core in _cores:
		if core != null:
			core.prepare_observation()
	for i in _cores.size():
		var core := _cores[i]
		if core == null:
			continue
		core.tick_decide()
		if not core.awaits_actions():
			continue
		_decision_agents.append(i)
		_decision_observations.append_array(core.observation())
		_decision_masks.append_array(core.mask())
		_decision_teams.append(core.team_id())
		_decision_sizes.append(core.action_size())
	_decision_over_teams.resize(0)
	_decision_over_teams.append_array(_over_teams)
	_over_teams.resize(0)
	return _decisions


## Phase 2b: the first `count` values are actions in agent units, concatenated in DecisionSlot.AGENTS order
## (the caller reuses a longer array). An agent that left since begin_all() still takes its row.
func apply_actions(values: PackedFloat32Array, count: int) -> void:
	var offset := 0
	for row in _decision_agents.size():
		var size := _decision_sizes[row]
		if offset + size > count:
			break
		var core := _cores[_decision_agents[row]]
		if core != null and core.awaits_actions():
			core.receive_actions(values, offset)
		offset += size
	var expected := 0
	for size in _decision_sizes:
		expected += size
	if count != expected:
		RLLog.error_once(RLContract.RLDiagnosticCodes.CONTRACT_DECISION_LENGTH,
				"Got %d action values for agents that take %d." % [count, expected])


## Phase 2c: _on_actions() and step counts.
func end_all() -> void:
	for core in _cores:
		if core != null:
			core.tick_end()


## A whole team was paid, for the C# stepper: a team algorithm credits members that are already done with it too.
func queue_team_reward(team: Node, amount: float) -> void:
	if not _driven_externally:
		return
	_paid_teams.append(team.get_instance_id())
	_paid_amounts.append(amount)


## The team's match is over: what it earns from now on belongs to the next one.
func queue_team_over(team_id: int) -> void:
	if _driven_externally:
		_over_teams.append(team_id)


## A match began in the environment, after its _on_reset(); `result` is how the one before ended, null before the first.
func queue_match(environment: Node, result: RLMatchResult, was_decided: bool) -> void:
	if not _driven_externally:
		return
	var ranks: Dictionary[int, int] = {}
	if result != null:
		ranks = result._ranks_by_id()
	var members: Array[Node] = environment._agents_of_the_match()
	members = members.filter(func(agent: Node) -> bool: return agent.behavior != null)
	_decision_matches.append(environment.get_instance_id())
	_decision_matches.append(int(was_decided))
	_decision_matches.append(ranks.size())
	_decision_matches.append(members.size())
	for side in ranks:
		_decision_matches.append(side)
		_decision_matches.append(ranks[side])
	for agent in members:
		_decision_matches.append(RL.side_of(agent).get_instance_id())
		_decision_matches.append(agent.behavior.get_instance_id())
		_decision_matches.append(int(_starts(agent)))


static func _starts(agent: Node) -> bool:
	var core: RefCounted = agent.call(RLContract.RLAgentContract.CORE)
	return core.awaits_begin() or core.is_joining()


func _take_paid() -> void:
	_closed_paid_teams.resize(0)
	_closed_paid_amounts.resize(0)
	_closed_paid_teams.append_array(_paid_teams)
	_closed_paid_amounts.append_array(_paid_amounts)
	_paid_teams.resize(0)
	_paid_amounts.resize(0)


## Game metrics since the last call. Columns: RLContract.RecordSlot. Valid until the next call.
func take_records() -> Array:
	var handed: Array = _records[_filling]
	_filling = 1 - _filling
	_clear_records(_records[_filling])
	return handed


## A game metric of agent `index`; kept only while the C# stepper drives (it reads them per tick). The metric's
## reduce, format and label go with the first record of its name (RLMetric.RLReduce and RLMetric.RLMetricFormat
## values), which also gives the name its id; RecordSlot.METRICS carries ids.
func queue_record(index: int, metric: StringName, reduce: int, format: int, label: String, value: float,
		table_version: int) -> void:
	if not _driven_externally:
		return
	var records: Array = _records[_filling]
	var metadata := reduce * FORMATS + format
	var declared: Array = _declared.get(metric, [])
	if declared.is_empty() or declared[0] != metadata:
		declared = [metadata, _next_metric_id]
		_next_metric_id += 1
		_declared[metric] = declared
		records[RLContract.RecordSlot.DECLARED_METRICS].append(metric)
		records[RLContract.RecordSlot.DECLARED_REDUCES].append(reduce)
		records[RLContract.RecordSlot.DECLARED_FORMATS].append(format)
		records[RLContract.RecordSlot.DECLARED_LABELS].append(label)
	records[RLContract.RecordSlot.AGENTS].append(index)
	records[RLContract.RecordSlot.METRICS].append(declared[1])
	records[RLContract.RecordSlot.VALUES].append(value)
	records[RLContract.RecordSlot.TABLE_VERSIONS].append(table_version)


## The self-driven tick (no C# stepper): close_all, begin_all, end_all.
func tick() -> void:
	close_all()
	begin_all()
	decided.emit()
	end_all()


func _physics_process(_delta: float) -> void:
	if not _driven_externally:
		tick()


static func _new_records() -> Array:
	var records := []
	records.resize(RLContract.RecordSlot.COUNT)
	records[RLContract.RecordSlot.AGENTS] = PackedInt32Array()
	records[RLContract.RecordSlot.METRICS] = PackedInt32Array()
	records[RLContract.RecordSlot.VALUES] = PackedFloat32Array()
	records[RLContract.RecordSlot.TABLE_VERSIONS] = PackedInt32Array()
	records[RLContract.RecordSlot.DECLARED_METRICS] = PackedStringArray()
	records[RLContract.RecordSlot.DECLARED_REDUCES] = PackedInt32Array()
	records[RLContract.RecordSlot.DECLARED_FORMATS] = PackedInt32Array()
	records[RLContract.RecordSlot.DECLARED_LABELS] = PackedStringArray()
	return records


static func _clear_records(records: Array) -> void:
	for column in records:
		column.resize(0)
