@tool
extends RefCounted
## One observation key an agent sends: its name, how many values, and the range its values are scaled from, when the
## script says it. Preloaded, no class_name.

var name := ""
var size := 1
var has_range := false
var low := -1.0
var high := 1.0
## Empty unless the key is a tensor of its own.
var shape := PackedInt32Array()


func range_text() -> String:
	return "%s … %s" % [_number(low), _number(high)] if has_range else ""


func _number(value: float) -> String:
	return str(snappedf(value, 0.001)).trim_suffix(".0")
