@tool
class_name RLHeadMap
extends RefCounted
## The heads a network's _heads() makes itself, by head (RLStd.Heads.POLICY, ...). A head the algorithm needs and
## the map lacks is network.missing_head.

var _heads := {}


func set_head(head: RLHead, value: RLTensor) -> RLHeadMap:
	_heads[head.name] = value
	return self


func get_head(head: RLHead) -> RLTensor:
	return _heads.get(head.name)


## Each head's value by the head's name, as the trace answers it.
func by_name() -> Dictionary:
	return _heads
