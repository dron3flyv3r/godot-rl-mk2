@tool
class_name RLOpKind
extends RefCounted
## Twin of GodotRL.Tensors.OpKind: an op a network script names (RLTensor.map(), RLTensor.binary(), a layer's
## activation), by its id in the C# op catalog. The built-in ops are RLOp's (RLOp.RELU); named() names an outside one.

var id: StringName


static func named(id_: StringName) -> RLOpKind:
	var op := RLOpKind.new()
	op.id = id_
	return op


## The id of `op`; empty for none (a layer without an activation).
static func id_of(op: RLOpKind) -> StringName:
	return op.id if op != null else &""
