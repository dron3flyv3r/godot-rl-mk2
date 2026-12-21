@tool
class_name RLHeadMap
extends RefCounted
## The heads a network's _heads() makes itself, by head (an RLStd.Heads constant). A head the algorithm needs and
## the map lacks is network.missing_head.

var _heads := {}


func set_head(head: StringName, value: RLTensor) -> RLHeadMap:
	_heads[head] = value
	return self


func get_head(head: StringName) -> RLTensor:
	return _heads.get(head)


func heads() -> Dictionary:
	return _heads
