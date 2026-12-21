extends RefCounted
## One agent's episode lifecycle: phase, the pending end request and its result, counters.
## Twin of GodotRL.Agents.EpisodeStateMachine. Preloaded, no class_name.
##
## UNBOUND -bind-> AWAITING_BEGIN -begin-> ACTING -close_step(end requested)-> AWAITING_BEGIN.
## A step is due when the decision period has passed or an end is pending.

const Contract := preload("res://addons/godot_rl/runtime/rl_contract.gd")

## Mirrors GodotRL.Agents.AgentPhase.
enum AgentPhase { UNBOUND, IDLE, AWAITING_BEGIN, ACTING, DEPARTING, RETIRED }

var phase: AgentPhase = AgentPhase.UNBOUND
var pending: Contract.EndRequest = Contract.EndRequest.NONE
var pending_result: RL.EpisodeResult = RL.EpisodeResult.NONE
## Episodes begun.
var count := 0
## Decisions in this episode.
var steps := 0
var ticks_since_decision := 0
## True while _on_episode_begin() runs: rewards then are ignored.
var in_begin := false


## END wins over INTERRUPT; a second request of the same kind keeps the first result unless that
## one was NONE.
func request(end: Contract.EndRequest, result: RL.EpisodeResult = RL.EpisodeResult.NONE) -> void:
	if end == Contract.EndRequest.NONE:
		return
	if pending == end:
		if pending_result == RL.EpisodeResult.NONE:
			pending_result = result
		return
	if pending == Contract.EndRequest.END:
		return
	pending = end
	pending_result = result


## Registered: the first episode is due.
func bind() -> void:
	if phase == AgentPhase.UNBOUND:
		phase = AgentPhase.AWAITING_BEGIN


## Counts an acting tick; true when a step closes now.
func tick(decision_period: int) -> bool:
	if phase != AgentPhase.ACTING:
		return false
	ticks_since_decision += 1
	return ticks_since_decision >= decision_period or pending != Contract.EndRequest.NONE


## Closes the open step; an end request ends the episode (AWAITING_BEGIN until the next begin).
func close_step() -> Contract.StepOutcome:
	match pending:
		Contract.EndRequest.END:
			phase = AgentPhase.AWAITING_BEGIN
			return Contract.StepOutcome.TERMINATED
		Contract.EndRequest.INTERRUPT:
			phase = AgentPhase.AWAITING_BEGIN
			return Contract.StepOutcome.TRUNCATED
	return Contract.StepOutcome.CONTINUED


func is_acting() -> bool:
	return phase == AgentPhase.ACTING


func awaits_begin() -> bool:
	return phase == AgentPhase.AWAITING_BEGIN


func begin() -> void:
	count += 1
	steps = 0
	ticks_since_decision = 0
	pending = Contract.EndRequest.NONE
	pending_result = RL.EpisodeResult.NONE
	phase = AgentPhase.ACTING


## Tick end: a decision counts a step and restarts the period.
func acted(decided: bool) -> void:
	if decided:
		steps += 1
		ticks_since_decision = 0
