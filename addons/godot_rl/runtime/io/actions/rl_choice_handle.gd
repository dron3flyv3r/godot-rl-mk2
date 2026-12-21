@abstract
class_name RLChoiceHandle
extends RLActionHandle
## A discrete action field with a mask. Over a script enum, the choices are named by the enum's values: those are what
## `value` holds and what forbid() takes. The `value` itself is declared by the subclass, with its type.

## Error: forbid(), forbid_if() or is_allowed() got a choice the action does not have; the call does nothing.
## Fix: Pass a member of the action's own enum, or a number from 0 to one less than its number of choices.
const UNKNOWN_CHOICE := &"agent.unknown_choice"

var count := 0
var labels := PackedStringArray()
## The enum value of each choice; empty: choice i has value i.
var values := PackedInt64Array()
var _allowed := PackedByteArray()


func forbid(choice: int) -> void:
	if _knows(choice):
		_allowed[index_of(choice)] = 0


func forbid_if(condition: bool, choice: int) -> void:
	if condition:
		forbid(choice)


func is_allowed(choice: int) -> bool:
	return _knows(choice) and _allowed[index_of(choice)] != 0


## The choice index of an enum value, -1 when it is no member (of a plain index: itself).
func index_of(choice: int) -> int:
	return values.find(choice) if not values.is_empty() else choice


func value_at(index: int) -> int:
	return values[index] if not values.is_empty() else index


func _knows(choice: int) -> bool:
	var index := index_of(choice)
	if index >= 0 and index < count:
		return true
	RLLog.error_once(UNKNOWN_CHOICE, "%d is not one of the action's choices (%s)." % [choice,
			", ".join(labels) if not labels.is_empty() else "0 to %d" % (count - 1)], str(choice))
	return false


func _set_choices(count_: int, labels_: PackedStringArray, values_: PackedInt64Array) -> void:
	count = count_
	labels = labels_
	values = values_
	_allowed.resize(count_)
	_allowed.fill(1)


func _rl_describe(field: RLField, _path: String) -> RLDiagnostic:
	field.set_discrete(&"enum", labels, values)
	field.choices = count
	field.maskable = true
	return null


func _rl_mask() -> PackedByteArray:
	return _allowed


func _rl_allow_all() -> void:
	_allowed.fill(1)
