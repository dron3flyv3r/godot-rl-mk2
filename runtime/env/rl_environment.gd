class_name RLEnvironment
extends Node
## An arena: resets itself and its agents between episodes. Agents under it reach it through
## RL; the environment resets before an agent's curriculum draw and _on_episode_begin().

signal agent_episode_ended(agent: Node, summary: RLEpisodeSummary)


## Puts the arena back in a start state. Called before each of its agents' episodes begins.
func _on_reset() -> void:
	pass


func agents() -> Array[Node]:
	push_error("RLEnvironment.agents: not implemented")
	return []
