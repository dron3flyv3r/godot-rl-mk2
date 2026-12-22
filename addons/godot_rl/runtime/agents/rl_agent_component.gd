@tool
@abstract
class_name RLAgentComponent
extends Resource
## A reusable piece of agent behavior. Extend it, override a function and add it to an agent's **Components**.


# docs: hook
## A new episode starts, just before the agent's `_on_episode_begin()`. `agent` is the agent node. Rewards given here
## are ignored.
func on_episode_begin(_agent: Node) -> void:
	pass


# docs: hook
## A step closed: the time of one decision has passed, or the episode is ending. Add a reward or end the episode here.
func on_step(_agent: Node) -> void:
	pass
