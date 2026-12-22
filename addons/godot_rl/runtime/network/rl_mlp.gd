@tool
class_name RLMlp
extends RLModule
## A stack of linear layers with an activation after each one (an MLP).
##
## One node per layer, in `layers`: torso.layers.0, torso.layers.1, ...
##
##     torso = RLMlp.new([128, 128])

## The output size of each layer, in order.
var sizes: Array[int] = []
## The function after each layer, an elementwise op of RLOp; null for none.
var activation: RLOpKind
## The linear layers, made in _build().
var layers: Array[RLLinear] = []


## One linear layer for each size, each followed by `activation_`.
func _init(sizes_: Array = [], activation_: RLOpKind = RLOp.RELU) -> void:
	sizes.assign(sizes_)
	activation = activation_


func _build() -> void:
	layers.clear()
	for units in sizes:
		layers.append(RLLinear.new(units, activation))


## Runs `x` through every layer in order.
func forward(x: RLTensor) -> RLTensor:
	for layer in layers:
		x = layer.forward(x)
	return x
