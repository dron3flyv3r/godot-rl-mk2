@tool
class_name RLMlp
extends RLModule
## Linear layers in a row, one per size, each with the activation in its own settings (one node per layer). Its
## layers are in `layers`: torso.layers.0, torso.layers.1, ...
##
##     torso = RLMlp.new([128, 128])

var sizes: Array[int] = []
## An RLOp elementwise op; null for none.
var activation: RLOpKind
var layers: Array[RLLinear] = []


func _init(sizes_: Array = [], activation_: RLOpKind = RLOp.RELU) -> void:
	sizes.assign(sizes_)
	activation = activation_


func _build() -> void:
	layers.clear()
	for units in sizes:
		layers.append(RLLinear.new(units, activation))


func forward(x: RLTensor) -> RLTensor:
	for layer in layers:
		x = layer.forward(x)
	return x
