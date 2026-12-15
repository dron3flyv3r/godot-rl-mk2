class_name RLChoice
extends RefCounted
## A discrete action field with a mask: which choice was taken, and which are allowed this step.

var value := 0
var count := 0
var labels := PackedStringArray()
var _allowed := PackedByteArray()


func _init(count_ := 2, labels_ := PackedStringArray()) -> void:
	count = count_
	labels = labels_
	_allowed.resize(count_)
	_allowed.fill(1)


## A choice over a script enum (`RLChoice.from_enum(Move)`): one choice per member, labels from the
## member names in snake_case.
static func from_enum(members: Dictionary) -> RLChoice:
	var labels := PackedStringArray()
	for member: String in members.keys():
		labels.append(member.to_snake_case())
	return RLChoice.new(members.size(), labels)


func forbid(choice: int) -> void:
	_allowed[choice] = 0


func forbid_if(condition: bool, choice: int) -> void:
	if condition:
		forbid(choice)


func allow_all() -> void:
	_allowed.fill(1)


func is_allowed(choice: int) -> bool:
	return _allowed[choice] != 0


func mask() -> PackedByteArray:
	return _allowed
