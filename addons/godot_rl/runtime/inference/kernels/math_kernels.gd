extends RefCounted
## The built-in layer kernels: linear, map, binary, constant, concat (input nodes need none). Op ids match RLCatalog.KERNELS.
## Preloaded by layer_kernels.gd. Map and binary functions are op ids of the C# op table; the BY_ID tables hold
## exactly RLCatalog.MAP_FUNCTIONS and RLCatalog.BINARY_FUNCTIONS (a GDScript test keeps them equal).


## The elementwise functions a map node or a linear activation names, by op id.
class RLMapFunction:
	enum RLKind { IDENTITY, RELU, TANH, SIGMOID, GELU, SILU, EXP, LOG, SQRT, SQUARE, ABS, AFFINE, POW, CLAMP }

	const BY_ID := {
		&"identity": RLKind.IDENTITY, &"relu": RLKind.RELU, &"tanh": RLKind.TANH, &"sigmoid": RLKind.SIGMOID,
		&"gelu": RLKind.GELU, &"silu": RLKind.SILU, &"exp": RLKind.EXP, &"log": RLKind.LOG, &"sqrt": RLKind.SQRT,
		&"square": RLKind.SQUARE, &"abs": RLKind.ABS, &"affine": RLKind.AFFINE, &"pow": RLKind.POW, &"clamp": RLKind.CLAMP,
	}
	const GELU_C := 0.7978845608
	const GELU_K := 0.044715


	## y[from, to) = f(x[from, to)); x and y may be the same array. Each function reads only its own
	## arguments: clamp low and high, affine scale and shift, pow exponent.
	static func apply(kind: RLKind, x: PackedFloat64Array, y: PackedFloat64Array, from: int, to: int,
			low := -INF, high := INF, scale := 1.0, shift := 0.0, exponent := 1.0) -> void:
		match kind:
			RLKind.IDENTITY:
				for i in range(from, to):
					y[i] = x[i]
			RLKind.RELU:
				for i in range(from, to):
					y[i] = maxf(x[i], 0.0)
			RLKind.TANH:
				for i in range(from, to):
					y[i] = tanh(x[i])
			RLKind.SIGMOID:
				for i in range(from, to):
					y[i] = sigmoid(x[i])
			RLKind.GELU:
				for i in range(from, to):
					var v := x[i]
					y[i] = 0.5 * v * (1.0 + tanh(GELU_C * (v + GELU_K * v * v * v)))
			RLKind.SILU:
				for i in range(from, to):
					y[i] = x[i] * sigmoid(x[i])
			RLKind.EXP:
				for i in range(from, to):
					y[i] = exp(x[i])
			RLKind.LOG:
				for i in range(from, to):
					y[i] = log(x[i])
			RLKind.SQRT:
				for i in range(from, to):
					y[i] = sqrt(x[i])
			RLKind.SQUARE:
				for i in range(from, to):
					y[i] = x[i] * x[i]
			RLKind.ABS:
				for i in range(from, to):
					y[i] = absf(x[i])
			RLKind.AFFINE:
				for i in range(from, to):
					y[i] = x[i] * scale + shift
			RLKind.POW:
				for i in range(from, to):
					y[i] = pow(x[i], exponent)
			RLKind.CLAMP:
				for i in range(from, to):
					y[i] = clampf(x[i], low, high)


	## The logistic function, without overflow for large negative values.
	static func sigmoid(v: float) -> float:
		if v >= 0.0:
			return 1.0 / (1.0 + exp(-v))
		var e := exp(v)
		return e / (1.0 + e)


	## The function a node names under `key`, or fails the setup.
	static func of(context: RLKernelSetup, key: String, fallback: StringName) -> RLKind:
		var name := context.text(key, fallback)
		if not BY_ID.has(name):
			context.fail("The function '%s' has no GDScript kernel (known: %s)." % [name, ", ".join(BY_ID.keys())])
			return RLKind.IDENTITY
		return BY_ID[name]


## y = act(x·W + b), W [in, out] row-major.
class RLLinearKernel:
	extends RLLayerKernel

	const WEIGHT := &"weight"
	const BIAS := &"bias"

	var _inputs := 0
	var _weight := PackedFloat32Array()
	var _bias := PackedFloat32Array()
	var _activation: RLMapFunction.RLKind = RLMapFunction.RLKind.IDENTITY


	func id() -> StringName:
		return &"linear"


	func setup(context: RLKernelSetup) -> void:
		if not context.require_inputs(1):
			return
		_inputs = context.input_sizes[0]
		output_size = context.whole("units")
		_activation = RLMapFunction.of(context, "activation", &"identity")
		_weight = context.weights_of_size(WEIGHT, _inputs * output_size)
		if context.has_weights(BIAS) or context.node.get("bias", true):
			_bias = context.weights_of_size(BIAS, output_size)


	func run(inputs: Array[PackedFloat64Array], rows: int) -> PackedFloat64Array:
		var x := inputs[0]
		var y := output_rows(rows)
		var units := output_size
		var has_bias := not _bias.is_empty()
		for r in rows:
			var y_row := r * units
			var x_row := r * _inputs
			for o in units:
				y[y_row + o] = _bias[o] if has_bias else 0.0
			for i in _inputs:
				var xi := x[x_row + i]
				var w_row := i * units
				for o in units:
					y[y_row + o] += xi * _weight[w_row + o]
		RLMapFunction.apply(_activation, y, y, 0, rows * units)
		return y


## An elementwise function: an activation, clamp to [low, high], x · scale + shift (affine) or x ^ exponent (pow).
class RLMapKernel:
	extends RLLayerKernel

	var _function: RLMapFunction.RLKind = RLMapFunction.RLKind.IDENTITY
	var _low := -INF
	var _high := INF
	var _scale := 1.0
	var _shift := 0.0
	var _exponent := 1.0


	func id() -> StringName:
		return &"map"


	func setup(context: RLKernelSetup) -> void:
		if not context.require_inputs(1):
			return
		output_size = context.input_sizes[0]
		output_shape = context.input_shapes[0]
		_function = RLMapFunction.of(context, "fn", &"identity")
		_low = context.number("low", -INF)
		_high = context.number("high", INF)
		_scale = context.number("scale", 1.0)
		_shift = context.number("shift", 0.0)
		_exponent = context.number("exponent", 1.0)


	func run(inputs: Array[PackedFloat64Array], rows: int) -> PackedFloat64Array:
		var y := output_rows(rows)
		RLMapFunction.apply(_function, inputs[0], y, 0, rows * output_size, _low, _high, _scale, _shift, _exponent)
		return y


## Two inputs element by element; an input of width 1 is repeated across the other's width.
class RLBinaryKernel:
	extends RLLayerKernel

	enum RLFunction { ADD, SUB, MUL, DIV, MINIMUM, MAXIMUM }

	const BY_ID := {
		&"add": RLFunction.ADD, &"sub": RLFunction.SUB, &"mul": RLFunction.MUL, &"div": RLFunction.DIV,
		&"minimum": RLFunction.MINIMUM, &"maximum": RLFunction.MAXIMUM,
	}

	var _function: RLFunction = RLFunction.ADD
	var _a_width := 0
	var _b_width := 0


	func id() -> StringName:
		return &"binary"


	func setup(context: RLKernelSetup) -> void:
		if not context.require_inputs(2):
			return
		var name := context.text("fn", &"add")
		if not BY_ID.has(name):
			context.fail("The function '%s' has no GDScript kernel (known: %s)." % [name, ", ".join(BY_ID.keys())])
			return
		_function = BY_ID[name]
		_a_width = context.input_sizes[0]
		_b_width = context.input_sizes[1]
		if _a_width != _b_width and _a_width != 1 and _b_width != 1:
			context.fail("Inputs of %d and %d values do not broadcast." % [_a_width, _b_width])
			return
		output_size = maxi(_a_width, _b_width)
		output_shape = context.input_shapes[0] if _a_width == output_size else context.input_shapes[1]


	func run(inputs: Array[PackedFloat64Array], rows: int) -> PackedFloat64Array:
		var a := inputs[0]
		var b := inputs[1]
		var y := output_rows(rows)
		var width := output_size
		var a_step := 1 if _a_width == width else 0
		var b_step := 1 if _b_width == width else 0
		for r in rows:
			var ai := r * _a_width
			var bi := r * _b_width
			var yi := r * width
			for k in width:
				y[yi + k] = _combine(a[ai + k * a_step], b[bi + k * b_step])
		return y


	func _combine(a: float, b: float) -> float:
		match _function:
			RLFunction.ADD:
				return a + b
			RLFunction.SUB:
				return a - b
			RLFunction.MUL:
				return a * b
			RLFunction.DIV:
				return a / b
			RLFunction.MINIMUM:
				return minf(a, b)
			_:
				return maxf(a, b)


## A stored row (normalizer statistics, a learned log std), repeated for every row.
class RLConstantKernel:
	extends RLLayerKernel

	const VALUE := &"value"

	var _value := PackedFloat32Array()
	var _filled_rows := -1


	func id() -> StringName:
		return &"constant"


	func setup(context: RLKernelSetup) -> void:
		if not context.require_inputs(0):
			return
		output_size = context.whole("size")
		_value = context.weights_of_size(VALUE, output_size)


	func run(_inputs: Array[PackedFloat64Array], rows: int) -> PackedFloat64Array:
		var y := output_rows(rows)
		if _filled_rows != rows:
			_filled_rows = rows
			for r in rows:
				for k in output_size:
					y[r * output_size + k] = _value[k]
		return y


## Joins its inputs along the last axis.
class RLConcatKernel:
	extends RLLayerKernel

	var _widths := PackedInt32Array()


	func id() -> StringName:
		return &"concat"


	func setup(context: RLKernelSetup) -> void:
		if context.input_sizes.is_empty():
			context.fail("Concat needs at least one input.")
			return
		_widths = context.input_sizes
		output_size = 0
		for width in _widths:
			output_size += width


	func run(inputs: Array[PackedFloat64Array], rows: int) -> PackedFloat64Array:
		var y := output_rows(rows)
		var start := 0
		for j in _widths.size():
			var x := inputs[j]
			var width := _widths[j]
			for r in rows:
				var yi := r * output_size + start
				var xi := r * width
				for k in width:
					y[yi + k] = x[xi + k]
			start += width
		return y
