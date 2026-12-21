@tool
@abstract
class_name RLModule
extends RefCounted
## A part of a network script: a layer, a composite (RLSequential, RLMlp, or your own), with one input and one output.
## Its children are its variables of module type; their names become weight paths (torso.layers.0.weight).
##
##     class_name ResidualBlock
##     extends RLModule
##
##     var a: RLLinear
##     var b: RLLinear
##
##     func _build() -> void:
##         a = RLLinear.new(128)
##         b = RLLinear.new(128)
##
##     func forward(x: RLTensor) -> RLTensor:
##         return x.add(b.forward(a.forward(x).relu())).relu()

const TraceSource := preload("res://addons/godot_rl/runtime/network/trace/trace_source.gd")
const Recorder := preload("res://addons/godot_rl/runtime/network/trace/trace_recorder.gd")

## Set by the trace: where the module sits in its network ("torso.layers.0"), the trace it belongs to, and the line that made it.
@warning_ignore("unused_private_class_variable")
var _rl_path := ""
@warning_ignore("unused_private_class_variable")
var _rl_recorder: Recorder
@warning_ignore("unused_private_class_variable")
var _rl_source := TraceSource.caller()


## Makes the children. Called by the tracer once the module's settings are final.
func _build() -> void:
	pass


@abstract func forward(x: RLTensor) -> RLTensor
