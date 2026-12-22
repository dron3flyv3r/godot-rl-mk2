@abstract
class_name RLLayerKernel
extends RefCounted
## Runs one layer of a model in GDScript. A class_name script that extends it is found by itself.
##
## Same op id as the C# layer. Computes in double precision (GDScript floats), so it agrees with C# to 1e-5.
## layer_kernels.gd finds it through the global class list.

## Values the layer gives for one row. Set it in `setup()`.
var output_size := 0
## The shape of one output row when it is not a flat list, such as [height, width, filters] after a convolution.
var output_shape := PackedInt32Array()

var _output := PackedFloat64Array()


## You write it: the name of the layer in the model file, the same as the C# layer's.
@abstract func id() -> StringName


## You write it: read the layer's settings and weights and set `output_size`. Called once.
@abstract func setup(context: RLKernelSetup) -> void


## You write it: compute the output of `rows` rows. `inputs` holds one array per input of the layer, rows end to end.
@abstract func run(inputs: Array[PackedFloat64Array], rows: int) -> PackedFloat64Array


## Numbers the layer remembers for one row: 0 for a layer without memory.
func state_size() -> int:
	return 0


## The array to write the output into and return. It is reused, so playing allocates nothing.
func output_rows(rows: int) -> PackedFloat64Array:
	if _output.size() != rows * output_size:
		_output.resize(rows * output_size)
	return _output
