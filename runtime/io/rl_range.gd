class_name RLRange
extends RefCounted
## A continuous action field with a declared range, for values @export_range cannot annotate (a Vector2
## thrust): `var thrust := RLRange.vector2(-1.0, 1.0)`. RLSchema reads it as one continuous branch of
## value_size() values; the runtime writes the decided value before _on_actions().

var low := -1.0
var high := 1.0
## float, Vector2 or Vector3, matching the kind the handle was made with.
var value: Variant = 0.0
## The value kind id (RLCatalog.VALUE_KINDS): &"float", &"vector2" or &"vector3".
var kind_id: StringName = &"float"


func _init(low_ := -1.0, high_ := 1.0, value_: Variant = 0.0, kind_id_: StringName = &"float") -> void:
	low = low_
	high = high_
	value = value_
	kind_id = kind_id_


static func scalar(low_: float, high_: float) -> RLRange:
	return RLRange.new(low_, high_, 0.0, &"float")


static func vector2(low_: float, high_: float) -> RLRange:
	return RLRange.new(low_, high_, Vector2.ZERO, &"vector2")


static func vector3(low_: float, high_: float) -> RLRange:
	return RLRange.new(low_, high_, Vector3.ZERO, &"vector3")


## Flat values: 1, 2 or 3.
func value_size() -> int:
	match kind_id:
		&"vector2":
			return 2
		&"vector3":
			return 3
	return 1
