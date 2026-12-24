extends RefCounted
## The built-in memory kernels: lstm and gru. Twins of the C# LstmKernel and GruKernel: the same gate order and
## state layout, so a state row moves between runtimes unchanged.

const RLMathKernels := preload("res://addons/godot_rl/runtime/inference/kernels/math_kernels.gd")


## Gate pre-activations of one row.
class RLGates:
	extends RefCounted


	## y = x[from, from + size) · W, W [size, y.size()] row-major.
	static func product(x: PackedFloat64Array, from: int, size: int, w: PackedFloat32Array, y: PackedFloat64Array) -> void:
		var width := y.size()
		for j in width:
			y[j] = 0.0
		var row := 0
		for k in size:
			var v := x[from + k]
			for j in width:
				y[j] += v * w[row + j]
			row += width


## Long short-term memory: gates x·W_input + h·W_state + b in the order i, f, g, o; state h then c (2·units).
class RLLstmKernel:
	extends RLRecurrentKernel

	const W_INPUT := &"w_input"
	const W_STATE := &"w_state"
	const BIAS := &"bias"

	var _inputs := 0
	var _units := 0
	var _w_input := PackedFloat32Array()
	var _w_state := PackedFloat32Array()
	var _bias := PackedFloat32Array()
	var _gates := PackedFloat64Array()
	var _from_state := PackedFloat64Array()
	var _next := PackedFloat64Array()


	func id() -> StringName:
		return &"lstm"


	func setup(context: RLKernelSetup) -> void:
		if not context.require_inputs(1):
			return
		if context.input_shapes[0].size() != 1:
			context.fail("Takes a flat input, got %s." % context.input_shapes[0])
			return
		_inputs = context.input_sizes[0]
		_units = context.whole("units")
		if _units <= 0:
			context.fail("units must be positive.")
			return
		output_size = _units
		_w_input = context.weights_of_size(W_INPUT, _inputs * 4 * _units)
		_w_state = context.weights_of_size(W_STATE, _units * 4 * _units)
		_bias = context.weights_of_size(BIAS, 4 * _units)
		_gates.resize(4 * _units)
		_from_state.resize(4 * _units)


	func state_size() -> int:
		return 2 * _units


	func reset_state() -> PackedFloat64Array:
		var state := PackedFloat64Array()
		state.resize(2 * _units)
		return state


	func run_step(inputs: Array[PackedFloat64Array], state: PackedFloat64Array, rows: int) -> PackedFloat64Array:
		var x := inputs[0]
		var y := output_rows(rows)
		var u := _units
		if _next.size() != rows * 2 * u:
			_next.resize(rows * 2 * u)
		for r in rows:
			var s0 := r * 2 * u
			RLGates.product(x, r * _inputs, _inputs, _w_input, _gates)
			RLGates.product(state, s0, u, _w_state, _from_state)
			for j in 4 * u:
				_gates[j] += _from_state[j] + _bias[j]
			for j in u:
				var i := RLMathKernels.RLMapFunction.sigmoid(_gates[j])
				var f := RLMathKernels.RLMapFunction.sigmoid(_gates[u + j])
				var g := tanh(_gates[2 * u + j])
				var o := RLMathKernels.RLMapFunction.sigmoid(_gates[3 * u + j])
				var cell := f * state[s0 + u + j] + i * g
				var h := o * tanh(cell)
				_next[s0 + u + j] = cell
				_next[s0 + j] = h
				y[r * u + j] = h
		return y


	func next_state() -> PackedFloat64Array:
		return _next


## A gated recurrent unit (PyTorch's form): input gates x·W_input + b_input and state gates h·W_state + b_state,
## each r, z, n; h' = n + z·(h − n) with n = tanh(x_n + r·h_n). State and output: h (units).
class RLGruKernel:
	extends RLRecurrentKernel

	const W_INPUT := &"w_input"
	const W_STATE := &"w_state"
	const BIAS_INPUT := &"bias_input"
	const BIAS_STATE := &"bias_state"

	var _inputs := 0
	var _units := 0
	var _w_input := PackedFloat32Array()
	var _w_state := PackedFloat32Array()
	var _bias_input := PackedFloat32Array()
	var _bias_state := PackedFloat32Array()
	var _from_input := PackedFloat64Array()
	var _from_state := PackedFloat64Array()
	var _next := PackedFloat64Array()


	func id() -> StringName:
		return &"gru"


	func setup(context: RLKernelSetup) -> void:
		if not context.require_inputs(1):
			return
		if context.input_shapes[0].size() != 1:
			context.fail("Takes a flat input, got %s." % context.input_shapes[0])
			return
		_inputs = context.input_sizes[0]
		_units = context.whole("units")
		if _units <= 0:
			context.fail("units must be positive.")
			return
		output_size = _units
		_w_input = context.weights_of_size(W_INPUT, _inputs * 3 * _units)
		_w_state = context.weights_of_size(W_STATE, _units * 3 * _units)
		_bias_input = context.weights_of_size(BIAS_INPUT, 3 * _units)
		_bias_state = context.weights_of_size(BIAS_STATE, 3 * _units)
		_from_input.resize(3 * _units)
		_from_state.resize(3 * _units)


	func state_size() -> int:
		return _units


	func reset_state() -> PackedFloat64Array:
		var state := PackedFloat64Array()
		state.resize(_units)
		return state


	func run_step(inputs: Array[PackedFloat64Array], state: PackedFloat64Array, rows: int) -> PackedFloat64Array:
		var x := inputs[0]
		var y := output_rows(rows)
		var u := _units
		if _next.size() != rows * u:
			_next.resize(rows * u)
		for r in rows:
			var s0 := r * u
			RLGates.product(x, r * _inputs, _inputs, _w_input, _from_input)
			RLGates.product(state, s0, u, _w_state, _from_state)
			for j in 3 * u:
				_from_input[j] += _bias_input[j]
				_from_state[j] += _bias_state[j]
			for j in u:
				var reset := RLMathKernels.RLMapFunction.sigmoid(_from_input[j] + _from_state[j])
				var z := RLMathKernels.RLMapFunction.sigmoid(_from_input[u + j] + _from_state[u + j])
				var n := tanh(_from_input[2 * u + j] + reset * _from_state[2 * u + j])
				var h := n + z * (state[s0 + j] - n)
				_next[s0 + j] = h
				y[s0 + j] = h
		return y


	func next_state() -> PackedFloat64Array:
		return _next
