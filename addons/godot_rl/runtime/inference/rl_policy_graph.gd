# docs: internal
@abstract
class_name RLPolicyGraph
extends RefCounted
## A model's network, ready to run: observation rows in, the policy head's rows out. RLKernelGraph runs it in GDScript,
## csharp_graph.gd in C#. Picking actions from the output is RLPolicy's.

var input_size := 0
## Floats of one row's state: the memory layers' state sizes in node order; 0 without memory.
var state_size := 0
## Floats of one row of the policy output.
var output_size := 0


## observations [rows * input_size] -> the policy head's parameter rows, valid until the next run. With memory, reads
## `state` [rows * state_size] and leaves the next state in next_state().
func run(observations: PackedFloat32Array, rows: int, state := PackedFloat64Array()) -> PackedFloat64Array:
	if observations.size() != rows * input_size:
		RLLog.error("RLPolicyGraph.run: expected %d observation values (%d rows of %d), got %d."
				% [rows * input_size, rows, input_size, observations.size()])
		return PackedFloat64Array()
	if state_size > 0 and state.size() != rows * state_size:
		RLLog.error("RLPolicyGraph.run: expected %d state values (%d rows of %d), got %d."
				% [rows * state_size, rows, state_size, state.size()])
		return PackedFloat64Array()
	return _compute(observations, rows, state)


## The state the last run() produced; empty without memory.
@abstract func next_state() -> PackedFloat64Array


## Fresh state rows (episode start).
@abstract func reset_state(rows: int) -> PackedFloat64Array


@abstract func _compute(observations: PackedFloat32Array, rows: int, state: PackedFloat64Array) -> PackedFloat64Array
