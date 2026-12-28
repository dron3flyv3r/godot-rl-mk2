extends RefCounted
## One agent of a recording: its number and where it is in the episode being recorded. It holds the agent's core weakly, so a
## freed agent makes room for another. Preloaded, no class_name.

const AgentStepper := preload("res://addons/godot_rl/runtime/agents/agent_stepper.gd")

var number := 0
## The episode being recorded, counted from 0 for each number.
var episode := -1
## The next step's place in the episode.
var step := 0
var is_in_episode := false
## How many episodes were recorded under its number from their first step to their end.
var whole_episodes := 0
## Whether its next step is the first of an episode, so that recording may begin with it.
var is_at_start := true
## Of the step before the next one.
var reward := 0.0
## How many whole episodes it is to record, when a number of them is asked for.
var share := 0
var _core: WeakRef
var _last_end: RLEpisodeSummary


func _init(core_: RefCounted, number_: int, episodes_before: int, whole_before: int) -> void:
	_core = weakref(core_)
	number = number_
	episode = episodes_before - 1
	whole_episodes = whole_before
	_last_end = core_.ended_summary


## Null once the agent is freed.
func core() -> RefCounted:
	return _core.get_ref()


## Whether it takes part now: it is in the tree and does not sit out.
func is_playing() -> bool:
	var played := core()
	return played != null and AgentStepper.current().has_core(played) and not played.is_sitting_out()


## The whole episodes, and the one it is in.
func begun_episodes() -> int:
	return whole_episodes + int(is_in_episode)


## How the recorded episode ended, when it did since the last call; null otherwise. An agent that ended its episode and left
## the tree in the same tick still has it.
func take_end() -> RLEpisodeSummary:
	var ended: RLEpisodeSummary = core().ended_summary
	if ended == null or ended == _last_end:
		return null
	_last_end = ended
	is_at_start = true
	if not is_in_episode:
		return null
	is_in_episode = false
	whole_episodes += 1
	return ended


## The agent decides: its episode goes on or a new one begins.
func begin_step() -> void:
	if is_in_episode:
		return
	is_in_episode = true
	is_at_start = false
	episode += 1
	step = 0
	reward = 0.0


## The agent decides in an episode that is not recorded.
func skip_step() -> void:
	is_at_start = false


func end_step() -> void:
	step += 1
	reward = 0.0
