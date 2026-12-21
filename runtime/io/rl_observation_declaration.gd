class_name RLObservationDeclaration
extends RefCounted
## The observations an agent will write, known without running the game: its static RLObservationKey variables, then
## what each sensor below it declares (_rl_sensor_declare). The editor traces networks from it; a run checks that what
## the agent writes matches it (observation.undeclared).

const _NotBuilt := "Not built yet: part D (observation declaration)."


## A value key (packed into the vector).
func add(_key: RLObservationKey) -> void:
	push_error(_NotBuilt)


## A tensor key (its own network input).
func add_tensor(_key: RLObservationKey) -> void:
	push_error(_NotBuilt)
