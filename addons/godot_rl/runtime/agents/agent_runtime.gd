@tool
extends RefCounted
## The agent core every GDScript agent node returns from _rl_core(). The GDScript stepper ticks it
## (driven by the C# stepper in a batch when training, on its own otherwise); C# reaches it only
## through the Core names in rl_contract.gd. Preloaded, no class_name.
##
## One tick: tick_close() (the open step closes when due: rewards, step penalty, max decisions, outcome,
## episode end), then tick_begin() (episode begin after the environment reset), prepare_observation() (its sensors ask
## for what they need), tick_decide() (observation, mask, and a decision by the action source, or by the outside decider
## when external), then tick_end() (_on_actions()). The stepper finishes each for every agent before the next, so all
## agents observe the same moment.

const SECONDS_UNASKED := 60.0
const RLContract := preload("res://addons/godot_rl/runtime/rl_contract.gd")
const EpisodeStateMachine := preload("res://addons/godot_rl/runtime/agents/episode_state_machine.gd")
const RewardLedger := preload("res://addons/godot_rl/runtime/agents/reward_ledger.gd")
const AgentStepper := preload("res://addons/godot_rl/runtime/agents/agent_stepper.gd")
const ActionSource := preload("res://addons/godot_rl/runtime/agents/action_source.gd")
const HeuristicSource := preload("res://addons/godot_rl/runtime/agents/heuristic_source.gd")
const RLRandomSource := preload("res://addons/godot_rl/runtime/agents/random_source.gd")
const RLInferenceSource := preload("res://addons/godot_rl/runtime/agents/inference_source.gd")
const ExternalSource := preload("res://addons/godot_rl/runtime/agents/external_source.gd")
const SpecKeys := preload("res://addons/godot_rl/runtime/agents/spec_keys.gd")
const AgentSettings := preload("res://addons/godot_rl/runtime/agents/agent_settings.gd")
const RLSensorCollector := preload("res://addons/godot_rl/runtime/sensors/sensor_collector.gd")
const DecisionTurn := preload("res://addons/godot_rl/runtime/agents/decision_turn.gd")
const PhysicsTicks := preload("res://addons/godot_rl/runtime/agents/physics_ticks.gd")
const TeamMembership := preload("res://addons/godot_rl/runtime/teams/team_membership.gd")

## Error: The agent's _collect_observations() wrote no values, so it has nothing to see.
## Fix: Write observations in the agent's _collect_observations() (obs.add with a key), or add a sensor under the agent.
const NO_OBSERVATIONS := &"agent.no_observations"
## Error: The agent wrote a different number of observation values, or its keys in another order, than at its first decision.
## Fix: Write the same observations at every decision: the same keys, in the same order, each with the same size, in every
## branch of your code.
const OBSERVATION_CHANGED := &"agent.observation_changed"
## Error: The agent's action mask forbids every choice of one action, so there is nothing left to pick.
## Fix: Leave at least one choice of each action allowed when you forbid choices.
const ALL_CHOICES_FORBIDDEN := &"agent.all_choices_forbidden"
## Warning: A reward came in outside an episode (in _on_episode_begin() or during a reset) and is ignored.
## Fix: Give rewards between an episode's start and its end only, for example in _on_actions(); end the previous episode
## before rewarding the next.
const REWARD_OUTSIDE_EPISODE := &"agent.reward_outside_episode"
## Error: The behavior's Mode is Inference, but its Model is empty, so the agent cannot act.
## Fix: Set the behavior's Model to a trained .rlmodel file (Use Model… on the Runs page does it), or set Mode to Train
## or Heuristic.
const NO_MODEL := &"agent.no_model"
## Warning: An agent's behavior is in Train mode, but no training session runs, so it acts at random.
## Fix: Train from the Train menu (or play a scene with an RLAcademy), or set the behavior's Mode to Inference or
## Heuristic to play.
const RANDOM_WITHOUT_TRAINING := &"agent.random_without_training"
## Warning: pause() was called on an agent that is not in an episode, so it does nothing.
## Fix: Call pause() while the agent plays, for example in its _on_episode_begin(). To keep an agent out of the match, use
## sit_out() in the environment's _on_reset().
const PAUSE_OUTSIDE_EPISODE := &"agent.pause_outside_episode"
## Warning: An agent that trains decides only on request, and nobody has asked it for a minute of game time, so it learns nothing.
## Fix: Add an RLTurnOrder to its environment or call request_decision(). For decisions at a steady rate, set Decision Mode
## to Periodic.
const NEVER_ASKED := &"agent.never_asked"
## Warning: The behavior of an agent that is being trained was replaced, and training goes on with the old one.
## Fix: Give the body one agent for each behavior and switch with hand_over_to(). Turn off Starts In Match on the ones that
## play later.
const BEHAVIOR_CHANGED := &"agent.behavior_changed"

static var STEP_PENALTY := RLRewardSource.new(RLStd.RLRewards.STEP_PENALTY)

## The agent leaf this core runs. Its parent, when a physics body, is the agent's body (RLContract.RLMeta.AGENT_OF_BODY).
var _body: Node
## Written by the leaf's exports.
var settings := AgentSettings.new()
var _behavior: RLBehavior
var _episode := EpisodeStateMachine.new()
var _ledger := RewardLedger.new()
var _writer := RLObservationWriter.new()
var _sensors: RLSensorCollector
var _external := false
var _model_override: RLModel
## The current episode's draw: RLContract.RLParamDraw keys; empty without a curriculum.
var _param_draw := {}

var _stepper: Node
var _index := -1
var _environment: RLEnvironment
var _membership := TeamMembership.new()
var _actions: RLActionSet
var _setup_done := false
var _components: Array[RLAgentComponent] = []

var _observation := PackedFloat32Array()
## Locked by the first collected row; -1 before.
var _observation_size := -1
var _tensor_layout: Array[Dictionary] = []
var _final_observation := PackedFloat32Array()
var _mask := PackedByteArray()

var _heuristic := HeuristicSource.new()
var _random: RLRandomSource
var _inference: RLInferenceSource
## The policy of the model this agent will play, made while the scene loads; _inference holds it from the first decision on.
var _loaded_policy: RLPolicy
var _external_source := ExternalSource.new()
## The game's heuristic plays this agent whatever its behavior says: a self-play opponent, or a side you play yourself.
var _plays_heuristic := false
## A model that failed to bind; retried only when the model changes.
var _failed_model: RLModel

var _has_ever_decided := false
var _ticks_unasked := 0
var _decision_due := false
## The open step was closed and reopened, so its penalty and components have been counted.
var _is_step_charged := false
## Set by tick_begin(): the agent observes and decides this tick.
var _is_deciding := false
var _decided := false
var _awaiting_actions := false
var _turn := DecisionTurn.new()

## Phase 1 results, read by the stepper right after tick_close().
var closed_step := false
var close_reward := 0.0
var close_outcome: RLContract.StepOutcome = RLContract.StepOutcome.CONTINUED
## The episode that ended in phase 1 of this tick; null otherwise.
var ended_summary: RLEpisodeSummary


func _init(body_: Node) -> void:
	_body = body_
	_sensors = RLSensorCollector.new(body_)


func body() -> Node:
	return _body


func behavior() -> RLBehavior:
	return _behavior


func set_behavior(value: RLBehavior) -> void:
	if _external and value != _behavior:
		RLLog.warn_once(BEHAVIOR_CHANGED, "The behavior changed during training; training keeps the old one.", _path())
	_behavior = value
	_load_policy()


func decision_mode() -> RLBehavior.DecisionMode:
	return settings.effective_decision_mode(_behavior)


func decides_on_request() -> bool:
	return decision_mode() == RLBehavior.DecisionMode.ON_REQUEST


## The decision period in force: the agent's own when it overrides, else its behavior's.
func decision_period() -> int:
	return settings.effective_decision_period(_behavior)


## Whether the last actions repeat between decisions: the agent's own when it overrides, else its behavior's.
func repeat_actions() -> bool:
	return settings.effective_repeat_actions(_behavior)


func model_override() -> RLModel:
	return _model_override


## Plays this model whatever the behavior's mode (a game switching an agent to its trained model).
func set_model_override(model: RLModel) -> void:
	_model_override = model
	_load_policy()


## The agent's RLActionSet member, found once; null when it has none (reported).
func action_set() -> RLActionSet:
	_ensure_setup()
	return _actions


## The agent's slot in the GDScript stepper (the group index C# sees).
func stepper_index() -> int:
	return _index


## The agent entered the tree: claim a stepper slot (the stepper is created by the first agent) and
## join the environment above it; a physics body parent names this agent (RL.agent_of(body)). Called from the leaf's
## ENTER_TREE notification.
func entered_tree() -> void:
	_stepper = AgentStepper.ensure(_body.get_tree())
	_index = _stepper.claim(_body)
	_environment = RL.environment_of(_body)
	if _environment != null:
		_environment._agent_entered(_body)
	_membership.entered_tree(_body)
	if _agent_named_by(_body.get_parent()) == null:
		_claim_body()
	_sensors.connect_tree(_body.get_tree())
	if _episode.phase == EpisodeStateMachine.RLAgentPhase.UNBOUND and not settings.starts_in_match:
		_episode.sit_out()
	_episode.bind()
	_load_policy()


## The agent left the tree: release the slot.
func exited_tree() -> void:
	if is_instance_valid(_stepper):
		_stepper.release(_body)
	if _environment != null and is_instance_valid(_environment):
		_environment._agent_exited(_body)
	_environment = null
	_membership.exited_tree(_body)
	_sensors.disconnect_tree(_body.get_tree())
	_release_body()


## The agent's body is its parent when that is a physics body or area: game code holding the body (a collision, a
## reward area) reaches the agent through RL.agent_of(body). When several agents share the body, it names the one that
## plays, or else the last one that did.
func _claim_body() -> void:
	var parent := _body.get_parent()
	if parent is CollisionObject2D or parent is CollisionObject3D:
		parent.set_meta(RLContract.RLMeta.AGENT_OF_BODY, _body)


func _take_over_body() -> void:
	var named := _agent_named_by(_body.get_parent())
	if named == null or not named.call(RLContract.RLAgentContract.CORE).is_in_episode():
		_claim_body()


func _release_body() -> void:
	var parent := _body.get_parent()
	if _agent_named_by(parent) != _body:
		return
	parent.remove_meta(RLContract.RLMeta.AGENT_OF_BODY)
	var heir := _sibling_agent(parent)
	if heir != null:
		parent.set_meta(RLContract.RLMeta.AGENT_OF_BODY, heir)


func _agent_named_by(parent: Node) -> Node:
	if parent == null or not parent.has_meta(RLContract.RLMeta.AGENT_OF_BODY):
		return null
	return parent.get_meta(RLContract.RLMeta.AGENT_OF_BODY)


## Another agent under `parent`: the one that plays, else any.
func _sibling_agent(parent: Node) -> Node:
	var found: Node = null
	for child in parent.get_children():
		if child == _body or not child.has_method(RLContract.RLAgentContract.CORE) or not child.is_inside_tree():
			continue
		if child.call(RLContract.RLAgentContract.CORE).is_in_episode():
			return child
		found = child
	return found


## Phase 1 (from the stepper): close the previous step (reward, outcome) before any agent begins.
func tick_close() -> void:
	closed_step = false
	ended_summary = null
	if not _ensure_setup() or not _episode.tick(decision_period(), decides_on_request()):
		return
	if _episode.steps == 0 and _episode.is_ending():
		_end_without_a_decision()
		return
	if _decision_due:
		return
	if settings.max_decisions > 0 and _episode.steps >= settings.max_decisions:
		_episode.request(RLContract.EndRequest.INTERRUPT)
	if not _is_step_charged:
		_charge_step()
	_is_step_charged = false
	close_outcome = _episode.close_step()
	close_reward = _ledger.take_step()
	closed_step = true
	if close_outcome == RLContract.StepOutcome.CONTINUED:
		_decision_due = true
		return
	if _external:
		_collect_final_observation()
	_finish_episode()


## What every step costs or earns, once, however often it is closed (reopen_when_held()).
func _charge_step() -> void:
	if settings.step_penalty != 0.0:
		_ledger.add(-settings.step_penalty, STEP_PENALTY)
	for component in _components:
		component.on_step(_body)


## After every agent closed, before the steps are reported: another agent's end may have paused this one, or taken back the
## request it was to answer, when its step had already closed. The step goes on, so what comes still counts for its action.
func reopen_when_held() -> void:
	if not closed_step or close_outcome != RLContract.StepOutcome.CONTINUED:
		return
	if _episode.is_paused():
		_episode.count_paused_tick()
	elif not decides_on_request() or _episode.is_asked():
		return
	_ledger.return_step(close_reward)
	_is_step_charged = true
	_decision_due = false
	closed_step = false


## An episode that ended before its agent decided anything has no step to report.
func _end_without_a_decision() -> void:
	_episode.close_step()
	_decision_due = false
	_finish_episode()


## Phase 2: begin (environment reset, _draw_params(), _on_episode_begin), and whether the agent decides this tick.
func tick_begin() -> void:
	_is_deciding = false
	_decided = false
	_awaiting_actions = false
	if not _ensure_setup():
		return
	if not _episode.is_acting() and _begins_now():
		if _environment != null:
			_environment._side_plays(RL.side_of(_body))
		_begin_episode()
	if not _decision_due or not _episode.is_acting():
		return
	if _waits_with_first_decision():
		_notice_when_nobody_asks()
		return
	_has_ever_decided = true
	_decision_due = false
	_episode.forget_request()
	if _episode.steps == 0:
		_ledger.drop_step()
	_is_deciding = true


## Phase 2, when every agent has begun: the sensors of one that decides ask for what they need.
func prepare_observation() -> void:
	if _is_deciding:
		_sensors.prepare()


## Phase 2, when every sensor is prepared: observe, and decide locally unless external.
func tick_decide() -> void:
	if not _is_deciding:
		return
	_is_deciding = false
	if not _collect_observation() or not _collect_mask():
		return
	if _external:
		_awaiting_actions = true
		if _environment != null:
			_environment._team_decides(team())
		_decided = true
		return
	var source := _source()
	if source == null:
		return
	_actions.set_values(source.act(self, _observation, _mask))
	_decided = true


## A pause in _on_episode_begin() delays the first decision, and so does waiting to be asked or for a turn. A pause that comes this late in
## the tick for an agent whose step has closed holds it from the next tick on: it still decides and acts.
func _waits_with_first_decision() -> bool:
	if _episode.steps > 0:
		return false
	if _episode.is_paused():
		return true
	return not _episode.is_asked() and (decides_on_request() or _waits_for_its_turn())


## Agents that begin together would go on deciding in the same tick. Training decides in batches, so there nobody waits.
func _waits_for_its_turn() -> bool:
	if _behavior == null or not _behavior.spread_decisions or _stepper.is_driven_externally():
		return false
	return not _turn.is_now(_stepper, decision_period())


## Only while nobody ever asked: later on a long wait is a long game.
func _notice_when_nobody_asks() -> void:
	if _has_ever_decided or not _external or _episode.is_paused():
		return
	_ticks_unasked += 1
	if _ticks_unasked >= PhysicsTicks.in_seconds(SECONDS_UNASKED):
		RLLog.warn_once(NEVER_ASKED, "The agent decides on request, and nobody asks it.", _path())


## Every agent that does not play asks, one that sits out too, so the environment notices when a match is over. One that is
## about to be freed does not begin.
func _begins_now() -> bool:
	if _environment != null and (not _environment._may_begin(self) or _environment._is_leaving(_body)):
		return false
	return (_episode.awaits_begin() or _episode.is_joining()) and _has_room_in_team()


func _has_room_in_team() -> bool:
	var own_team := team()
	if own_team == null or own_team.call(RLContract.RLTeamContract.CORE).has_room():
		return true
	_episode.sit_out()
	return false


## Phase 2, after actions: the step count, then _on_actions() (every tick with repeat_actions,
## else on decision ticks; a pause stops the repeats).
func tick_end() -> void:
	_episode.acted(_decided)
	if _episode.steps > 0 and _episode.is_acting() and (_decided or _repeats_now()):
		_body._on_actions()
	_decided = false


func _repeats_now() -> bool:
	return repeat_actions() and not decides_on_request() and not _episode.is_paused() and _episode.may_repeat()


## True between begin_all() and apply_actions() when the outside decider owes this agent its actions.
func awaits_actions() -> bool:
	return _awaiting_actions


## Whether the agent decided in this tick; between the decisions and the actions of a tick (AgentStepper.decided).
func has_decided() -> bool:
	return _decided


## This decision's observation row (valid after tick_decide()).
func observation() -> PackedFloat32Array:
	return _observation


func mask() -> PackedByteArray:
	return _mask


## The last observation of the episode that ended this tick (external agents only).
func final_observation() -> PackedFloat32Array:
	return _final_observation


func action_size() -> int:
	return _actions.schema().size() if action_set() != null else 0


## Action values in agent units, written into the agent's RLActionSet.
func set_action_values(values: PackedFloat32Array) -> void:
	receive_actions(values, 0)


## One agent's row of a batch of decided actions, starting at `offset`.
func receive_actions(values: PackedFloat32Array, offset: int) -> void:
	if _plays_heuristic:
		_actions.set_values(_heuristic.act(self, _observation, _mask))
	else:
		_external_source.receive(values, offset, action_size())
		_actions.set_values(_external_source.act(self, _observation, _mask))
	_awaiting_actions = false


func set_external(value: bool) -> void:
	_external = value


func set_heuristic_override(value: bool) -> void:
	_plays_heuristic = value


func plays_heuristic() -> bool:
	return _plays_heuristic


func is_external() -> bool:
	return _external


## In an episode that goes on.
func is_playing() -> bool:
	return _episode.is_playing()


func is_in_episode() -> bool:
	return _episode.is_acting()


## The episode goes on after this tick, or one is about to begin.
func is_in_match() -> bool:
	return _episode.is_in_match()


func awaits_begin() -> bool:
	return _episode.awaits_begin()


func is_joining() -> bool:
	return _episode.is_joining()


func is_sitting_out() -> bool:
	return _episode.is_sitting_out()


func sit_out() -> void:
	_episode.sit_out()


## An agent that cannot act (its action set has errors) never joins, so no match waits for it.
func join_match() -> void:
	if _ensure_setup():
		_episode.join()


func hand_over_to(other: Node, result: RL.EpisodeResult) -> void:
	end_episode(result)
	RL.join_match(other)


## From the environment, before its _on_reset().
func reset_for_match() -> void:
	_episode.reset_for_match(settings.starts_in_match and _ensure_setup())


func request_decision() -> void:
	_episode.ask()


## Whether the agent has decided since it entered the game.
func has_ever_decided() -> bool:
	return _has_ever_decided


func is_asked() -> bool:
	return _episode.is_asked()


## The agent need not decide any more, unless it has already.
func withdraw_request() -> void:
	_episode.forget_request()


func pause(seconds: float) -> void:
	if not _episode.is_acting():
		RLLog.warn_once(PAUSE_OUTSIDE_EPISODE, "pause() on an agent that is not in an episode does nothing.", _path())
		return
	_episode.pause(PhysicsTicks.in_seconds(seconds) if seconds > 0.0 else EpisodeStateMachine.PAUSED_UNTIL_RESUMED)


func resume() -> void:
	_episode.resume()


func is_paused() -> bool:
	return _episode.is_acting() and _episode.is_paused()


## The agent's team; null when it is its own side.
func team() -> Node:
	return _membership.team()


## The team's instance id, or RLContract.NO_TEAM. Without an environment there is no match a team could play, so none either.
func team_id() -> int:
	var own_team := team() if _environment != null else null
	return own_team.get_instance_id() if own_team != null else RLContract.NO_TEAM


## From RLTeam: this agent plays for `team` wherever it is in the tree; null makes it its own side.
func assign_team(team_: Node) -> void:
	_membership.assign(_body, team_)


func add_reward(amount: float, source: RLRewardSource = null) -> void:
	if not _episode.is_acting() or _episode.in_begin:
		RLLog.warn_once(REWARD_OUTSIDE_EPISODE, "Rewards outside an episode (in _on_episode_begin or a reset) are ignored.",
				_path())
		return
	_ledger.add(amount, source)


func end_episode(result: RL.EpisodeResult) -> void:
	_episode.request(RLContract.EndRequest.END, result)


func interrupt() -> void:
	_episode.request(RLContract.EndRequest.INTERRUPT)


## A game metric, queued on the stepper with this episode's table version (RL.record lands here).
func record(metric: RLMetric, value: float) -> void:
	record_by_name(metric.name, metric.reduce, metric.format, metric.label, value)


## C# RL.Record lands here: the metric by name with its reduce and format (RLMetric.RLReduce and
## RLMetric.RLMetricFormat values) and label.
func record_by_name(name: StringName, reduce: int, format: int, label: String, value: float) -> void:
	if is_instance_valid(_stepper):
		_stepper.queue_record(_index, name, reduce, format, label, value, draw_table_version())


## C# RL.AddReward lands here: the source by name, one RLRewardSource cached per name.
func add_reward_by_name(amount: float, source_name: StringName) -> void:
	var unlabeled := source_name.is_empty() or source_name == RLStd.RLRewards.UNLABELED
	add_reward(amount, null if unlabeled else RewardLedger.source_named(source_name))


func episode_count() -> int:
	return _episode.count


func episode_steps() -> int:
	return _episode.steps


func episode_reward() -> float:
	return _ledger.episode_total


## This episode's reward per RLRewardSource (null: unlabeled) so far; a new dictionary each episode.
func episode_reward_by_source() -> Dictionary:
	return _ledger.by_source


## The writer of this agent's observations, for tools that inspect them (RLObservationWriter.inspect).
func observation_writer() -> RLObservationWriter:
	return _writer


## The agent's RLActionSet as branches (SpecKeys.RLActionBranchKeys); a branch names a head only when its
## field chose one through _rl_head_for().
func action_spec() -> Dictionary:
	return {SpecKeys.RLActionBranchKeys.BRANCHES: action_set().schema().branches() if action_set() != null else []}


## SpecKeys.RLObservationSpec, from the first collected row: the packed vector's size and value names, then
## each tensor key in name order (the row's). Collects a row when none was yet.
func observation_spec() -> Dictionary:
	if _observation_size < 0:
		_collect_observation()
	var names := _writer.names if not _writer.names.has("") else PackedStringArray()
	return {
		SpecKeys.RLObservationSpec.SIZE: maxi(_observation_size, 0),
		SpecKeys.RLObservationSpec.NAMES: names,
		SpecKeys.RLObservationSpec.TENSORS: _tensor_layout,
	}


## The current episode's draw (RLContract.RLParamDraw keys); empty without a curriculum.
func param_draw() -> Dictionary:
	return _param_draw


## The draw's stage, or RLContract.RLStageRef.NONE: what the decision columns and the episode summary carry.
func draw_stage() -> int:
	return _param_draw.get(RLContract.RLParamDraw.STAGE, RLContract.RLStageRef.NONE)


## The draw's table version (wire form), or RLContract.RLTableVersion.NONE.
func draw_table_version() -> int:
	return _param_draw.get(RLContract.RLParamDraw.TABLE_VERSION, RLContract.RLTableVersion.NONE)


## Curriculum seam: after the environment reset and before _on_episode_begin(), asks the provider the
## Academy registered in Engine meta (RLContract.RLMeta.PARAM_PROVIDER) for this episode's draw. The
## provider gets the agent and its environment (null outside one), whose reset_index() tells which
## arena reset the episode begins after.
func _draw_params() -> void:
	_param_draw = {}
	if Engine.has_meta(RLContract.RLMeta.PARAM_PROVIDER):
		var provider: Callable = Engine.get_meta(RLContract.RLMeta.PARAM_PROVIDER)
		if provider.is_valid():
			_param_draw = provider.call(_body, _environment)


func _path() -> String:
	return str(_body.get_path()) if _body.is_inside_tree() else String(_body.name)


func _ensure_setup() -> bool:
	if _setup_done:
		return _actions != null
	_setup_done = true
	var member := RLSchema.find_member(_body, RLActionSet)
	if member.diagnostic != null:
		RLLog.report(member.diagnostic)
		_episode.sit_out()
		return false
	_actions = _body.get(member.property)
	for diagnostic in _actions.schema().diagnostics:
		RLLog.report(diagnostic)
	if _actions.schema().has_errors():
		_actions = null
		_episode.sit_out()
		return false
	for component: RLAgentComponent in settings.components:
		if component != null:
			_components.append(component.duplicate())
	return true


func _begin_episode() -> void:
	_take_over_body()
	_draw_params()
	_ledger.clear_episode()
	_episode.begin()
	_episode.in_begin = true
	for component in _components:
		component.on_episode_begin(_body)
	_body._on_episode_begin()
	_episode.in_begin = false
	if _inference != null:
		_inference.reset_memory()
	_decision_due = true
	_is_step_charged = false


func _finish_episode() -> void:
	var summary := RLEpisodeSummary.new()
	summary.agent = _index
	summary.reward = _ledger.episode_total
	summary.length = _episode.steps
	summary.result = _episode.pending_result
	summary.stage = draw_stage()
	summary.table_version = draw_table_version()
	summary.sources = _ledger.by_source
	ended_summary = summary
	_body._on_episode_ended(summary)
	_body.episode_ended.emit(summary)
	if _environment != null:
		_environment._agent_episode_ended(_body, summary)


func _collect_observation() -> bool:
	_writer.clear()
	_writer.agent = _body
	_sensors.write_into(_writer)
	_body._collect_observations(_writer)
	var size := _writer.size()
	if _observation_size < 0:
		if size == 0:
			RLLog.error_once(NO_OBSERVATIONS, "_collect_observations() wrote no values.", _path())
			return false
		_lock_layout(size)
	elif size != _observation_size:
		RLLog.error_once(OBSERVATION_CHANGED, "The observation has %d values; the first one had %d." % [size, _observation_size],
				_path())
		return false
	elif not _writer.order_problem.is_empty():
		RLLog.error_once(OBSERVATION_CHANGED, "The observation has another order: %s." % _writer.order_problem, _path())
		return false
	_observation.resize(0)
	_writer.append_row_to(_observation)
	return true


func _lock_layout(size: int) -> void:
	_observation_size = size
	_writer.record_names = false
	for i in _writer.tensor_order():
		_tensor_layout.append({
			SpecKeys.RLObservationSpec.TENSOR_NAME: _writer.tensor_names[i],
			SpecKeys.RLObservationSpec.TENSOR_SHAPE: _writer.tensor_keys[i].shape,
			SpecKeys.RLObservationSpec.TENSOR_IS_IMAGE: _writer.tensor_keys[i].is_image,
		})


## The final observation of an ended step; zeros of the locked size when it cannot be collected.
func _collect_final_observation() -> void:
	_sensors.prepare()
	if _collect_observation():
		_final_observation = _observation.duplicate()
		return
	_final_observation.resize(maxi(_observation_size, 0))
	_final_observation.fill(0.0)


func _collect_mask() -> bool:
	_actions.allow_all()
	_body._write_action_mask()
	_actions.write_mask(_mask)
	for field in _actions.schema().fields:
		if field.space_discrete and ActionSource.nearest_allowed(_mask, field.mask_offset, field.choices, 0) < 0:
			RLLog.error_once(ALL_CHOICES_FORBIDDEN, "The mask forbids every choice of '%s'." % field.name, _path())
			return false
	return true


## The source that acts for this agent now: the heuristic when that was put in its place, a model override, else the behavior's mode (no
## behavior: heuristic). TRAIN without a session plays randomly.
func _source() -> RefCounted:
	if _plays_heuristic:
		return _heuristic
	if _model_override != null:
		return _bound_inference(_model_override)
	if _behavior == null:
		return _heuristic
	match _behavior.mode:
		RLBehavior.BehaviorMode.HEURISTIC:
			return _heuristic
		RLBehavior.BehaviorMode.INFERENCE:
			if _behavior.model == null:
				RLLog.error_once(NO_MODEL, "INFERENCE mode needs a model.", _behavior.get_display_name())
				return null
			return _bound_inference(_behavior.model)
		_:
			RLLog.warn_once(RANDOM_WITHOUT_TRAINING, "TRAIN mode without a running training session: acting randomly.",
					_behavior.get_display_name())
			if _random == null:
				_random = RLRandomSource.new(RL.rng_for(_body))
			return _random


## The model that acts for this agent; null for the heuristic, random actions and an outside decider.
func playing_model() -> RLModel:
	return null if _external or _plays_heuristic else _model_to_play()


func _model_to_play() -> RLModel:
	if _model_override != null:
		return _model_override
	return _behavior.model if _behavior != null and _behavior.mode == RLBehavior.BehaviorMode.INFERENCE else null


## Making a policy takes long for one tick, above all the first one of a .NET game, so it is made when the agent gets its model or
## enters the tree, not in the next decision. An agent outside the tree, or one that was freed while the game still holds this,
## needs none.
func _load_policy() -> void:
	if not is_instance_valid(_body) or not _body.is_inside_tree() or Engine.is_editor_hint():
		return
	var model := _model_to_play()
	if model != null and (_inference == null or _inference.model != model):
		_loaded_policy = model.shared_policy()


func _bound_inference(model: RLModel) -> RefCounted:
	if _inference != null and _inference.model == model:
		return _inference
	if model == _failed_model:
		return null
	var source := RLInferenceSource.new()
	var diagnostics: Array[RLDiagnostic] = []
	var deterministic := _behavior.deterministic if _behavior != null else true
	if not source.bind(model, _actions.schema(), _observation_size, deterministic, RL.rng_for(_body).seed, diagnostics):
		_failed_model = model
		for diagnostic in diagnostics:
			RLLog.report(diagnostic)
		return null
	_inference = source
	_loaded_policy = null
	_warn_if_trained_at_another_period(model)
	return _inference


## One warning per model when this agent decides at another period than the model was trained at.
func _warn_if_trained_at_another_period(model: RLModel) -> void:
	if model.header.training == null:
		return
	var label := model.resource_path
	if label.is_empty():
		label = _behavior.get_display_name() if _behavior != null else "model"
	var diagnostic := model.header.training.mismatch_with(decision_period(), label, decides_on_request())
	if diagnostic != null and RLLog.is_new(diagnostic.code, diagnostic.path):
		RLLog.report(diagnostic)
