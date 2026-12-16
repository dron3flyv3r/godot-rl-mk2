@tool
class_name RLRewardAdvice
extends RLCheckAdvice
## The fixes for rewards that are not numbers or arrive outside an episode.

const AgentRuntime := preload("res://addons/godot_rl/runtime/agents/agent_runtime.gd")


func codes() -> Array[StringName]:
	return [RLRewardFiniteRule.NOT_FINITE, AgentRuntime.REWARD_OUTSIDE_EPISODE]


func how_to_fix(diagnostic: RLDiagnostic) -> String:
	match diagnostic.code:
		RLRewardFiniteRule.NOT_FINITE:
			return "Find the reward source that gives infinity or NaN (a division by zero or a missing node) and guard it."
		AgentRuntime.REWARD_OUTSIDE_EPISODE:
			return "Give rewards between an episode's start and its end only; end the previous episode before rewarding the next."
	return ""
