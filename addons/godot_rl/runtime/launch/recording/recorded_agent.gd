extends RefCounted
## One agent of a recording: its number and where it is in the episode being recorded. It holds the agent's core weakly, so a
## freed agent makes room for another. Preloaded, no class_name.

var number := 0
## The episode being recorded, counted from 0 for each number.
var episode := -1
## The next step's place in the episode.
var step := 0
var is_in_episode := false
## Of the step before the next one.
var reward := 0.0
var _core: WeakRef
var _last_end: RLEpisodeSummary


func _init(core_: RefCounted, number_: int, episodes_before: int) -> void:
	_core = weakref(core_)
	number = number_
	episode = episodes_before - 1
	_last_end = core_.ended_summary


## Null once the agent is freed.
func core() -> RefCounted:
	return _core.get_ref()


## How the recorded episode ended, when it did since the last call; null otherwise. An agent that ended its episode and left
## the tree in the same tick still has it.
func take_end() -> RLEpisodeSummary:
	var ended: RLEpisodeSummary = core().ended_summary
	if ended == null or ended == _last_end:
		return null
	_last_end = ended
	if not is_in_episode:
		return null
	is_in_episode = false
	return ended


## The agent decides: its episode goes on or a new one begins.
func begin_step() -> void:
	if is_in_episode:
		return
	is_in_episode = true
	episode += 1
	step = 0
	reward = 0.0


func end_step() -> void:
	step += 1
	reward = 0.0
