class_name RLEnvironment
extends Node
## An arena: resets itself and its agents between episodes. Agents under it reach it through
## RL; the environment resets before its agents' curriculum draws and _on_episode_begin().

## An agent's episode ended, before the reset. Emitted once for each agent.
signal agent_episode_ended(agent: Node, summary: RLEpisodeSummary)

const Contract := preload("res://addons/godot_rl/runtime/rl_contract.gd")
const AgentStepper := preload("res://addons/godot_rl/runtime/agents/agent_stepper.gd")

var _agents: Array[Node] = []
var _reset_tick := -1
var _resets := 0


## Put the game back to its start here. Runs before every episode, the first one too, once every agent under the
## environment has ended. Its agents run _on_episode_begin() after it.
##
## Called in the begin phase, before any of its agents draws parameters. An agent that ends alone in a multi-agent arena waits
## for the others (it begins with them); a single-agent arena resets with each episode of its agent.
func _on_reset() -> void:
	pass


## How many times the environment has reset: 1 during the first episode.
##
## Every agent that begins after one reset reads the same index,
## so a curriculum that draws once per arena reset (a whole-arena scope) tells a sibling of the same
## reset from a new reset. The param provider gets the environment with each agent's draw.
func reset_index() -> int:
	return _resets


## Ends the episode of every agent under the environment at the end of this physics tick; one reset follows.
func end_episode_all(result: RL.EpisodeResult = RL.EpisodeResult.NONE) -> void:
	for agent in _agents:
		agent.call(Contract.Agent.CORE).end_episode(result)


## The agents under this environment, in the order they entered the tree.
func agents() -> Array[Node]:
	return _agents


## The agent runtime: an agent under this arena entered the tree.
func _agent_entered(agent: Node) -> void:
	if not _agents.has(agent):
		_agents.append(agent)


func _agent_exited(agent: Node) -> void:
	_agents.erase(agent)


## The agent runtime, before an agent begins an episode: false while an arena mate is still in its
## episode; otherwise the arena resets and the agent may begin. Every agent waiting in the tick of a
## reset begins after it.
func _may_begin(agent: Node) -> bool:
	var tick: int = AgentStepper.current().ticks
	if _reset_tick == tick:
		return true
	for other in _agents:
		if other != agent and other.call(Contract.Agent.CORE).is_in_episode():
			return false
	_reset_tick = tick
	_resets += 1
	_on_reset()
	return true


func _agent_episode_ended(agent: Node, summary: RLEpisodeSummary) -> void:
	agent_episode_ended.emit(agent, summary)
