@tool
@abstract
class_name RLLayer
extends RLModule
## One layer of a network, such as RLLinear or RLConv2D. You make these layers; you do not extend this class.
##
## The typed layer classes are generated from the C# layer catalog.
##
##     torso = RLLinear.new(64)
##     torso.expected_input = PackedInt32Array([12])

## The input shape you expect, to catch a mistake early: another shape stops with layer.bad_input. Empty (the
## default) checks nothing.
##
## C#: NetworkLayer.ExpectedInput.
var expected_input := PackedInt32Array()


## Puts this layer after `x` and returns its output. Call it once, inside forward() or _heads().
func forward(x: RLTensor) -> RLTensor:
	var recorder: RLRecorder = x._recorder if x != null else _rl_recorder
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
