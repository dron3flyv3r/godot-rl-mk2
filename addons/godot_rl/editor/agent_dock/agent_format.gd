@tool
extends RefCounted
## How the Agent dock writes numbers and names. Preloaded, no class_name.

const RLAgentEntry := preload("res://addons/godot_rl/runtime/debug/records/agent_entry.gd")
const MINUS := "−"


## "+0.10", "−0.01"; a zero is "0.00".
static func signed(value: float) -> String:
	if is_zero_approx(value):
		return "0.00"
	return ("%+.2f" % value).replace("-", MINUS)


static func plain(value: float) -> String:
	return ("%.2f" % value).replace("-", MINUS)


## A range end as short as it can be: "-1", "0.5".
static func bound(value: float) -> String:
	return String.num(value).trim_suffix(".0").replace("-", MINUS)


static func seconds(value: float) -> String:
	return "%.2f s" % value


## "24 / 200", or "24" when the episode has no step limit.
static func step(episode_step: int, max_decisions: Variant) -> String:
	return "%d / %d" % [episode_step, max_decisions] if max_decisions != null else str(episode_step)


## The agent's mode as the chip shows it; an agent without a behavior plays its heuristic.
static func mode_name(entry: RLAgentEntry) -> String:
	if entry == null:
		return ""
	var mode := entry.mode if entry.has_behavior else RLBehavior.BehaviorMode.HEURISTIC
	return String(RLBehavior.BehaviorMode.find_key(mode))
