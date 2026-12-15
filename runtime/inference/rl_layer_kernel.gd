@abstract
class_name RLLayerKernel
extends RefCounted
## The GDScript inference kernel of one graph node (same op id as the C# layer). Computes in double
## precision (GDScript floats), so it agrees with C# to 1e-5.

var output_size := 0


## Called once with the node's settings and weights.
@abstract func setup(context: RLKernelSetup) -> void


## inputs: one PackedFloat64Array per input node, [rows * size]; returns [rows * output_size].
@abstract func run(inputs: Array[PackedFloat64Array], rows: int) -> PackedFloat64Array
