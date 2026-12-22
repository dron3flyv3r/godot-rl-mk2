@tool
class_name RLSequential
extends RLModule
## Runs layers one after the other, each on the output of the one before.
##
## Its children are in `layers`, so their paths are eyes.layers.0, eyes.layers.1, ...
##
##     eyes = RLSequential.new([RLConv2D.new(16, 3, 3, 2, 2), RLActivation.relu(), RLFlatten.new()])

## The layers or modules, in the order they run.
var layers: Array[RLModule] = []


## Takes the layers and modules in the order they run.
func _init(modules: Array = []) -> void:
	layers.assign(modules)


## Runs `x` through every layer in order.
func forward(x: RLTensor) -> RLTensor:
	for layer in layers:
		x = layer.forward(x)
	return x
