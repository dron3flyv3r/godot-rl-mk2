class_name RLObservationWriter
extends RefCounted
## What an agent writes its observations into, at every decision.
##
## The first decision fixes how many numbers a row has and the order of its keys; a later row that differs is reported
## (agent.observation_changed). No string-named overloads.
##
## Every value is scaled to -1..1 from its key's range (2 * (v - low) / (high - low) - 1, clamped); a flag is 0 or 1.
## The row is the packed vector, then each tensor in name order (whatever order they are written in), as the C#
## ObservationSpec orders them: a declaration and a written row give the same network inputs.
##
## Sensors are written with add_sensor(): their keys' names get the sensor's node name in front, as a key segment
## (RLKeyName.segment_of: "RayCastSensor" -> "ray_cast_sensor/distance"). An agent adds the sensors below it on its own.
## A tensor's full name is a C# key name (RLKeyName); one that is not is refused in every row, the first one reports it.

const SensorContract := preload("res://addons/godot_rl/runtime/sensors/sensor_contract.gd")

## Error: An observation got a value it cannot hold: the wrong number of values for its key, or a type it cannot
## observe.
## Fix: Write a value that matches the key: a float for a scalar key, a Vector2 for a vector2 key, and so on, and as
## many values as the key's size.
const BAD_VALUE := &"observation.bad_value"
## Error: An observation key's range is empty: its low is not below its high.
## Fix: Give the observation key a low below its high.
const BAD_RANGE := &"observation.bad_range"
## Error: A node registered as a sensor has no method to write observations.
## Fix: Make the node extend RLSensor, RLSensor2D or RLSensor3D, or remove it from the agent's sensors.
const NOT_A_SENSOR := &"observation.not_a_sensor"
## Error: A sensor wrote a different number of value names than values.
## Fix: Write one name per value from the sensor, or none.
const BAD_SCALED := &"observation.bad_scaled"
## Error: A sensor's tensor name is not lowercase snake_case segments split by '/'.
## Fix: Rename the tensor, for example 'rays/hit_distance'.
const BAD_TENSOR_NAME := &"observation.bad_tensor_name"

## Stands in the order for what has no name of its own: a plain value, or a sensor with an engine-made name.
const UNNAMED := &""
## Stands in `ranges` for a value that is written as it is.
const NOT_SCALED := Vector2(-INF, INF)

## The numbers written so far, scaled, in the order of the writes. Tensors are not in it.
var values := PackedFloat32Array()
## One name for each of `values`, such as `to_coin/0`. Filled until the first decision has fixed the layout.
var names := PackedStringArray()
## One readable name for each of `values`, such as `to_coin.x`. Filled with `names`.
var labels := PackedStringArray()
## For each of `values`, the range that was scaled to -1..1, from x to y; NOT_SCALED for one that is written as it is. Filled with `names`.
var ranges := PackedVector2Array()
## The keys of the tensors written, in the order of the writes.
##
## The row holds them in tensor_order().
var tensor_keys: Array[RLObservationKey] = []
## The full names of those tensors, with a sensor's name in front. Filled with `names`.
var tensor_names := PackedStringArray()
## The numbers of all tensors, scaled, in the order of the writes.
var tensor_values := PackedFloat32Array()
# docs: internal
## Names are recorded only until the layout is fixed.
var record_names := true
## The agent being observed for.
var agent: Node
## Turn it on to also keep every value as given, with its range, in the `raw_` arrays.
##
## For tools that show or check what an agent observes.
var inspect := false
## With `inspect` on: each of `values` before scaling.
var raw_values := PackedFloat32Array()
## With `inspect` on: the low end of the range for each of `raw_values`; -INF for a value added without a range.
var raw_low := PackedFloat32Array()
## With `inspect` on: the high end of the range for each of `raw_values`; INF for a value added without a range.
var raw_high := PackedFloat32Array()
## With `inspect` on: each of `tensor_values` before scaling; the range is its key's.
var raw_tensor_values := PackedFloat32Array()

# docs: internal
## How the order of this row's keys differs from the first decision's; empty while it does not.
var order_problem := ""

var _prefix := ""
## The name of every write of the first decision's row, in order (a sensor's node name comes before its own writes).
var _order: Array[StringName] = []
var _writes := 0
var _prefixes := PackedStringArray()
var _sensors_written := PackedInt64Array()
var _bridged_tensors := {}
var _tensor_writes := 0
## Indices into tensor_keys in name order, fixed while names are recorded.
var _tensor_order := PackedInt32Array()
## Where each tensor of this row starts in tensor_values.
var _tensor_starts := PackedInt32Array()
## Write positions (in the row's tensor writes) of the tensors refused for their name while names were recorded.
var _refused_tensor_writes := PackedInt32Array()


# docs: internal
## Empties the row; the agent runtime does this before every decision.
func clear() -> void:
	values.resize(0)
	tensor_values.resize(0)
	tensor_keys.clear()
	_tensor_starts.resize(0)
	_prefix = ""
	_prefixes.resize(0)
	_sensors_written.resize(0)
	_tensor_writes = 0
	_writes = 0
	order_problem = ""
	if record_names:
		_order.clear()
		names.resize(0)
		labels.resize(0)
		ranges.resize(0)
		tensor_names.resize(0)
		_tensor_order.resize(0)
		_refused_tensor_writes.resize(0)
	if inspect:
		raw_values.resize(0)
		raw_low.resize(0)
		raw_high.resize(0)
		raw_tensor_values.resize(0)


## Writes what a sensor sees, with the sensor's node name in front of its names. A sensor already written in this row is skipped.
##
## Any node with the sensor protocol, either language. The name becomes a key segment (RLKeyName.segment_of).
func add_sensor(sensor: Node) -> void:
	if not sensor.has_method(SensorContract.WRITE):
		RLLog.error_once(NOT_A_SENSOR, "Not a sensor: it has no %s." % SensorContract.WRITE, str(sensor.get_path()))
		return
	var id := sensor.get_instance_id()
	if _sensors_written.has(id):
		return
	_sensors_written.append(id)
	_follow_order(sensor.name if not sensor.name.begins_with("@") else UNNAMED)
	_prefixes.append(_prefix)
	if record_names:
		_prefix = "%s%s/" % [_prefix, RLKeyName.segment_of(sensor.name)]
	sensor.call(SensorContract.WRITE, self, agent)
	_prefix = _prefixes[_prefixes.size() - 1]
	_prefixes.resize(_prefixes.size() - 1)


## Writes a value under a key, scaled to -1..1 from the key's range and clamped to it. Pass a float or int, a bool, a Vector2, a Vector3, or a packed array with the key's count of numbers.
func add(key: RLObservationKey, value: Variant) -> void:
	if key.is_tensor():
		add_tensor(key, value)
		return
	match typeof(value):
		TYPE_FLOAT, TYPE_INT, TYPE_BOOL:
			if _begin_key(key, 1):
				_add_one(key, float(value), 0)
		TYPE_VECTOR2:
			if _begin_key(key, 2):
				_add_one(key, value.x, 0)
				_add_one(key, value.y, 1)
		TYPE_VECTOR3:
			if _begin_key(key, 3):
				_add_one(key, value.x, 0)
				_add_one(key, value.y, 1)
				_add_one(key, value.z, 2)
		TYPE_PACKED_FLOAT32_ARRAY, TYPE_PACKED_FLOAT64_ARRAY, TYPE_ARRAY:
			if _begin_key(key, value.size()):
				for i in value.size():
					_add_one(key, float(value[i]), i)
		_:
			_refuse(key, "Cannot observe a %s." % type_string(typeof(value)))


## Adds one number as it is, with no name, key or range. An agent cannot declare it, so training refuses it (observation.undeclared): use add().
func add_value(value: float) -> void:
	_follow_order(UNNAMED)
	values.append(value)
	if inspect:
		_inspected(value, -INF, INF)
	if record_names:
		names.append("")
		labels.append("")
		ranges.append(NOT_SCALED)


## Writes a tensor key's numbers, row by row, channels last, each scaled like any value. add() does the same for a tensor key.
func add_tensor(key: RLObservationKey, data: PackedFloat32Array) -> void:
	if not _tensor_name_ok(String(key.name)):
		return
	if data.size() != key.size:
		_refuse(key, "%d values for a tensor of %d." % [data.size(), key.size])
		return
	if not _range_ok(key):
		return
	_follow_order(key.name)
	_add_tensor_key(key, _prefix + String(key.name) if record_names else "")
	if key.scaled:
		for v in data:
			tensor_values.append(_scaled(key, v))
	else:
		tensor_values.append_array(data)
	if inspect:
		raw_tensor_values.append_array(data)


# docs: internal
## Values a C# sensor already scaled to -1..1. `value_names` has one name per value while record_names is true,
## else it is empty. While inspect is true, `raw`, `low` and `high` give each value as the sensor was given it and
## its range (without them the scaled values stand in, read against -1..1).
func add_scaled(scaled: PackedFloat32Array, value_names := PackedStringArray(), raw := PackedFloat32Array(),
		low := PackedFloat32Array(), high := PackedFloat32Array()) -> void:
	values.append_array(scaled)
	if inspect:
		_inspected_many(scaled, raw, low, high)
	if not record_names:
		return
	if value_names.size() != scaled.size():
		RLLog.error_once(BAD_SCALED, "%d names for %d values." % [value_names.size(), scaled.size()], _prefix)
		value_names = PackedStringArray()
		value_names.resize(scaled.size())
	for value_name in value_names:
		names.append(_prefix + value_name)
		labels.append(_prefix + value_name)
		ranges.append(NOT_SCALED)


# docs: internal
## The ranges the values of the add_scaled() just before were scaled from, one for each value (NOT_SCALED: as it is); a C# sensor gives
## them while record_names is true.
func note_ranges(scaled_from: PackedVector2Array) -> void:
	ranges.resize(ranges.size() - scaled_from.size())
	ranges.append_array(scaled_from)


# docs: internal
## A tensor a C# sensor already scaled to -1..1 (an image: 0..1), with the shape its C# key declares; while inspect is
## true, `raw` is the values as the sensor was given them.
func add_scaled_tensor(tensor_name: String, scaled: PackedFloat32Array, shape: PackedInt32Array, is_image: bool,
		raw := PackedFloat32Array()) -> void:
	if not _tensor_name_ok(tensor_name):
		return
	var key: RLObservationKey = _bridged_tensors.get(tensor_name)
	if key == null or key.shape != shape or key.is_image != is_image:
		key = RLObservationKey.tensor(StringName(tensor_name), shape)
		key.is_image = is_image
		_bridged_tensors[tensor_name] = key
	if scaled.size() != key.size:
		RLLog.error_once(BAD_VALUE, "%d values for a tensor of %d." % [scaled.size(), key.size], _prefix + tensor_name)
		return
	_add_tensor_key(key, _prefix + tensor_name if record_names else "")
	tensor_values.append_array(scaled)
	if inspect:
		raw_tensor_values.append_array(raw if raw.size() == scaled.size() else scaled)


## How many numbers the row has so far, tensors included.
func size() -> int:
	return values.size() + tensor_values.size()


# docs: internal
## Appends the row (vector, then tensors in name order) to `row`.
func append_row_to(row: PackedFloat32Array) -> void:
	row.append_array(values)
	if tensor_keys.size() < 2 or _tensor_order.size() != tensor_keys.size():
		row.append_array(tensor_values)
		return
	for tensor in _tensor_order:
		var start := _tensor_starts[tensor]
		row.append_array(tensor_values.slice(start, start + tensor_keys[tensor].size))


# docs: internal
## The tensors as the row holds them: indices into tensor_keys (and tensor_names), in name order.
func tensor_order() -> PackedInt32Array:
	return _tensor_order


## A tensor written into this row; while names are recorded, its full name takes its place in the name order.
func _add_tensor_key(key: RLObservationKey, full_name: String) -> void:
	_tensor_starts.append(tensor_values.size())
	tensor_keys.append(key)
	if not record_names:
		return
	tensor_names.append(full_name)
	var at := 0
	while at < _tensor_order.size() and tensor_names[_tensor_order[at]] < full_name:
		at += 1
	_tensor_order.insert(at, tensor_keys.size() - 1)


## Starts a key's values in the row. False, reported, when the value has not as many numbers as the key.
func _begin_key(key: RLObservationKey, count: int) -> bool:
	if count != key.size:
		_refuse(key, "%d values for a key of size %d." % [count, key.size])
		return false
	_follow_order(key.name)
	return true


## Records the write while names are recorded; later, notes the first write that is not the one the first decision made here.
func _follow_order(write: StringName) -> void:
	if record_names:
		_order.append(write)
	elif _writes < _order.size() and _order[_writes] != write:
		note_order_change(write, _order[_writes])
	_writes += 1


# docs: internal
## A key was written where the first decision wrote another; a C# sensor calls it for its own keys. The first one counts.
func note_order_change(written: StringName, expected: StringName) -> void:
	if order_problem.is_empty():
		order_problem = "'%s' was written where the first decision wrote '%s'" % [written, expected]


func _add_one(key: RLObservationKey, value: float, component: int) -> void:
	values.append(_scaled(key, value) if _range_ok(key) else 0.0)
	if inspect:
		_inspected(value, key.low, key.high)
	if record_names:
		names.append(_prefix + (String(key.name) if key.size == 1 else "%s/%d" % [key.name, component]))
		labels.append(_prefix + key.component_label(component))
		ranges.append(Vector2(key.low, key.high) if key.scaled and key.low < key.high else NOT_SCALED)


func _inspected(value: float, low: float, high: float) -> void:
	raw_values.append(value)
	raw_low.append(low)
	raw_high.append(high)


func _inspected_many(scaled: PackedFloat32Array, raw: PackedFloat32Array, low: PackedFloat32Array, high: PackedFloat32Array) -> void:
	var given := raw.size() == scaled.size() and low.size() == scaled.size() and high.size() == scaled.size()
	for i in scaled.size():
		if given:
			_inspected(raw[i], low[i], high[i])
		else:
			_inspected(scaled[i], -1.0, 1.0)


func _scaled(key: RLObservationKey, value: float) -> float:
	if not key.scaled:
		return value
	return clampf(2.0 * (value - key.low) / (key.high - key.low) - 1.0, -1.0, 1.0)


func _range_ok(key: RLObservationKey) -> bool:
	if key.low < key.high:
		return true
	RLLog.error_once(BAD_RANGE, "The range %s..%s is empty; low must be below high." % [key.low, key.high], String(key.name))
	return false


## The tensor's full name must be a valid C# key name, since it becomes a network input's key. It is checked while
## names are recorded; later rows refuse the tensors written at the same positions, so the row keeps its size.
func _tensor_name_ok(tensor_name: String) -> bool:
	var write := _tensor_writes
	_tensor_writes += 1
	if not record_names:
		return not _refused_tensor_writes.has(write)
	if RLKeyName.is_valid_path(StringName(_prefix + tensor_name)):
		return true
	_refused_tensor_writes.append(write)
	RLLog.error_once(BAD_TENSOR_NAME, "The tensor name '%s' is not lowercase snake_case segments split by '/'." % (_prefix + tensor_name),
			_prefix + tensor_name)
	return false


func _refuse(key: RLObservationKey, message: String) -> void:
	RLLog.error_once(BAD_VALUE, message, String(key.name))
