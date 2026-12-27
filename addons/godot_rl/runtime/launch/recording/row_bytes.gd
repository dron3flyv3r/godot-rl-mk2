extends RefCounted
## One agent's observation row as a recording stores it: an image input as a byte for each value, everything else as the
## 32-bit floats of the row. Preloaded, no class_name.
##
## The bytes are those training stores (core/Data/ImageBytes.cs): the nearest of 256 steps from 0 to 1.

const SpecKeys := preload("res://addons/godot_rl/runtime/agents/spec_keys.gd")


## Values next to each other that are stored the same way.
class RLRun:
	var start := 0
	var end := 0
	var is_image := false


var _runs: Array[RLRun] = []


## For rows of an agent core's observation_spec().
func _init(spec: Dictionary) -> void:
	var tensors: Array = spec[SpecKeys.RLObservationSpec.TENSORS]
	var sizes := PackedInt32Array()
	var in_tensors := 0
	for tensor: Dictionary in tensors:
		sizes.append(RLModelHeader.RLJsonReader.product(tensor[SpecKeys.RLObservationSpec.TENSOR_SHAPE]))
		in_tensors += sizes[-1]
	_add(int(spec[SpecKeys.RLObservationSpec.SIZE]) - in_tensors, false)
	for i in tensors.size():
		_add(sizes[i], tensors[i][SpecKeys.RLObservationSpec.TENSOR_IS_IMAGE])


func of(row: PackedFloat32Array) -> PackedByteArray:
	var bytes := PackedByteArray()
	for run in _runs:
		var values := row.slice(run.start, run.end)
		bytes.append_array(image_bytes(values) if run.is_image else values.to_byte_array())
	return bytes


## The engine rounds to the nearest step as it converts a picture, so there is no loop over pixels here.
static func image_bytes(values: PackedFloat32Array) -> PackedByteArray:
	var picture := Image.create_from_data(values.size(), 1, false, Image.FORMAT_RF, values.to_byte_array())
	picture.convert(Image.FORMAT_R8)
	return picture.get_data()


func _add(count: int, is_image: bool) -> void:
	if count == 0:
		return
	var run := RLRun.new()
	run.start = _runs[-1].end if not _runs.is_empty() else 0
	run.end = run.start + count
	run.is_image = is_image
	_runs.append(run)
