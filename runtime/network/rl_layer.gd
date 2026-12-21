@tool
@abstract
class_name RLLayer
extends RLModule
## One layer of a network script. The typed layers (RLLinear, RLConv2D, RLLstm, ...) extend it and are generated from
## the C# layer catalog; you make them, you do not extend this class.
##
##     torso = RLLinear.new(64)
##     torso.expected_input = PackedInt32Array([12])

## An input shape to check against (C#: NetworkLayer.ExpectedInput); a mismatch is layer.bad_input. Empty, the default,
## checks nothing: it is never needed for the network to work.
var expected_input := PackedInt32Array()


## Records this layer's node, reading `x`.
func forward(x: RLTensor) -> RLTensor:
	var recorder: Recorder = x._recorder if x != null else _rl_recorder
	if recorder == null:
		push_error("A layer was called outside a trace: call layers only inside forward() or _heads().")
		return null
	return recorder.layer(self, x)


## The layer's id in the C# catalog (the node's "op").
@abstract func _rl_op() -> StringName


## The settings fields as the node holds them: required ones always, the others when they differ from their default.
@abstract func _rl_settings() -> Dictionary


## Whether a float setting differs from its default as the C# settings record (32-bit floats) sees it.
static func _rl_float_differs(value: float, default: float) -> bool:
	return PackedFloat32Array([value])[0] != PackedFloat32Array([default])[0]
