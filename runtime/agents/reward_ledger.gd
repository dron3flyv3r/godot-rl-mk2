extends RefCounted
## Rewards of the open step and the episode, with totals per RLRewardSource. Preloaded, no class_name.

var step_total := 0.0
var episode_total := 0.0
## RLRewardSource (or null for unlabeled) -> float
var by_source := {}


func add(amount: float, source: RLRewardSource) -> void:
	step_total += amount
	episode_total += amount
	by_source[source] = by_source.get(source, 0.0) + amount


func take_step() -> float:
	var total := step_total
	step_total = 0.0
	return total


func clear_episode() -> void:
	step_total = 0.0
	episode_total = 0.0
	by_source.clear()
