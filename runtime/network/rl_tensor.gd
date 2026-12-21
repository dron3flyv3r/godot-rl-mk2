class_name RLTensor
extends RefCounted
## A value in a network while it is traced: the node that makes it, never numbers. Each method records one node.
## Branching on one (if x: ...) is network.data_branch: branch on the network's settings instead.

const _NotBuilt := "Not built yet: part B (the GDScript network API)."


func add(_other: RLTensor) -> RLTensor:
	return _not_built()


func sub(_other: RLTensor) -> RLTensor:
	return _not_built()


func mul(_other: RLTensor) -> RLTensor:
	return _not_built()


func div(_other: RLTensor) -> RLTensor:
	return _not_built()


func relu() -> RLTensor:
	return _not_built()


func tanh() -> RLTensor:
	return _not_built()


func sigmoid() -> RLTensor:
	return _not_built()


## One concat node joining the parts along their last axis.
static func concat(_parts: Array[RLTensor]) -> RLTensor:
	push_error(_NotBuilt)
	return null


func _not_built() -> RLTensor:
	push_error(_NotBuilt)
	return null
