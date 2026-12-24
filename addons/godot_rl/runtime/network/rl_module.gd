@tool
@abstract
class_name RLModule
extends RefCounted
## A part of a network: one value in, one value out. Extend it to group layers of your own; make them in _build() and
## connect them in forward(). Each variable that holds a layer or module names its weights (torso.layers.0.weight).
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
const RLRecorder := preload("res://addons/godot_rl/runtime/network/trace/trace_recorder.gd")

## Set by the trace: where the module sits in its network ("torso.layers.0"), the trace it belongs to, and the line that made it.
@warning_ignore("unused_private_class_variable")
var _rl_path := ""
@warning_ignore("unused_private_class_variable")
var _rl_recorder: RLRecorder
@warning_ignore("unused_private_class_variable")
var _rl_source := TraceSource.caller()


## Make the module's layers here. Arguments of your _init() are already set.
func _build() -> void:
	pass


## Connect the module's layers: take `x`, return the result.
@abstract func forward(x: RLTensor) -> RLTensor
