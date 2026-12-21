@tool
class_name RLTensor
extends RefCounted
## A value in a network while it is traced: the node that makes it, never numbers. Each method records one node,
## named after the op in the module whose code runs (torso.block.add_0).
##
##     func forward(x: RLTensor) -> RLTensor:
##         return x.add(b.forward(a.forward(x).relu())).relu()
##
## The methods are the elementwise and binary ops of the op catalog (RLOp), named as torch names them: x.abs(),
## x.clamp(0.0, 1.0), x.maximum(y). A GDScript number function cannot take a traced value (abs(x), clamp(x, 0, 1),
## max(x, y) stop the script: network.script_error); call the method instead.
##
## A traced value has no number in it, so branch on the network's settings, never on a value: comparing one with a number
## or converting it (x > 0, float(x)) is network.data_branch. GDScript cannot report a value used as a bare
## condition (if x:, x and y, x in [...]), which always comes out the same; do not write it. An error in a statement
## written over several lines is reported at its first line (GDScript gives no other).

const Recorder := preload("res://addons/godot_rl/runtime/network/trace/trace_recorder.gd")

## The id of the graph input or node that makes this value.
@warning_ignore("unused_private_class_variable")
var _node := ""
var _recorder: Recorder


func add(other: RLTensor) -> RLTensor:
	return binary(RLOp.ADD, other)


func sub(other: RLTensor) -> RLTensor:
	return binary(RLOp.SUB, other)


func mul(other: RLTensor) -> RLTensor:
	return binary(RLOp.MUL, other)


func div(other: RLTensor) -> RLTensor:
	return binary(RLOp.DIV, other)


## The smaller of this value and `other`, value by value.
func minimum(other: RLTensor) -> RLTensor:
	return binary(RLOp.MINIMUM, other)


## The larger of this value and `other`, value by value.
func maximum(other: RLTensor) -> RLTensor:
	return binary(RLOp.MAXIMUM, other)


func identity() -> RLTensor:
	return map(RLOp.IDENTITY)


func relu() -> RLTensor:
	return map(RLOp.RELU)


func tanh() -> RLTensor:
	return map(RLOp.TANH)


func sigmoid() -> RLTensor:
	return map(RLOp.SIGMOID)


func gelu() -> RLTensor:
	return map(RLOp.GELU)


func silu() -> RLTensor:
	return map(RLOp.SILU)


func exp() -> RLTensor:
	return map(RLOp.EXP)


func log() -> RLTensor:
	return map(RLOp.LOG)


func sqrt() -> RLTensor:
	return map(RLOp.SQRT)


func square() -> RLTensor:
	return map(RLOp.SQUARE)


func abs() -> RLTensor:
	return map(RLOp.ABS)


## Each value times `scale` plus `shift`: affine(-1.0, 0.0) negates.
func affine(scale: float, shift: float) -> RLTensor:
	var settings := RLMap.new(RLOp.AFFINE)
	settings.scale = scale
	settings.shift = shift
	return map_with(settings)


## Each value to the power `exponent`.
func pow(exponent: float) -> RLTensor:
	var settings := RLMap.new(RLOp.POW)
	settings.exponent = exponent
	return map_with(settings)


## Each value limited to [low, high]; clamp(0.0) is max(x, 0).
func clamp(low := -INF, high := INF) -> RLTensor:
	return map_with(RLMap.new(RLOp.CLAMP, low, high))


## One flatten node: every value in one row (an image before a linear layer).
func flatten() -> RLTensor:
	return _recorder.flatten(self)


## The shape of a graph input (an observation as the agents declare it, the action); empty for a value a layer or op
## made: GDScript records the network, C# works out the rest of the shapes.
func shape() -> PackedInt32Array:
	return _recorder.shape_of(self)


## One map node: `op` (an RLOp elementwise op) applied to every value.
func map(op: RLOpKind) -> RLTensor:
	return map_with(RLMap.new(op))


## One map node with its arguments (a clamp's bounds): `settings.op` applied to every value. `settings` only describes
## the node; it is no layer of the network.
func map_with(settings: RLMap) -> RLTensor:
	return _recorder.map(settings, self)


## One binary node: `op` (an RLOp binary op) of this value and `other`, broadcasting.
func binary(op: RLOpKind, other: RLTensor) -> RLTensor:
	return _recorder.binary(op, self, other)


## One concat node joining the parts along their last axis.
static func concat(parts: Array[RLTensor]) -> RLTensor:
	for part in parts:
		if part != null:
			return part._recorder.concat(parts)
	push_error("RLTensor.concat needs at least one traced value.")
	return null
