@abstract
class_name RLRecurrentKernel
extends RLLayerKernel
## A memory layer's GDScript kernel (twin of GodotRL.Inference.IRecurrentKernel): reads each row's
## state and leaves the next state in next_state(). The built-in ones: lstm and gru (memory_kernels.gd).


@abstract func state_size() -> int


## A fresh state row (episode start) of state_size() values.
@abstract func reset_state() -> PackedFloat64Array


## inputs as RLLayerKernel.run, state [rows * state_size()]; returns [rows * output_size] and keeps
## the next state for next_state().
@abstract func run_step(inputs: Array[PackedFloat64Array], state: PackedFloat64Array, rows: int) -> PackedFloat64Array


## The state run_step() produced, [rows * state_size()].
@abstract func next_state() -> PackedFloat64Array


## A memory kernel runs through run_step(); the graph never calls run().
func run(_inputs: Array[PackedFloat64Array], _rows: int) -> PackedFloat64Array:
	push_error("RLRecurrentKernel.run: memory kernels run through run_step()")
	return PackedFloat64Array()
