@abstract
class_name RLChoiceHandle
extends RLActionHandle
## What RLChoice and RLEnumChoice share: the options and the mask. For an enum, an option is the member itself: that is
## what `value` holds and what forbid() takes.
##
## The `value` itself is declared by the subclass, with its type.

## Error: forbid(), forbid_if() or is_allowed() got a choice the action does not have; the call does nothing.
## Fix: Pass a member of the action's own enum, or a number from 0 to one less than its number of choices.
const UNKNOWN_CHOICE := &"agent.unknown_choice"

## How many options there are.
var count := 0
## The name of each option; empty for numbered options.
var labels := PackedStringArray()
## The enum value of each option; empty when option 0 is the value 0, option 1 the value 1 and so on.
var values := PackedInt64Array()
var _allowed := PackedByteArray()


## The agent cannot pick this option at its next decision. Call it in _write_action_mask().
func forbid(choice: int) -> void:
	if _knows(choice):
		_allowed[index_of(choice)] = 0


## forbid(), when `condition` is true.
func forbid_if(condition: bool, choice: int) -> void:
	if condition:
		forbid(choice)


## Whether the mask still allows the option.
func is_allowed(choice: int) -> bool:
	return _knows(choice) and _allowed[index_of(choice)] != 0


## The position of an option, counted from 0; -1 for a value the enum does not have. Numbered options give back the
## number.
func index_of(choice: int) -> int:
	return values.find(choice) if not values.is_empty() else choice


## The value of the option at a position, counted from 0.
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
