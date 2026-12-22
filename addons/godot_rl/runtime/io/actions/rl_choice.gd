class_name RLChoice
extends RLChoiceHandle
## One option out of several, read as an int, with a mask: RLChoice.new(4) or RLChoice.from_enum(Move).
##
## For a `value` typed as the enum, extend RLEnumChoice.

## The option the agent chose: its number from 0, or for from_enum() the enum member's value.
var value := 0


## A choice between `count_` numbered options. `labels_` can name them for the model and the debugging tools.
func _init(count_ := 2, labels_ := PackedStringArray()) -> void:
	_set_choices(count_, labels_, PackedInt64Array())


## A choice with one option for each member of an enum: RLChoice.from_enum(Move). `value` then holds a member.
##
## Labels are the member names in snake_case, values the members' values.
static func from_enum(members: Dictionary) -> RLChoice:
	var member_labels := PackedStringArray()
	for member: String in members.keys():
		member_labels.append(member.to_snake_case())
	var choice := RLChoice.new()
	choice._set_choices(members.size(), member_labels, PackedInt64Array(members.values()))
	choice.value = choice.value_at(0)
	return choice


func _rl_get() -> Variant:
	return value


func _rl_set(decided: Variant) -> void:
	value = decided
