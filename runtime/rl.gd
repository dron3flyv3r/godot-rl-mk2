class_name RL
extends RefCounted
## GDScript entry points for game code.


## The node's reproducible random stream (node/<path> under the run's seed); random without an Academy.
static func rng_for(node: Node) -> RandomNumberGenerator:
	push_error("RL.rng_for: not implemented")
	return null


## The curriculum stage the node's agent is in; -1 without a curriculum.
static func get_lesson(node: Node) -> int:
	return -1
