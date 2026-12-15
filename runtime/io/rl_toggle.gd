class_name RLToggle
extends RefCounted
## A two-way action field (off, on) with a mask: forbid_if() turns "on" off for this step.

var value := false
var _on_allowed := true


func forbid_if(condition: bool) -> void:
	if condition:
		_on_allowed = false


func allow_all() -> void:
	_on_allowed = true


func mask() -> PackedByteArray:
	return PackedByteArray([1, 1 if _on_allowed else 0])
