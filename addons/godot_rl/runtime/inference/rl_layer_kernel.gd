@abstract
class_name RLLayerKernel
extends RefCounted
## The GDScript inference kernel of one graph node (same op id as the C# layer). Computes in double
## precision (GDScript floats), so it agrees with C# to 1e-5. An outside kernel is a class_name script
## extending this one: layer_kernels.gd finds it through the global class list.

var output_size := 0
## The output's per-row shape when it is not flat (a convolution's [height, width, filters]); empty means
## [output_size]. The next kernels read it as their input_shapes.
var output_shape := PackedInt32Array()

var _output := PackedFloat64Array()


## The op id, the same as the C# layer type's.
@abstract func id() -> StringName


## Called once with the node's settings and weights.
@abstract func setup(context: RLKernelSetup) -> void


## inputs: one PackedFloat64Array per input node, [rows * size]; returns [rows * output_size].
@abstract func run(inputs: Array[PackedFloat64Array], rows: int) -> PackedFloat64Array


## Floats of one row's state; 0 for every kernel without memory (RLRecurrentKernel overrides it).
func state_size() -> int:
	return 0


## The kernel's own output array for `rows` rows: kept between runs and resized only when the row
## count changes, so a run allocates nothing.
func output_rows(rows: int) -> PackedFloat64Array:
	if _output.size() != rows * output_size:
		_output.resize(rows * output_size)
	return _output
