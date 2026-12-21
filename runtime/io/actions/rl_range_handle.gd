@abstract
class_name RLRangeHandle
extends RLActionHandle
## A continuous action field with a range, the same for every axis. The range is read once per action set script:
## changing it later has no effect. The subclass declares `value` with its type.

var low := -1.0
var high := 1.0


func _init(low_ := -1.0, high_ := 1.0) -> void:
	low = low_
	high = high_


## The value kind id (RLCatalog.VALUE_KINDS) of `value`.
@abstract func _rl_kind_id() -> StringName


func _rl_describe(field: RLField, path: String) -> RLDiagnostic:
	return field.set_action_range(_rl_kind_id(), low, high, path)
