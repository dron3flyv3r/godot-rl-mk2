class_name RLObservationWriter
extends RefCounted
## Collects one agent's observation row. The first episode fixes the layout (names, sizes); later
## rows must match it. No string-named overloads.
##
## Every value is scaled to -1..1 from its key's range (2 * (v - low) / (high - low) - 1, clamped).
## The row is the packed vector, then each tensor in write order.

const BAD_VALUE := &"observation.bad_value"
const BAD_RANGE := &"observation.bad_range"

var values := PackedFloat32Array()
var names := PackedStringArray()
## Tensor keys in write order and their values, which follow the vector in the row.
var tensor_keys: Array[RLObservationKey] = []
var tensor_values := PackedFloat32Array()
## Names are recorded only until the layout is fixed.
var record_names := true
## While true, every vector value is also kept as given (before scaling) beside its key, for tools that show or
## check what an agent observes.
var inspect := false
var raw_values := PackedFloat32Array()
var raw_keys: Array[RLObservationKey] = []


func clear() -> void:
	values.resize(0)
	tensor_values.resize(0)
	tensor_keys.clear()
	if record_names:
		names.resize(0)
	if inspect:
		raw_values.resize(0)
		raw_keys.clear()


## Adds a value (float, int, bool, Vector2, Vector3, or a packed array for a values key) under a key,
## scaled to -1..1 from its range.
func add(key: RLObservationKey, value: Variant) -> void:
	if key.is_tensor():
		add_tensor(key, value)
		return
	match typeof(value):
		TYPE_FLOAT, TYPE_INT:
			_add_one(key, float(value), 0)
		TYPE_BOOL:
			_add_one(key, 1.0 if value else 0.0, 0)
		TYPE_VECTOR2:
			_add_one(key, value.x, 0)
			_add_one(key, value.y, 1)
		TYPE_VECTOR3:
			_add_one(key, value.x, 0)
			_add_one(key, value.y, 1)
			_add_one(key, value.z, 2)
		TYPE_PACKED_FLOAT32_ARRAY, TYPE_PACKED_FLOAT64_ARRAY, TYPE_ARRAY:
			if value.size() != key.size:
				_refuse(key, "%d values for a key of size %d." % [value.size(), key.size])
				return
			for i in value.size():
				_add_one(key, float(value[i]), i)
		_:
			_refuse(key, "Cannot observe a %s." % type_string(typeof(value)))


## Adds an unnamed value as-is (prototypes).
func add_value(value: float) -> void:
	values.append(value)
	if record_names:
		names.append("")


## A tensor input of its own (row-major, channels last), scaled like every value.
func add_tensor(key: RLObservationKey, data: PackedFloat32Array) -> void:
	if data.size() != key.size:
		_refuse(key, "%d values for a tensor of %d." % [data.size(), key.size])
		return
	if not _range_ok(key):
		return
	tensor_keys.append(key)
	for v in data:
		tensor_values.append(_scaled(key, v))


## Floats in the row: the vector and every tensor.
func size() -> int:
	return values.size() + tensor_values.size()


## Writes the row (vector, then tensors) into `into` from `offset`.
func write_row(into: PackedFloat32Array, offset: int) -> void:
	for i in values.size():
		into[offset + i] = values[i]
	offset += values.size()
	for i in tensor_values.size():
		into[offset + i] = tensor_values[i]


func _add_one(key: RLObservationKey, value: float, component: int) -> void:
	values.append(_scaled(key, value) if _range_ok(key) else 0.0)
	if inspect:
		raw_values.append(value)
		raw_keys.append(key)
	if record_names:
		names.append(String(key.name) if key.size == 1 else "%s/%d" % [key.name, component])


func _scaled(key: RLObservationKey, value: float) -> float:
	return clampf(2.0 * (value - key.low) / (key.high - key.low) - 1.0, -1.0, 1.0)


func _range_ok(key: RLObservationKey) -> bool:
	if key.low < key.high:
		return true
	RLLog.error_once(BAD_RANGE, "The range %s..%s is empty; low must be below high." % [key.low, key.high], String(key.name))
	return false


func _refuse(key: RLObservationKey, message: String) -> void:
	RLLog.error_once(BAD_VALUE, message, String(key.name))
