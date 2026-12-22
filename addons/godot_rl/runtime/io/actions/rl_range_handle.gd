@abstract
class_name RLRangeHandle
extends RLActionHandle
## What RLRange, RLRange2 and RLRange3 share: a range, the same for every axis. It is read once, so changing it while
## the game runs has no effect.
##
## Read once per action set script. The subclass declares `value` with its type.

## The lowest value the agent can choose.
var low := -1.0
## The highest value the agent can choose.
var high := 1.0


## The two ends of the range. You call it on RLRange, RLRange2 or RLRange3, as in RLRange2.new(-2.0, 2.0).
func _init(low_ := -1.0, high_ := 1.0) -> void:
	low = low_
	high = high_


## The value kind id (RLCatalog.VALUE_KINDS) of `value`.
@abstract func _rl_kind_id() -> StringName


func _rl_describe(field: RLField, path: String) -> RLDiagnostic:
	return field.set_action_range(_rl_kind_id(), low, high, path)
