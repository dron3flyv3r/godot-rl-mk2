extends RefCounted
## One agent's turn among the agents that spread their decisions: the tick of each decision period it begins to decide on.
## Preloaded, no class_name.

const NOT_TAKEN := 0

var _turn := NOT_TAKEN


## Whether this tick of `stepper` is the agent's. The first call takes a turn, which the agent keeps.
func is_now(stepper: Node, decision_period: int) -> bool:
	if _turn == NOT_TAKEN:
		_turn = stepper.take_turn()
	return posmod(stepper.ticks - _turn, decision_period) == 0
