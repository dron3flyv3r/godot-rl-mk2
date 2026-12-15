class_name RLObservationKey
extends RefCounted
## A typed observation: name, size and declared range (values are scaled to -1..1 from it).
## Declare once as a static var on the agent; pass to RLObservationWriter.add(), or for a tensor key
## (its own network input, e.g. an image for a conv encoder) to RLObservationWriter.add_tensor().

var name: StringName
var size := 1
## Empty for packed values; the tensor's shape (row-major, channels last) for a tensor key.
var shape := PackedInt32Array()
var low := -1.0
var high := 1.0
## Value kind id from the catalog ("float", "bool", "vector2", ...).
var kind: StringName = &"float"


static func scalar(name_: StringName, low_ := -1.0, high_ := 1.0) -> RLObservationKey:
	return _make(name_, &"float", 1, low_, high_)


static func flag(name_: StringName) -> RLObservationKey:
	return _make(name_, &"bool", 1, 0.0, 1.0)


static func vector2(name_: StringName, low_ := -1.0, high_ := 1.0) -> RLObservationKey:
	return _make(name_, &"vector2", 2, low_, high_)


static func vector3(name_: StringName, low_ := -1.0, high_ := 1.0) -> RLObservationKey:
	return _make(name_, &"vector3", 3, low_, high_)


static func values(name_: StringName, size_: int, low_ := -1.0, high_ := 1.0) -> RLObservationKey:
	return _make(name_, &"float", size_, low_, high_)


## A tensor input of its own: `shape` values, row-major, channels last.
static func tensor(name_: StringName, shape_: PackedInt32Array, low_ := -1.0, high_ := 1.0) -> RLObservationKey:
	var count := 1
	for dim in shape_:
		count *= dim
	var key := _make(name_, &"float", count, low_, high_)
	key.shape = shape_
	return key


func is_tensor() -> bool:
	return not shape.is_empty()


static func _make(name_: StringName, kind_: StringName, size_: int, low_: float, high_: float) -> RLObservationKey:
	var key := RLObservationKey.new()
	key.name = name_
	key.kind = kind_
	key.size = size_
	key.low = low_
	key.high = high_
	return key
