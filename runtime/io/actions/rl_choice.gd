class_name RLChoice
extends RLChoiceHandle
## A discrete action field with a mask, read as an int: RLChoice.new(4) or RLChoice.from_enum(Move). For a `value` typed
## as the enum, extend RLEnumChoice.

var value := 0


func _init(count_ := 2, labels_ := PackedStringArray()) -> void:
	_set_choices(count_, labels_, PackedInt64Array())


## A choice over a script enum (`RLChoice.from_enum(Move)`): one choice per member, labels from the
## member names in snake_case, values the members' values.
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
