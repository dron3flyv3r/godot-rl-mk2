@tool
class_name RLInputs
extends RefCounted
## What forward() reads in one stream: the packed vector of value observations, each tensor observation, and the action
## where a head reads it (a Q critic). Only what forward() reads becomes a graph input.

const Recorder := preload("res://addons/godot_rl/runtime/network/trace/trace_recorder.gd")

## The graph input names (C#: ObservationKey.Vector and .Action), checked against the C# keys by the std-keys golden.
const VECTOR := &"vector"
const ACTION := &"action"

var _recorder: Recorder


static func _of(recorder: Recorder) -> RLInputs:
	var inputs := RLInputs.new()
	inputs._recorder = recorder
	return inputs


## The packed vector of every value observation.
func vector() -> RLTensor:
	return _recorder.input(VECTOR)


## A tensor observation (its own input, such as an image), by its key: the agent's own, or a sensor's (written under
## the sensor's name, "radar_sensor/radar"), when one sensor writes it.
func tensor(key: RLObservationKey) -> RLTensor:
	return _recorder.input_of_key(key.name)


## Every observation (the vector first, then each tensor in name order, the order of the row an agent writes); not
## the action.
func observations() -> Array[RLTensor]:
	var values: Array[RLTensor] = []
	for id in _recorder.observation_ids():
		values.append(_recorder.input(id))
	return values


## The shape of each observation, in observations()' order, without reading any: what _build() sizes its layer lists by.
func observation_shapes() -> Array[PackedInt32Array]:
	var shapes: Array[PackedInt32Array] = []
	for id in _recorder.observation_ids():
		shapes.append(_recorder.input_shape(id))
	return shapes


## Whether this stream's head reads the action (a Q critic).
func has_action() -> bool:
	return _recorder.has_input(ACTION)


## The action; network.no_action where there is none (check has_action()).
func action() -> RLTensor:
	return _recorder.input(ACTION, Recorder.NO_ACTION)
