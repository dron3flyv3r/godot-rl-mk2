@tool
extends RefCounted
## How large a recording will be: what the game writes for each step (runtime/launch/recording/recording_file.gd). Preloaded, no
## class_name.

## Before the observation of a step: what it is, the agent, the episode, the step.
const STEP_START_BYTES := 1 + 2 + 4 + 4
const FLOAT_BYTES := 4
const MEGABYTE := 1_000_000.0


## The bytes of one step of an agent that `header` was trained for: pictures one byte for each value, everything else as floats.
static func of_step(header: RLModelHeader) -> int:
	var bytes := STEP_START_BYTES + FLOAT_BYTES
	for input in header.observation_inputs:
		var values := RLModelHeader.RLJsonReader.product(input["shape"])
		bytes += values if _is_image(header, input["name"]) else values * FLOAT_BYTES
	for action in header.actions:
		var size := int(action["size"])
		# A choice, and a byte for each that says whether it was allowed.
		bytes += FLOAT_BYTES * size if action["kind"] == "continuous" else FLOAT_BYTES + size
	return bytes


## "9 MB", "70 KB".
static func text(bytes: int) -> String:
	if bytes >= MEGABYTE:
		return "%d MB" % roundi(bytes / MEGABYTE)
	return "%d KB" % maxi(roundi(bytes / 1000.0), 1)


## The typed header leaves the mark out.
static func _is_image(header: RLModelHeader, input_name: StringName) -> bool:
	var observations: Dictionary = header.signature.get("observations", {})
	for input: Dictionary in observations.get("inputs", []):
		if StringName(input["name"]) == input_name:
			return input.get("image", false)
	return false
