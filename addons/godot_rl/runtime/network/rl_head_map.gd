@tool
class_name RLHeadMap
extends RefCounted
## The last layers _heads() makes, one value for each head (RLStd.RLHeads.POLICY, ...).
##
## A head the algorithm needs and the map lacks is network.missing_head.

var _heads := {}


## Sets the value of one head. Returns the map, so calls chain.
func set_head(head: RLHead, value: RLTensor) -> RLHeadMap:
	_heads[head.name] = value
	return self


## The value set for a head, or null.
func get_head(head: RLHead) -> RLTensor:
	return _heads.get(head.name)


# docs: internal
## Each head's value by the head's name, as the trace answers it.
func by_name() -> Dictionary:
	return _heads
