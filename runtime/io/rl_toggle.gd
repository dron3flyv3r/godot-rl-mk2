class_name RLToggle
extends RefCounted
## A two-way action field (off, on) with a mask: forbid_if() turns "on" off for this step.

var value := false
var _allowed := PackedByteArray([1, 1])


func forbid_if(condition: bool) -> void:
	if condition:
		_allowed[1] = 0


func allow_all() -> void:
	_allowed[1] = 1


func mask() -> PackedByteArray:
	return _allowed
