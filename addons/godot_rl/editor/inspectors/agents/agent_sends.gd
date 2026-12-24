@tool
extends RefCounted
## What an agent script sends the learning side: the observation keys, the action branches, the reward sources and the
## metrics it declares, and the sensors under the agent. Read from the script (agent_sends_reader.gd) at Inspector
## time. Preloaded, no class_name.

const RLSentObservation := preload("res://addons/godot_rl/editor/inspectors/agents/sent_observation.gd")

## The agent script's file name ("reach_agent.gd").
var script_name := ""
var observations: Array[RLSentObservation] = []
var branches: Array[RLActionBranch] = []
## False when the actions could not be read (a C# agent, or an action set that does not load).
var actions_known := false
var masked := false
var reward_sources := PackedStringArray()
var metrics := PackedStringArray()
## "Rays (RLRayCastSensor3D)": the sensor nodes below the agent, whose values are known only when the game runs.
var sensors := PackedStringArray()
var problems := PackedStringArray()


func observation_count() -> int:
	var count := 0
	for observation in observations:
		count += observation.size
	return count


## This reading with `sensors_` as the sensors (they belong to one agent in a scene, the rest to the script).
func with_sensors(sensors_: PackedStringArray) -> RefCounted:
	var copy = get_script().new()
	copy.script_name = script_name
	copy.observations = observations
	copy.branches = branches
	copy.actions_known = actions_known
	copy.masked = masked
	copy.reward_sources = reward_sources
	copy.metrics = metrics
	copy.sensors = sensors_
	copy.problems = problems
	return copy
