class_name RLObservationKey
extends RefCounted
## A typed observation: name, size and declared range (values are scaled to -1..1 from it, except a flag's).
## Declare once as a static var on the agent; pass to RLObservationWriter.add(), or for a tensor key
## (its own network input, e.g. an image for a conv encoder) to RLObservationWriter.add_tensor().

const VECTOR2_KIND := &"vector2"
const VECTOR3_KIND := &"vector3"
const AXES := ["x", "y", "z"]

var name: StringName
var size := 1
## Empty for packed values; the tensor's shape (row-major, channels last) for a tensor key.
var shape := PackedInt32Array()
var low := -1.0
var high := 1.0
## Value kind id from the catalog ("float", "bool", "vector2", ...).
var kind: StringName = &"float"
## False: the value is observed as given, not scaled from the range (a flag's 0 or 1, as a C# bool key observes it).
var scaled := true


static func scalar(name_: StringName, low_ := -1.0, high_ := 1.0) -> RLObservationKey:
	return _make(name_, &"float", 1, low_, high_)


## Observed as 0 or 1.
static func flag(name_: StringName) -> RLObservationKey:
	var key := _make(name_, &"bool", 1, 0.0, 1.0)
	key.scaled = false
	return key


static func vector2(name_: StringName, low_ := -1.0, high_ := 1.0) -> RLObservationKey:
	return _make(name_, VECTOR2_KIND, 2, low_, high_)


static func vector3(name_: StringName, low_ := -1.0, high_ := 1.0) -> RLObservationKey:
	return _make(name_, VECTOR3_KIND, 3, low_, high_)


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


## What a person reads for the key's `component`-th value: the name for a single value, "to_target.x" for a vector's
## axes, "rays/3" for the third of several values.
func component_label(component: int) -> String:
	if size == 1:
		return String(name)
	if kind == VECTOR2_KIND or kind == VECTOR3_KIND:
		return "%s.%s" % [name, AXES[component]]
	return "%s/%d" % [name, component]


static func _make(name_: StringName, kind_: StringName, size_: int, low_: float, high_: float) -> RLObservationKey:
	var key := RLObservationKey.new()
	key.name = name_
	key.kind = kind_
	key.size = size_
	key.low = low_
	key.high = high_
	return key
