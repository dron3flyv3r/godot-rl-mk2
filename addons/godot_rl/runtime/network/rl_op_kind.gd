@tool
class_name RLOpKind
extends RefCounted
## Names an op for a network: an activation, RLTensor.map() or RLTensor.binary(). The built-in ones are RLOp's, such
## as RLOp.RELU.
##
## Twin of GodotRL.Tensors.OpKind, by its id in the C# op catalog.

## The op's name in the model file.
var id: StringName


## An op from outside the plugin, by its id.
static func named(id_: StringName) -> RLOpKind:
	var op := RLOpKind.new()
	op.id = id_
	return op


## The id of `op`; empty when `op` is null.
static func id_of(op: RLOpKind) -> StringName:
	return op.id if op != null else &""
