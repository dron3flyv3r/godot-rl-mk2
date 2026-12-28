extends RefCounted
## Which agents still have episodes to record when a recording is asked for a number of episodes: each agent has its share of them,
## and records those whole. Taking the first ones that end instead would pick the short ones, as the long ones are still played then.
## Preloaded, no class_name.

const RLRecordedAgent := preload("res://addons/godot_rl/runtime/launch/recording/recorded_agent.gd")

var _asked := 0


func _init(asked: int) -> void:
	_asked = asked


func are_recorded(whole_episodes: int) -> bool:
	return whole_episodes >= _asked


## Gives each agent that plays its share; `whole_episodes` is what all agents have recorded. What an agent that does not play
## has recorded is taken off first, and so is what one has begun beyond an equal share. Of the others, those with the lowest
## numbers take what is left over.
func deal(living: Array[RLRecordedAgent], whole_episodes: int) -> void:
	var playing := living.filter(func(agent: RLRecordedAgent) -> bool: return agent.is_playing())
	var open := _asked - whole_episodes
	for agent: RLRecordedAgent in playing:
		open += agent.whole_episodes
	playing.sort_custom(func(a: RLRecordedAgent, b: RLRecordedAgent) -> bool: return a.begun_episodes() > b.begun_episodes())
	var ahead := 0
	while ahead < playing.size() and playing[ahead].begun_episodes() * (playing.size() - ahead) > open:
		playing[ahead].share = playing[ahead].begun_episodes()
		open -= playing[ahead].share
		ahead += 1
	_deal_equally(playing.slice(ahead), open)


func _deal_equally(agents: Array, open: int) -> void:
	agents.sort_custom(func(a: RLRecordedAgent, b: RLRecordedAgent) -> bool: return a.number < b.number)
	for i in agents.size():
		@warning_ignore("integer_division")
		agents[i].share = open / agents.size() + int(i < open % agents.size())
