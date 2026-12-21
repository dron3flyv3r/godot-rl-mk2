@tool
class_name RLSequential
extends RLModule
## Modules called in order, each on the one before's output. Its children are in `layers`, so their paths are
## eyes.layers.0, eyes.layers.1, ...
##
##     eyes = RLSequential.new([RLConv2D.new(16, 3, 3, 2, 2), RLActivation.relu(), RLFlatten.new()])

var layers: Array[RLModule] = []


func _init(modules: Array = []) -> void:
	layers.assign(modules)


func forward(x: RLTensor) -> RLTensor:
	for layer in layers:
		x = layer.forward(x)
	return x
