@tool
extends RefCounted
## Where recordings lie, what a new one is called, how large it will be, and whether one holds anything: "GDRLREC1", the length of the
## header, the header, then the steps (docs/design/recording.md). Preloaded, no class_name.

const FOLDER := "_recordings"
const EXTENSION := ".rlrec"
const MAGIC_BYTES := 8
const HEADER_LENGTH_BYTES := 4
## Before the observation of a step: what it is, the agent, the episode, the step.
const STEP_START_BYTES := 1 + 2 + 4 + 4
const FLOAT_BYTES := 4
const MEGABYTE := 1_000_000.0


static func new_path(runs_folder: String, scene: String) -> String:
	var time := Time.get_datetime_string_from_system().replace("-", "").replace(":", "").replace("T", "_")
	return runs_folder.path_join(FOLDER).path_join("%s_%s%s" % [scene.get_file().get_basename(), time, EXTENSION])


## The bytes of one step of an agent that `header` was trained for: pictures one byte for each value, everything else as floats.
static func step_bytes(header: RLModelHeader) -> int:
	var bytes := STEP_START_BYTES + FLOAT_BYTES
	for input in header.observation_inputs:
		var values := 1
		for size: int in input["shape"]:
			values *= size
		bytes += values if _is_image(header, input["name"]) else values * FLOAT_BYTES
	for action in header.actions:
		bytes += FLOAT_BYTES * (int(action["size"]) if action["kind"] == "continuous" else 1)
	return bytes


## "9 MB", "70 KB".
static func size_text(bytes: int) -> String:
	if bytes >= MEGABYTE:
		return "%d MB" % roundi(bytes / MEGABYTE)
	return "%d KB" % maxi(roundi(bytes / 1000.0), 1)


## Whether anything was written after the header.
static func holds_steps(path: String) -> bool:
	var file := FileAccess.open(path, FileAccess.READ)
	if file == null or file.get_length() < MAGIC_BYTES + HEADER_LENGTH_BYTES:
		return false
	file.seek(MAGIC_BYTES)
	return file.get_length() > MAGIC_BYTES + HEADER_LENGTH_BYTES + file.get_32()


## The typed header leaves the mark out.
static func _is_image(header: RLModelHeader, input_name: StringName) -> bool:
	var observations: Dictionary = header.signature.get("observations", {})
	for input: Dictionary in observations.get("inputs", []):
		if StringName(input["name"]) == input_name:
			return input.get("image", false)
	return false
