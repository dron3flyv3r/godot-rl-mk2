@abstract
class_name RLRecurrentKernel
extends RLLayerKernel
## Runs a layer with memory in GDScript, such as an LSTM: it reads each row's state and keeps the next one.
##
## Twin of GodotRL.Inference.IRecurrentKernel. The built-in ones: lstm and gru (memory_kernels.gd).


## You write it: how many numbers the layer remembers for one row.
@abstract func state_size() -> int


## You write it: the state at the start of an episode, `state_size()` numbers.
@abstract func reset_state() -> PackedFloat64Array


## You write it: compute the output of `rows` rows from `inputs` and `state` (the rows' states end to end), and keep
## the new state for `next_state()`.
@abstract func run_step(inputs: Array[PackedFloat64Array], state: PackedFloat64Array, rows: int) -> PackedFloat64Array


## You write it: the state the last `run_step()` produced.
@abstract func next_state() -> PackedFloat64Array


# docs: internal
## A memory kernel runs through run_step(); the graph never calls run().
func run(_inputs: Array[PackedFloat64Array], _rows: int) -> PackedFloat64Array:
	push_error("RLRecurrentKernel.run: memory kernels run through run_step()")
	return PackedFloat64Array()
