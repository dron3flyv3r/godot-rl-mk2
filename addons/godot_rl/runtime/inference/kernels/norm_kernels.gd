extends RefCounted
## The built-in normalization kernel: layer_norm. Twin of the C# LayerNormKernel.


## Each group of last-axis values to mean 0 and variance 1, times gamma, plus beta.
class RLLayerNormKernel:
	extends RLLayerKernel

	const GAMMA := &"gamma"
	const BETA := &"beta"

	var _width := 0
	var _epsilon := 1e-5
	var _gamma := PackedFloat32Array()
	var _beta := PackedFloat32Array()


	func id() -> StringName:
		return &"layer_norm"


	func setup(context: RLKernelSetup) -> void:
		if not context.require_inputs(1):
			return
		var x := context.input_shapes[0]
		output_size = context.input_sizes[0]
		output_shape = x
		_width = x[x.size() - 1]
		_epsilon = context.number("epsilon", 1e-5)
		_gamma = context.weights_of_size(GAMMA, _width)
		_beta = context.weights_of_size(BETA, _width)


	func run(inputs: Array[PackedFloat64Array], rows: int) -> PackedFloat64Array:
		var x := inputs[0]
		var y := output_rows(rows)
		var width := _width
		var start := 0
		while start < rows * output_size:
			var mean := 0.0
			for i in width:
				mean += x[start + i]
			mean /= width
			var variance := 0.0
			for i in width:
				var d := x[start + i] - mean
				variance += d * d
			variance /= width
			var inverse := 1.0 / sqrt(variance + _epsilon)
			for i in width:
				y[start + i] = (x[start + i] - mean) * inverse * _gamma[i] + _beta[i]
			start += width
		return y
