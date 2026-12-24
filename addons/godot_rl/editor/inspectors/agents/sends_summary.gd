@tool
extends RefCounted
## What an agent sends, as the lines of the "What the agents send" box: one line for the observations (names and sizes),
## the range of each, the action branches, the reward sources, the metrics and the sensors. Preloaded, no class_name.

const RLInfoBox := preload("res://addons/godot_rl/editor/ui/info_box.gd")
const RLAgentSends := preload("res://addons/godot_rl/editor/inspectors/agents/agent_sends.gd")

const NOTHING_DECLARED := "Declares no observation keys; sensors or values written without a key show when the game runs."
const ACTIONS_UNKNOWN := "actions: read when the game runs (this agent's actions cannot be read in the editor)"


static func lines(sends: RLAgentSends) -> Array[RLInfoBox.RLLine]:
	var result: Array[RLInfoBox.RLLine] = []
	if sends.observations.is_empty():
		result.append(RLInfoBox.RLLine.of(NOTHING_DECLARED, RLInfoBox.RLTone.DIM))
	else:
		result.append(RLInfoBox.RLLine.of("obs: " + " · ".join(_observation_names(sends)), RLInfoBox.RLTone.MONO))
		for observation in sends.observations:
			if observation.has_range:
				result.append(RLInfoBox.RLLine.of("  %s %s" % [observation.name, observation.range_text()], RLInfoBox.RLTone.DIM))
	result.append(_actions(sends))
	if not sends.reward_sources.is_empty():
		result.append(RLInfoBox.RLLine.of("rewards: " + ", ".join(sends.reward_sources), RLInfoBox.RLTone.MONO))
	if not sends.metrics.is_empty():
		result.append(RLInfoBox.RLLine.of("metrics: " + ", ".join(sends.metrics), RLInfoBox.RLTone.MONO))
	if not sends.sensors.is_empty():
		result.append(RLInfoBox.RLLine.of("sensors: " + ", ".join(sends.sensors), RLInfoBox.RLTone.MONO))
	for problem in sends.problems:
		result.append(RLInfoBox.RLLine.of(problem, RLInfoBox.RLTone.WARNING))
	result.append(RLInfoBox.RLLine.of("Read from %s; no setup needed." % sends.script_name, RLInfoBox.RLTone.DIM))
	return result


static func _observation_names(sends: RLAgentSends) -> PackedStringArray:
	var names := PackedStringArray()
	for observation in sends.observations:
		names.append("%s %d" % [observation.name, observation.size])
	return names


static func _actions(sends: RLAgentSends) -> RLInfoBox.RLLine:
	if not sends.actions_known:
		return RLInfoBox.RLLine.of(ACTIONS_UNKNOWN, RLInfoBox.RLTone.DIM)
	var branches := PackedStringArray()
	for branch in sends.branches:
		branches.append(_branch(branch, sends.masked))
	return RLInfoBox.RLLine.of("actions: " + " · ".join(branches), RLInfoBox.RLTone.MONO)


static func _branch(branch: RLActionBranch, masked: bool) -> String:
	if branch.kind == RLActionBranch.RLActionBranchKind.DISCRETE:
		return "%s (%d%s)" % [branch.name, branch.size, ", masked" if masked else ""]
	return "%s (%d values, %s … %s)" % [branch.name, branch.size, str(snappedf(branch.low, 0.001)).trim_suffix(".0"), str(snappedf(branch.high, 0.001)).trim_suffix(".0")]
