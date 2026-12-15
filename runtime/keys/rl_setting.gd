class_name RLSetting
extends RefCounted
## Twin of GodotRL.Keys.Setting: a policy setting a model exposes at inference (temperature).

var name: StringName
var default_value: float
var min_value: float
var max_value: float


func _init(name_: StringName, default_value_: float, min_value_ := -INF, max_value_ := INF) -> void:
	name = name_
	default_value = default_value_
	min_value = min_value_
	max_value = max_value_


func allows(value: float) -> bool:
	return value >= min_value and value <= max_value
