class_name RLInputs
extends RefCounted
## What forward() reads: the packed vector of value observations, each tensor observation, and the action where a
## head reads it (a Q critic).

const _NotBuilt := "Not built yet: part B (the GDScript network API)."


## The packed vector of every value observation.
func vector() -> RLTensor:
	push_error(_NotBuilt)
	return null


## A tensor observation (its own input, such as an image), by its key.
func tensor(_key: RLObservationKey) -> RLTensor:
	push_error(_NotBuilt)
	return null


func has_action() -> bool:
	push_error(_NotBuilt)
	return false


## The action; network.no_action where there is none.
func action() -> RLTensor:
	push_error(_NotBuilt)
	return null
