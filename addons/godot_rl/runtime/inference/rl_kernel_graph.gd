# docs: internal
class_name RLKernelGraph
extends RefCounted
## The model's graph as GDScript kernels in node order. Twin of GodotRL.Inference.KernelGraph.
## Every array a run touches is made at build time or when the row count changes, so a run allocates
## nothing.

const LayerKernels := preload("res://addons/godot_rl/runtime/inference/layer_kernels.gd")

## The same code as GodotRL.Inference's KernelContext.NoKernel.
const NO_KERNEL := &"inference.no_kernel"
const OBSERVATION_SOURCE := &"observation"
const POLICY_OUTPUT := &"policy"

var input_size := 0
## Floats of one row's state: the memory kernels' state sizes in node order; 0 without memory.
var state_size := 0
## Floats of one row of the policy output.
var output_size := 0

var _inputs: Array[RLGraphInput] = []
var _steps: Array[RLStep] = []
## Graph inputs first, then one value per node: the arrays the steps read and write.
var _values: Array[PackedFloat64Array] = []
var _output_value := 0
var _next_state := PackedFloat64Array()


## Diagnostics name a node whose op has no GDScript kernel (inference.no_kernel).
static func build(model: RLModel, diagnostics: Array[RLDiagnostic] = []) -> RLKernelGraph:
	var graph := RLKernelGraph.new()
	return graph if graph._build(model, diagnostics) else null


## observations [rows * input_size] -> the policy head's parameter rows. With memory, reads `state`
## [rows * state_size] and leaves the next state in next_state(). The returned array is the graph's
## own and is overwritten by the next run.
func run(observations: PackedFloat32Array, rows: int, state := PackedFloat64Array()) -> PackedFloat64Array:
	if observations.size() != rows * input_size:
		RLLog.error("RLKernelGraph.run: expected %d observation values (%d rows of %d), got %d."
				% [rows * input_size, rows, input_size, observations.size()])
		return PackedFloat64Array()
	if state_size > 0 and state.size() != rows * state_size:
		RLLog.error("RLKernelGraph.run: expected %d state values (%d rows of %d), got %d."
				% [rows * state_size, rows, state_size, state.size()])
		return PackedFloat64Array()
	for input in _inputs:
		input.gather(observations, rows, input_size)
	if state_size > 0 and _next_state.size() != rows * state_size:
		_next_state.resize(rows * state_size)
	for step in _steps:
		_values[step.value] = step.run(_values, rows, state, _next_state, state_size)
	return _values[_output_value]


## The state the last run() produced; empty without memory. The graph's own array.
func next_state() -> PackedFloat64Array:
	return _next_state


## Fresh state rows (episode start).
func reset_state(rows: int) -> PackedFloat64Array:
	var state := PackedFloat64Array()
	state.resize(rows * state_size)
	for step in _steps:
		if step.kernel is RLRecurrentKernel:
			var fresh: PackedFloat64Array = (step.kernel as RLRecurrentKernel).reset_state()
			for r in rows:
				for k in fresh.size():
					state[r * state_size + step.state_offset + k] = fresh[k]
	return state


func _build(model: RLModel, diagnostics: Array[RLDiagnostic]) -> bool:
	var header := model.header
	input_size = header.observation_size
	var value_of := {}
	var widths := PackedInt32Array()
	var shapes: Array[PackedInt32Array] = []
	if not _build_inputs(header, value_of, widths, shapes, diagnostics):
		return false
	var nodes: Array = header.graph.get("nodes", [])
	for node: Dictionary in nodes:
		var step := _build_step(model, node, value_of, widths, shapes, diagnostics)
		if step == null:
			return false
		step.value = _values.size()
		value_of[StringName(node["id"])] = step.value
		_values.append(PackedFloat64Array())
		widths.append(step.kernel.output_size)
		var shape := step.kernel.output_shape
		shapes.append(shape if not shape.is_empty() else PackedInt32Array([step.kernel.output_size]))
		_steps.append(step)
	return _find_output(header, value_of, widths, diagnostics)


func _build_inputs(header: RLModelHeader, value_of: Dictionary, widths: PackedInt32Array,
		shapes: Array[PackedInt32Array], diagnostics: Array[RLDiagnostic]) -> bool:
	var offsets := header.observation_offsets()
	for data: Dictionary in header.graph.get("inputs", []):
		var id := StringName(data.get("id", ""))
		var path := "graph.inputs.%s" % id
		if StringName(data.get("source", "")) != OBSERVATION_SOURCE:
			return _fail(diagnostics, RLModel.BAD_HEADER, path, "The input source '%s' is not supported." % data.get("source"))
		var name := StringName(data.get("name", ""))
		if not offsets.has(name):
			return _fail(diagnostics, RLModel.BAD_HEADER, path, "No observation input is named '%s'." % name)
		var width := 1
		var shape := PackedInt32Array()
		for d: Variant in data.get("shape", []):
			shape.append(RLModelHeader.int_of(d))
			width *= shape[-1]
		var input := RLGraphInput.new()
		input.offset = offsets[name]
		input.width = width
		input.value = _values.size()
		input.values = _values
		value_of[id] = input.value
		_values.append(PackedFloat64Array())
		widths.append(width)
		shapes.append(shape)
		_inputs.append(input)
	return true


func _build_step(model: RLModel, node: Dictionary, value_of: Dictionary, widths: PackedInt32Array,
		shapes: Array[PackedInt32Array], diagnostics: Array[RLDiagnostic]) -> RLStep:
	var path := "graph.nodes.%s" % node["id"]
	var op := StringName(node["op"])
	var kernel := LayerKernels.create(op)
	if kernel == null:
		_fail(diagnostics, NO_KERNEL, path, "The op '%s' has no GDScript kernel (known: %s)."
				% [op, ", ".join(LayerKernels.ids())])
		return null
	var step := RLStep.new()
	step.kernel = kernel
	var setup := RLKernelSetup.new()
	setup.node = node
	setup.model = model
	setup.diagnostics = diagnostics
	for source: Variant in node.get("inputs", []):
		var source_id := StringName(source)
		if not value_of.has(source_id):
			_fail(diagnostics, RLModel.BAD_HEADER, path, "The input '%s' is not an earlier node or graph input." % source_id)
			return null
		step.sources.append(value_of[source_id])
		step.arguments.append(PackedFloat64Array())
		setup.input_sizes.append(widths[value_of[source_id]])
		setup.input_shapes.append(shapes[value_of[source_id]])
	kernel.setup(setup)
	if setup.failed:
		return null
	if kernel.state_size() > 0:
		step.state_offset = state_size
		step.state_rows = PackedFloat64Array()
		state_size += kernel.state_size()
	return step


func _find_output(header: RLModelHeader, value_of: Dictionary, widths: PackedInt32Array,
		diagnostics: Array[RLDiagnostic]) -> bool:
	for output: Dictionary in header.graph.get("outputs", []):
		if StringName(output.get("head", "")) != POLICY_OUTPUT:
			continue
		var node := StringName(output.get("node", ""))
		if not value_of.has(node):
			return _fail(diagnostics, RLModel.BAD_HEADER, "graph.outputs.policy", "No node is named '%s'." % node)
		_output_value = value_of[node]
		output_size = widths[_output_value]
		return true
	return _fail(diagnostics, RLModel.BAD_HEADER, "graph.outputs", "The graph has no 'policy' output.")


static func _fail(diagnostics: Array[RLDiagnostic], code: StringName, path: String, message: String) -> bool:
	diagnostics.append(RLDiagnostic.make(RLDiagnostic.RLSeverity.ERROR, code, path, message))
	return false


## One graph input: a slice of each observation row, widened to double.
class RLGraphInput:
	extends RefCounted

	var offset := 0
	var width := 0
	var value := 0
	var values: Array[PackedFloat64Array]


	func gather(observations: PackedFloat32Array, rows: int, row_size: int) -> void:
		var y := values[value]
		if y.size() != rows * width:
			y.resize(rows * width)
		for r in rows:
			var from := r * row_size + offset
			var to := r * width
			for k in width:
				y[to + k] = observations[from + k]


## One node: its kernel, the values it reads, the argument list handed to the kernel.
class RLStep:
	extends RefCounted

	var kernel: RLLayerKernel
	var value := 0
	var sources := PackedInt32Array()
	var arguments: Array[PackedFloat64Array] = []
	var state_offset := 0
	## This kernel's slice of every state row, gathered before and scattered after its run.
	var state_rows := PackedFloat64Array()


	func run(values: Array[PackedFloat64Array], rows: int, state: PackedFloat64Array,
			next_state: PackedFloat64Array, state_size: int) -> PackedFloat64Array:
		for j in sources.size():
			arguments[j] = values[sources[j]]
		if not kernel is RLRecurrentKernel:
			return kernel.run(arguments, rows)
		var recurrent := kernel as RLRecurrentKernel
		var size := recurrent.state_size()
		if state_rows.size() != rows * size:
			state_rows.resize(rows * size)
		for r in rows:
			for k in size:
				state_rows[r * size + k] = state[r * state_size + state_offset + k]
		var output := recurrent.run_step(arguments, state_rows, rows)
		var produced := recurrent.next_state()
		for r in rows:
			for k in size:
				next_state[r * state_size + state_offset + k] = produced[r * size + k]
		return output
