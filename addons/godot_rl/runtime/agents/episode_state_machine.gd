extends RefCounted
## One agent's place in the match and its episode: phase, pause, the pending end request and its result, counters.
## Preloaded, no class_name.
##
## UNBOUND -bind-> AWAITING_BEGIN -begin-> ACTING -close_step(end requested)-> AWAITING_BEGIN.
## SITTING_OUT is outside the match until JOINING or the next reset_for_match(). An agent that asks to leave or to come
## back while its episode is ending goes there once the episode has closed (_after_end).
## A step is due when the game asked for a decision, the decision period has passed, a pause is over or an end is pending.

const Contract := preload("res://addons/godot_rl/runtime/rl_contract.gd")

## Mirrors GodotRL.Agents.AgentPhase.
enum AgentPhase { UNBOUND, AWAITING_BEGIN, ACTING, SITTING_OUT, JOINING }

const NOT_PAUSED := 0
const PAUSED_UNTIL_RESUMED := -1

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

## The game asked for a decision. It holds until the agent decides, also through a pause and into the agent's next episode. A
## new match or sitting out takes it back, and so does an end in the middle of a pause, whose choice was never made.
var _is_asked := false

## Where the agent goes when the episode it is in has closed.
var _after_end: AgentPhase = AgentPhase.AWAITING_BEGIN
var _paused_ticks := NOT_PAUSED
var _pause_is_over := false
## The pause covers this tick, its last one too.
var _paused_this_tick := false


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


## Registered: the first episode is due, unless the agent sits out.
func bind() -> void:
	if phase == AgentPhase.UNBOUND:
		phase = AgentPhase.AWAITING_BEGIN


## Out of the match. An episode in progress is interrupted first.
func sit_out() -> void:
	if phase != AgentPhase.ACTING:
		phase = AgentPhase.SITTING_OUT
		_is_asked = false
		return
	request(Contract.EndRequest.INTERRUPT)
	_after_end = AgentPhase.SITTING_OUT


## Into the running match with a new episode; nothing while an episode goes on.
func join() -> void:
	if phase != AgentPhase.ACTING:
		phase = AgentPhase.JOINING
	elif is_ending():
		_after_end = AgentPhase.JOINING


## A new match: the agent starts in it or sits out, whatever it did in the last one.
func reset_for_match(starts_in_match: bool) -> void:
	phase = AgentPhase.AWAITING_BEGIN if starts_in_match else AgentPhase.SITTING_OUT
	_is_asked = false


## The next decision is due now. Nothing for an agent outside the match.
func ask() -> void:
	_is_asked = phase != AgentPhase.SITTING_OUT


func is_asked() -> bool:
	return _is_asked


## The agent decides now, or need not any more.
func forget_request() -> void:
	_is_asked = false


## No decisions for `ticks` acting ticks, or until resume() with PAUSED_UNTIL_RESUMED. The open step stays open.
func pause(ticks: int) -> void:
	_paused_ticks = ticks
	_pause_is_over = false


func resume() -> void:
	if _paused_ticks == NOT_PAUSED:
		return
	_paused_ticks = NOT_PAUSED
	_pause_is_over = true


func is_paused() -> bool:
	return _paused_ticks != NOT_PAUSED


## Whether the last actions may repeat in this tick.
func may_repeat() -> bool:
	return not _paused_this_tick


## Counts an acting tick; true when a step closes now.
func tick(decision_period: int, only_when_asked: bool) -> bool:
	_paused_this_tick = false
	if phase != AgentPhase.ACTING:
		return false
	if is_ending():
		return true
	if is_paused():
		count_paused_tick()
		return false
	ticks_since_decision += 1
	return _is_asked or not only_when_asked and (_pause_is_over or ticks_since_decision >= decision_period)


## The pause takes this tick.
func count_paused_tick() -> void:
	_paused_this_tick = true
	if _paused_ticks == PAUSED_UNTIL_RESUMED:
		return
	_paused_ticks -= 1
	_pause_is_over = _paused_ticks == NOT_PAUSED


## Closes the open step; an end request ends the episode.
func close_step() -> Contract.StepOutcome:
	if not is_ending():
		return Contract.StepOutcome.CONTINUED
	phase = _after_end
	if phase == AgentPhase.SITTING_OUT or is_paused():
		_is_asked = false
	return Contract.StepOutcome.TERMINATED if pending == Contract.EndRequest.END else Contract.StepOutcome.TRUNCATED


func is_acting() -> bool:
	return phase == AgentPhase.ACTING


## The episode closes in the next close phase.
func is_ending() -> bool:
	return pending != Contract.EndRequest.NONE


func awaits_begin() -> bool:
	return phase == AgentPhase.AWAITING_BEGIN


func is_joining() -> bool:
	return phase == AgentPhase.JOINING


## Plays now and goes on, or is about to: what counts for a team that is asked whether anyone is left.
func is_in_match() -> bool:
	return is_joining() or (is_acting() and (not is_ending() or _after_end == AgentPhase.JOINING))


## In an episode that goes on.
func is_playing() -> bool:
	return is_acting() and not is_ending()


func is_sitting_out() -> bool:
	return phase == AgentPhase.SITTING_OUT or (is_acting() and is_ending() and _after_end == AgentPhase.SITTING_OUT)


func begin() -> void:
	count += 1
	steps = 0
	ticks_since_decision = 0
	pending = Contract.EndRequest.NONE
	pending_result = RL.EpisodeResult.NONE
	_after_end = AgentPhase.AWAITING_BEGIN
	_paused_ticks = NOT_PAUSED
	_pause_is_over = false
	_paused_this_tick = false
	phase = AgentPhase.ACTING


## Tick end: a decision counts a step and restarts the period.
func acted(decided: bool) -> void:
	if decided:
		steps += 1
		ticks_since_decision = 0
		_pause_is_over = false
