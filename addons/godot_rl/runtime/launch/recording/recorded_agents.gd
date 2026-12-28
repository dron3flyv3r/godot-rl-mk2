extends RefCounted
## The agents of a recording, each with a number of its own as long as it lives. The number of a freed agent goes to the next
## new one, whose episodes count on from there: a number and an episode name one episode of the file. Preloaded, no class_name.

const RLRecordedAgent := preload("res://addons/godot_rl/runtime/launch/recording/recorded_agent.gd")
## What the file has room for.
const MOST := 1 << 16

## A core's instance id -> its RLRecordedAgent.
var _by_core: Dictionary[int, RLRecordedAgent] = {}
## Number -> how many episodes were recorded under it by agents that are gone.
var _episodes := PackedInt32Array()
## The same for whole episodes.
var _whole_episodes := PackedInt32Array()
var _free := PackedInt32Array()


func of(core: RefCounted) -> RLRecordedAgent:
	return _by_core.get(core.get_instance_id())


## Null when the file has no number left.
func add(core: RefCounted) -> RLRecordedAgent:
	var number := _episodes.size()
	if not _free.is_empty():
		number = _free[-1]
		_free.resize(_free.size() - 1)
	elif number == MOST:
		return null
	else:
		_episodes.append(0)
		_whole_episodes.append(0)
	var agent := RLRecordedAgent.new(core, number, _episodes[number], _whole_episodes[number])
	_by_core[core.get_instance_id()] = agent
	return agent


## Every agent that lives; it forgets the others.
func living() -> Array[RLRecordedAgent]:
	var found: Array[RLRecordedAgent] = []
	for id: int in _by_core.keys():
		var agent := _by_core[id]
		if agent.core() != null:
			found.append(agent)
			continue
		_episodes[agent.number] = agent.episode + 1
		_whole_episodes[agent.number] = agent.whole_episodes
		_free.append(agent.number)
		_by_core.erase(id)
	return found
