class_name RLEnvironment
extends Node
## An arena: resets itself and its agents between episodes. Agents under it reach it through
## RL; the environment resets before its agents' curriculum draws and _on_episode_begin().

signal agent_episode_ended(agent: Node, summary: RLEpisodeSummary)


## Puts the arena back in a start state. Called once per arena episode: when every agent under it has
## ended its episode (or end_episode_all() was called), in the begin phase, before any of its agents
## draws parameters and runs _on_episode_begin(). An agent that ends alone in a multi-agent arena waits
## for the others (it begins with them); a single-agent arena resets with each episode of its agent.
func _on_reset() -> void:
	pass


## Ends the episode of every agent under the arena at the end of this step; the arena then resets once.
func end_episode_all(result: RL.EpisodeResult = RL.EpisodeResult.NONE) -> void:
	push_error("RLEnvironment.end_episode_all: not implemented")


func agents() -> Array[Node]:
	push_error("RLEnvironment.agents: not implemented")
	return []
