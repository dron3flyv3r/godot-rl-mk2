class_name RLChoice
extends RefCounted
## A discrete action field with a mask: which choice was taken, and which are allowed this step.
## Over a script enum (from_enum), `value` and the forbid() arguments are the enum's values.

var value := 0
var count := 0
var labels := PackedStringArray()
## The enum member value of each choice (from_enum); empty: choice i has value i.
var values := PackedInt64Array()
var _allowed := PackedByteArray()


func _init(count_ := 2, labels_ := PackedStringArray()) -> void:
	count = count_
	labels = labels_
	_allowed.resize(count_)
	_allowed.fill(1)


## A choice over a script enum (`RLChoice.from_enum(Move)`): one choice per member, labels from the
## member names in snake_case, values the members' values.
static func from_enum(members: Dictionary) -> RLChoice:
	var labels_ := PackedStringArray()
	for member: String in members.keys():
		labels_.append(member.to_snake_case())
	var choice := RLChoice.new(members.size(), labels_)
	choice.values = PackedInt64Array(members.values())
	choice.value = choice.value_at(0)
	return choice


func forbid(choice: int) -> void:
	_allowed[index_of(choice)] = 0


func forbid_if(condition: bool, choice: int) -> void:
	if condition:
		forbid(choice)


func allow_all() -> void:
	_allowed.fill(1)


func is_allowed(choice: int) -> bool:
	return _allowed[index_of(choice)] != 0


func mask() -> PackedByteArray:
	return _allowed


## The choice index of an enum value (of a plain index: itself).
func index_of(choice: int) -> int:
	return values.find(choice) if not values.is_empty() else choice


func value_at(index: int) -> int:
	return values[index] if not values.is_empty() else index
