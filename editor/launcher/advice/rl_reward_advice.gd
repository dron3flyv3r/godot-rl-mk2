@tool
class_name RLRewardAdvice
extends RLCheckAdvice
## The fixes for rewards that are not numbers or arrive outside an episode.


func codes() -> Array[StringName]:
	return [&"reward.not_finite", &"agent.reward_outside_episode"]


func how_to_fix(diagnostic: RLDiagnostic) -> String:
	if diagnostic.code == &"reward.not_finite":
		return "Find the reward source that gives infinity or NaN (a division by zero or a missing node) and guard it."
	return "Give rewards between an episode's start and its end only; end the previous episode before rewarding the next."
