extends RefCounted
## The built-in grid kernels: conv2d, conv1d, max_pool2d, flatten. Grids are channels last, one row per sample:
## [height, width, channels] (a conv1d sequence [length, channels] is a grid of height 1). Twins of the C# ConvKernels.

const RLMathKernels := preload("res://addons/godot_rl/runtime/inference/kernels/math_kernels.gd")


## Where each window of a convolution or pool reads: TensorFlow's valid and same padding.
class RLGeometry:
	extends RefCounted

	var in_h := 0
	var in_w := 0
	var channels := 0
	var kernel_h := 0
	var kernel_w := 0
	var stride_h := 0
	var stride_w := 0
	var out_h := 0
	var out_w := 0
	var pad_top := 0
	var pad_left := 0


	## Null after failing the setup when a size is not positive or the window does not fit the input.
	static func make(context: RLKernelSetup, grid: Vector3i, kernel: Vector2i, stride: Vector2i, padding: StringName) -> RLGeometry:
		if grid.x <= 0 or grid.y <= 0 or grid.z <= 0 or kernel.x <= 0 or kernel.y <= 0 or stride.x <= 0 or stride.y <= 0:
			context.fail("The input %s, window %s and stride %s must be positive." % [grid, kernel, stride])
			return null
		if padding != &"valid" and padding != &"same":
			context.fail("The padding '%s' is not valid or same." % padding)
			return null
		if padding == &"valid" and (kernel.x > grid.x or kernel.y > grid.y):
			context.fail("The window %d×%d is larger than the input %d×%d." % [kernel.x, kernel.y, grid.x, grid.y])
			return null
		var g := RLGeometry.new()
		g.in_h = grid.x
		g.in_w = grid.y
		g.channels = grid.z
		g.kernel_h = kernel.x
		g.kernel_w = kernel.y
		g.stride_h = stride.x
		g.stride_w = stride.y
		g.out_h = _output_length(g.in_h, g.kernel_h, g.stride_h, padding)
		g.out_w = _output_length(g.in_w, g.kernel_w, g.stride_w, padding)
		g.pad_top = _pad_before(g.in_h, g.kernel_h, g.stride_h, g.out_h, padding)
		g.pad_left = _pad_before(g.in_w, g.kernel_w, g.stride_w, g.out_w, padding)
		return g


	static func _output_length(input: int, kernel: int, stride: int, padding: StringName) -> int:
		if padding == &"same":
			@warning_ignore("integer_division")
			return (input + stride - 1) / stride
		@warning_ignore("integer_division")
		return (input - kernel) / stride + 1


	static func _pad_before(input: int, kernel: int, stride: int, output: int, padding: StringName) -> int:
		if padding != &"same":
			return 0
		@warning_ignore("integer_division")
		return maxi((output - 1) * stride + kernel - input, 0) / 2


	func input_size() -> int:
		return in_h * in_w * channels


## A convolution's weights and loop, shared by conv2d and conv1d: each output cell sums every window cell inside
## the input (padding adds nothing), each channel times its row of filter weights ([kh, kw, C, F]), then the bias.
class RLConvolution:
	extends RefCounted

	const WEIGHT := &"weight"
	const BIAS := &"bias"

	var geometry: RLGeometry
	var filters := 0
	var _weight := PackedFloat32Array()
	var _bias := PackedFloat32Array()
	var _activation: RLMathKernels.RLMapFunction.RLKind = RLMathKernels.RLMapFunction.RLKind.IDENTITY


	## Null after failing the setup.
	static func make(context: RLKernelSetup, grid: Vector3i, kernel: Vector2i, stride: Vector2i) -> RLConvolution:
		var conv := RLConvolution.new()
		conv.filters = context.whole("filters")
		if conv.filters <= 0:
			context.fail("filters must be positive.")
			return null
		conv.geometry = RLGeometry.make(context, grid, kernel, stride, context.text("padding", "valid"))
		if conv.geometry == null:
			return null
		conv._activation = RLMathKernels.RLMapFunction.of(context, "activation", &"identity")
		var g := conv.geometry
		conv._weight = context.weights_of_size(WEIGHT, g.kernel_h * g.kernel_w * g.channels * conv.filters)
		if context.has_weights(BIAS) or context.node.get("bias", true):
			conv._bias = context.weights_of_size(BIAS, conv.filters)
		return conv


	func output_size() -> int:
		return geometry.out_h * geometry.out_w * filters


	func run(x: PackedFloat64Array, y: PackedFloat64Array, rows: int) -> void:
		var g := geometry
		var f := filters
		var c := g.channels
		var in_size := g.input_size()
		var has_bias := not _bias.is_empty()
		var o := 0
		for r in rows:
			var x0 := r * in_size
			for oy in g.out_h:
				var iy0 := oy * g.stride_h - g.pad_top
				for ox in g.out_w:
					var ix0 := ox * g.stride_w - g.pad_left
					for fi in f:
						y[o + fi] = 0.0
					for ky in g.kernel_h:
						var iy := iy0 + ky
						if iy < 0 or iy >= g.in_h:
							continue
						for kx in g.kernel_w:
							var ix := ix0 + kx
							if ix < 0 or ix >= g.in_w:
								continue
							var xb := x0 + (iy * g.in_w + ix) * c
							var wb := (ky * g.kernel_w + kx) * c * f
							for ci in c:
								var xv := x[xb + ci]
								for fi in f:
									y[o + fi] += xv * _weight[wb + fi]
								wb += f
					if has_bias:
						for fi in f:
							y[o + fi] += _bias[fi]
					o += f
		RLMathKernels.RLMapFunction.apply(_activation, y, y, 0, rows * output_size())


## y = act(conv(x, W) + b) over a [height, width, channels] grid -> [out_h, out_w, filters].
class RLConv2DKernel:
	extends RLLayerKernel

	var _conv: RLConvolution


	func id() -> StringName:
		return &"conv2d"


	func setup(context: RLKernelSetup) -> void:
		if not context.require_inputs(1):
			return
		var x := context.input_shapes[0]
		if x.size() != 3:
			context.fail("Takes a [height, width, channels] input, got %s." % x)
			return
		var kernel := Vector2i(context.whole("kernel_height"), context.whole("kernel_width"))
		var stride := Vector2i(context.whole("stride_height", 1), context.whole("stride_width", 1))
		_conv = RLConvolution.make(context, Vector3i(x[0], x[1], x[2]), kernel, stride)
		if _conv == null:
			return
		output_size = _conv.output_size()
		output_shape = PackedInt32Array([_conv.geometry.out_h, _conv.geometry.out_w, _conv.filters])


	func run(inputs: Array[PackedFloat64Array], rows: int) -> PackedFloat64Array:
		var y := output_rows(rows)
		_conv.run(inputs[0], y, rows)
		return y


## y = act(conv(x, W) + b) along a [length, channels] sequence -> [out_length, filters]; W [kernel, C, F].
class RLConv1DKernel:
	extends RLLayerKernel

	var _conv: RLConvolution


	func id() -> StringName:
		return &"conv1d"


	func setup(context: RLKernelSetup) -> void:
		if not context.require_inputs(1):
			return
		var x := context.input_shapes[0]
		if x.size() != 2:
			context.fail("Takes a [length, channels] input, got %s." % x)
			return
		_conv = RLConvolution.make(context, Vector3i(1, x[0], x[1]), Vector2i(1, context.whole("kernel")), Vector2i(1, context.whole("stride", 1)))
		if _conv == null:
			return
		output_size = _conv.output_size()
		output_shape = PackedInt32Array([_conv.geometry.out_w, _conv.filters])


	func run(inputs: Array[PackedFloat64Array], rows: int) -> PackedFloat64Array:
		var y := output_rows(rows)
		_conv.run(inputs[0], y, rows)
		return y


## The maximum of each window per channel (valid padding; a stride of 0 is the window's size).
class RLMaxPool2DKernel:
	extends RLLayerKernel

	var _geometry: RLGeometry


	func id() -> StringName:
		return &"max_pool2d"


	func setup(context: RLKernelSetup) -> void:
		if not context.require_inputs(1):
			return
		var x := context.input_shapes[0]
		if x.size() != 3:
			context.fail("Takes a [height, width, channels] input, got %s." % x)
			return
		var pool := Vector2i(context.whole("pool_height"), context.whole("pool_width"))
		var stride := Vector2i(context.whole("stride_height", 0), context.whole("stride_width", 0))
		if stride.x == 0:
			stride.x = pool.x
		if stride.y == 0:
			stride.y = pool.y
		_geometry = RLGeometry.make(context, Vector3i(x[0], x[1], x[2]), pool, stride, &"valid")
		if _geometry == null:
			return
		output_size = _geometry.out_h * _geometry.out_w * _geometry.channels
		output_shape = PackedInt32Array([_geometry.out_h, _geometry.out_w, _geometry.channels])


	func run(inputs: Array[PackedFloat64Array], rows: int) -> PackedFloat64Array:
		var x := inputs[0]
		var y := output_rows(rows)
		var g := _geometry
		var c := g.channels
		var in_size := g.input_size()
		var o := 0
		for r in rows:
			var x0 := r * in_size
			for oy in g.out_h:
				for ox in g.out_w:
					for ci in c:
						var best := x[x0 + ((oy * g.stride_h) * g.in_w + ox * g.stride_w) * c + ci]
						for ky in g.kernel_h:
							var row := x0 + ((oy * g.stride_h + ky) * g.in_w + ox * g.stride_w) * c + ci
							for kx in g.kernel_w:
								var v := x[row + kx * c]
								if v > best:
									best = v
						y[o + ci] = best
					o += c
		return y


## Any input as one flat row of its values.
class RLFlattenKernel:
	extends RLLayerKernel


	func id() -> StringName:
		return &"flatten"


	func setup(context: RLKernelSetup) -> void:
		if not context.require_inputs(1):
			return
		output_size = context.input_sizes[0]


	func run(inputs: Array[PackedFloat64Array], rows: int) -> PackedFloat64Array:
		var y := output_rows(rows)
		var x := inputs[0]
		for i in rows * output_size:
			y[i] = x[i]
		return y
