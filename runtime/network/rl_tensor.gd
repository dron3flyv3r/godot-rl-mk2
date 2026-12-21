@tool
class_name RLTensor
extends RefCounted
## A value in a network while it is traced: the node that makes it, never numbers. Each method records one node,
## named after the op in the module whose code runs (torso.block.add_0).
##
##     func forward(x: RLTensor) -> RLTensor:
##         return x.add(b.forward(a.forward(x).relu())).relu()
##
## A traced value has no number in it, so branch on the network's settings, never on a value: comparing one with a number
## or converting it (x > 0, float(x), abs(x)) is network.data_branch. GDScript cannot report a value used as a bare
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


func relu() -> RLTensor:
	return map(RLOp.RELU)


func tanh() -> RLTensor:
	return map(RLOp.TANH)


func sigmoid() -> RLTensor:
	return map(RLOp.SIGMOID)


## One flatten node: every value in one row (an image before a linear layer).
func flatten() -> RLTensor:
	return _recorder.flatten(self)


## The shape of a graph input (an observation as the agents declare it, the action); empty for a value a layer or op
## made: GDScript records the network, C# works out the rest of the shapes.
func shape() -> PackedInt32Array:
	return _recorder.shape_of(self)


## One map node: `op` (an RLOp elementwise op) applied to every value.
func map(op: RLOpKind) -> RLTensor:
	return _recorder.map(op, self)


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
