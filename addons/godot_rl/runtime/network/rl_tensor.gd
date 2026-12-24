@tool
class_name RLTensor
extends RefCounted
## A value inside a network. It holds no numbers: forward() runs once, before training, and each method adds one step
## to the network. So branch on the network's settings, never on a value.
##
## Each method records one node, named after the op in the module whose code runs (torso.block.add_0).
##
##     func forward(x: RLTensor) -> RLTensor:
##         return x.add(b.forward(a.forward(x).relu())).relu()
##
## The methods are named as torch names them: x.abs(), x.clamp(0.0, 1.0), x.maximum(y). A GDScript number function
## cannot take a value (abs(x) stops with network.script_error), and comparing or converting one (x > 0, float(x)) is
## network.data_branch. GDScript cannot report a value used as a bare condition (if x:), which always comes out the
## same; do not write it. An error in a statement over several lines is reported at its first line.

const RLRecorder := preload("res://addons/godot_rl/runtime/network/trace/trace_recorder.gd")

## The id of the graph input or node that makes this value.
@warning_ignore("unused_private_class_variable")
var _node := ""
var _recorder: RLRecorder


## Adds `other`, value by value.
func add(other: RLTensor) -> RLTensor:
	return binary(RLOp.ADD, other)


## Subtracts `other`, value by value.
func sub(other: RLTensor) -> RLTensor:
	return binary(RLOp.SUB, other)


## Multiplies by `other`, value by value.
func mul(other: RLTensor) -> RLTensor:
	return binary(RLOp.MUL, other)


## Divides by `other`, value by value.
func div(other: RLTensor) -> RLTensor:
	return binary(RLOp.DIV, other)


## The smaller of this value and `other`, value by value.
func minimum(other: RLTensor) -> RLTensor:
	return binary(RLOp.MINIMUM, other)


## The larger of this value and `other`, value by value.
func maximum(other: RLTensor) -> RLTensor:
	return binary(RLOp.MAXIMUM, other)


## The value unchanged.
func identity() -> RLTensor:
	return map(RLOp.IDENTITY)


## Negative values become 0.
func relu() -> RLTensor:
	return map(RLOp.RELU)


## The hyperbolic tangent of each value, between -1 and 1.
func tanh() -> RLTensor:
	return map(RLOp.TANH)


## The sigmoid of each value, between 0 and 1.
func sigmoid() -> RLTensor:
	return map(RLOp.SIGMOID)


## The GELU activation of each value.
func gelu() -> RLTensor:
	return map(RLOp.GELU)


## The SiLU activation of each value.
func silu() -> RLTensor:
	return map(RLOp.SILU)


## e to the power of each value.
func exp() -> RLTensor:
	return map(RLOp.EXP)


## The natural logarithm of each value.
func log() -> RLTensor:
	return map(RLOp.LOG)


## The square root of each value.
func sqrt() -> RLTensor:
	return map(RLOp.SQRT)


## Each value times itself.
func square() -> RLTensor:
	return map(RLOp.SQUARE)


## Each value without its sign.
func abs() -> RLTensor:
	return map(RLOp.ABS)


## Each value times `scale` plus `shift`: affine(-1.0, 0.0) flips the sign.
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


## Every value in one row, such as an image before a linear layer.
func flatten() -> RLTensor:
	return _recorder.flatten(self)


## The shape of an observation or of the action; empty for a value a layer or op made.
##
## GDScript records the network, C# works out the other shapes.
func shape() -> PackedInt32Array:
	return _recorder.shape_of(self)


## Applies an elementwise op of RLOp to every value.
func map(op: RLOpKind) -> RLTensor:
	return map_with(RLMap.new(op))


## Applies an elementwise op together with its numbers, such as a clamp's limits.
##
## `settings` only describes the node; it is no layer of the network.
func map_with(settings: RLMap) -> RLTensor:
	return _recorder.map(settings, self)


## Combines this value and `other` with a two-value op of RLOp.
func binary(op: RLOpKind, other: RLTensor) -> RLTensor:
	return _recorder.binary(op, self, other)


## Joins the parts end to end along their last axis.
static func concat(parts: Array[RLTensor]) -> RLTensor:
	for part in parts:
		if part != null:
			return part._recorder.concat(parts)
	push_error("RLTensor.concat needs at least one traced value.")
	return null
