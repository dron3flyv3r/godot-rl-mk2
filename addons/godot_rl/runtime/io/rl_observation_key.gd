class_name RLObservationKey
extends RefCounted
## One thing an agent sees: its name, how many numbers it is and the range they can take.
##
## Declare it once as a static var on the agent or sensor, and pass it to RLObservationWriter.add(). Values are scaled
## to -1..1 from the range, except a flag's. A tensor key is a network input of its own (an image for a conv encoder).

const VECTOR2_KIND := &"vector2"
const VECTOR3_KIND := &"vector3"
const AXES := ["x", "y", "z"]

## The key's name, shown in the editor and saved in the model.
var name: StringName
## How many numbers one value of this key is.
var size := 1
## A tensor key's shape (row by row, channels last); empty for any other key.
var shape := PackedInt32Array()
## Whether the key is an image: a tensor of numbers from 0 to 1 in 256 steps.
##
## Training keeps an image as bytes, a quarter of the memory, and does not normalize it.
var is_image := false
## The lowest value the game makes: written as -1.
var low := -1.0
## The highest value the game makes: written as 1.
var high := 1.0
## What the key holds: `float`, `bool`, `vector2` or `vector3`.
##
## Value kind id from the catalog.
var kind: StringName = &"float"
## Whether values are scaled from the range. Off for a flag, which is written as 0 or 1.
##
## A C# bool key observes the same way.
var scaled := true


## A key for one number (a float or an int).
static func scalar(name_: StringName, low_ := -1.0, high_ := 1.0) -> RLObservationKey:
	return _make(name_, &"float", 1, low_, high_)


## A key for a yes or no, written as 1 or 0.
static func flag(name_: StringName) -> RLObservationKey:
	var key := _make(name_, &"bool", 1, 0.0, 1.0)
	key.scaled = false
	return key


## A key for a Vector2: two numbers, each scaled from the same range.
static func vector2(name_: StringName, low_ := -1.0, high_ := 1.0) -> RLObservationKey:
	return _make(name_, VECTOR2_KIND, 2, low_, high_)


## A key for a Vector3: three numbers, each scaled from the same range.
static func vector3(name_: StringName, low_ := -1.0, high_ := 1.0) -> RLObservationKey:
	return _make(name_, VECTOR3_KIND, 3, low_, high_)


## A key for a fixed count of numbers, written from a packed array.
static func values(name_: StringName, size_: int, low_ := -1.0, high_ := 1.0) -> RLObservationKey:
	return _make(name_, &"float", size_, low_, high_)


## A key for a grid or image: a network input of its own, with `shape_` numbers, row by row, channels last.
##
## Its name must be lowercase snake_case segments split by `/`.
static func tensor(name_: StringName, shape_: PackedInt32Array, low_ := -1.0, high_ := 1.0) -> RLObservationKey:
	var count := 1
	for dim in shape_:
		count *= dim
	var key := _make(name_, &"float", count, low_, high_)
	key.shape = shape_
	return key


## A key for an image: a grid of `height` rows, `width` columns and `channels` numbers per cell, each from 0 to 1 and written as it is.
##
## Numbers are kept in 256 steps, as in a picture file, so it also suits a grid of flags. Its name follows the rules of tensor().
static func image(name_: StringName, height: int, width: int, channels: int) -> RLObservationKey:
	var key := tensor(name_, PackedInt32Array([height, width, channels]), 0.0, 1.0)
	key.scaled = false
	key.is_image = true
	return key


## True for a key made with tensor() or image().
func is_tensor() -> bool:
	return not shape.is_empty()


## What a person reads for the key's number at `component`: the name alone for one number, `to_goal.x` for a vector, `ammo/2` for several values.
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
