class_name RLSetting
extends RefCounted
## A setting you can change on a trained policy while it plays, such as temperature. The built-in ones are in
## RLStd.RLSettings; game code only reads them.
##
## Twin of GodotRL.Keys.Setting.

## The kind of number a setting holds.
##
## Mirrors GodotRL.Keys.ScalarKind.
enum RLScalarKind { FLOAT, INT, BOOL }

## The setting's name.
var name: StringName
## Whether it is a float, an int or a bool.
var kind: RLScalarKind = RLScalarKind.FLOAT
## The value when nothing is set.
var default_value: float
## The smallest value it takes.
var min_value: float
## The largest value it takes.
var max_value: float


## Makes a setting. The plugin declares them; see RLStd.RLSettings.
func _init(name_: StringName, default_value_: float, min_value_ := -INF, max_value_ := INF,
		kind_: RLScalarKind = RLScalarKind.FLOAT) -> void:
	name = name_
	kind = kind_
	default_value = default_value_
	min_value = min_value_
	max_value = max_value_


## Whether `value` is in the range.
func allows(value: float) -> bool:
	return value >= min_value and value <= max_value
