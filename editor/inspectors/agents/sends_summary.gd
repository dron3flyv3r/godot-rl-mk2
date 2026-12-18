@tool
extends RefCounted
## What an agent sends, as the lines of the "What the agents send" box: one line for the observations (names and sizes),
## the range of each, the action branches, the reward sources, the metrics and the sensors. Preloaded, no class_name.

const InfoBox := preload("res://addons/godot_rl/editor/ui/info_box.gd")
const AgentSends := preload("res://addons/godot_rl/editor/inspectors/agents/agent_sends.gd")

const NOTHING_DECLARED := "Declares no observation keys; sensors or values written without a key show when the game runs."
const ACTIONS_UNKNOWN := "actions: read when the game runs (this agent's actions cannot be read in the editor)"


static func lines(sends: AgentSends) -> Array[InfoBox.Line]:
	var result: Array[InfoBox.Line] = []
	if sends.observations.is_empty():
		result.append(InfoBox.Line.of(NOTHING_DECLARED, InfoBox.Tone.DIM))
	else:
		result.append(InfoBox.Line.of("obs: " + " · ".join(_observation_names(sends)), InfoBox.Tone.MONO))
		for observation in sends.observations:
			if observation.has_range:
				result.append(InfoBox.Line.of("  %s %s" % [observation.name, observation.range_text()], InfoBox.Tone.DIM))
	result.append(_actions(sends))
	if not sends.reward_sources.is_empty():
		result.append(InfoBox.Line.of("rewards: " + ", ".join(sends.reward_sources), InfoBox.Tone.MONO))
	if not sends.metrics.is_empty():
		result.append(InfoBox.Line.of("metrics: " + ", ".join(sends.metrics), InfoBox.Tone.MONO))
	if not sends.sensors.is_empty():
		result.append(InfoBox.Line.of("sensors: " + ", ".join(sends.sensors), InfoBox.Tone.MONO))
	for problem in sends.problems:
		result.append(InfoBox.Line.of(problem, InfoBox.Tone.WARNING))
	result.append(InfoBox.Line.of("Read from %s; no setup needed." % sends.script_name, InfoBox.Tone.DIM))
	return result


static func _observation_names(sends: AgentSends) -> PackedStringArray:
	var names := PackedStringArray()
	for observation in sends.observations:
		names.append("%s %d" % [observation.name, observation.size])
	return names


static func _actions(sends: AgentSends) -> InfoBox.Line:
	if not sends.actions_known:
		return InfoBox.Line.of(ACTIONS_UNKNOWN, InfoBox.Tone.DIM)
	var branches := PackedStringArray()
	for branch in sends.branches:
		branches.append(_branch(branch, sends.masked))
	return InfoBox.Line.of("actions: " + " · ".join(branches), InfoBox.Tone.MONO)


static func _branch(branch: RLActionBranch, masked: bool) -> String:
	if branch.kind == RLActionBranch.ActionBranchKind.DISCRETE:
		return "%s (%d%s)" % [branch.name, branch.size, ", masked" if masked else ""]
	return "%s (%d values, %s … %s)" % [branch.name, branch.size, str(snappedf(branch.low, 0.001)).trim_suffix(".0"), str(snappedf(branch.high, 0.001)).trim_suffix(".0")]
