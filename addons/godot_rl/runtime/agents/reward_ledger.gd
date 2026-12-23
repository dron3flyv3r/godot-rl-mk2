@tool
extends RefCounted
## Rewards of the open step and the episode, with totals per RLRewardSource. Preloaded, no class_name.

## Sources named from C# (add_reward_by_name), one per name.
static var _sources_by_name := {}

var step_total := 0.0
var episode_total := 0.0
## RLRewardSource (or null for unlabeled) -> float
var by_source := {}


static func source_named(source_name: StringName) -> RLRewardSource:
	if not _sources_by_name.has(source_name):
		_sources_by_name[source_name] = RLRewardSource.new(source_name)
	return _sources_by_name[source_name]


func add(amount: float, source: RLRewardSource) -> void:
	step_total += amount
	episode_total += amount
	by_source[source] = by_source.get(source, 0.0) + amount


func take_step() -> float:
	var total := step_total
	step_total = 0.0
	return total


## What came in before the first decision counts for the episode, but for no action.
func drop_step() -> void:
	step_total = 0.0


## Puts back what take_step() took: the step goes on.
func return_step(total: float) -> void:
	step_total += total


## A new episode. The previous totals dictionary is handed over, not cleared, so its episode summary
## keeps it.
func clear_episode() -> void:
	step_total = 0.0
	episode_total = 0.0
	by_source = {}

