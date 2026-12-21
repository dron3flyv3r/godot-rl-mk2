@tool
class_name RLMlpNetwork
extends RLNetwork
## A ready network: every observation joined (images and other grids flattened), then hidden layers, then memory if you
## ask for it. Tune it in the Inspector, or open this script to see what a network script looks like. Its C# twin is
## MlpNetwork, the algorithms' default.

## Units of each hidden layer, in order.
@export var hidden_layers: Array[int] = [64, 64]:
	set(value):
		hidden_layers = value
		emit_changed()
## The function after each hidden layer.
@export_custom(PROPERTY_HINT_ENUM, RLOp.ACTIVATION_HINT) var activation: StringName = &"tanh":
	set(value):
		activation = value
		emit_changed()
## Memory (LSTM) units after the hidden layers; 0 is no memory.
@export_range(0, 512, 1, "or_greater") var memory_units := 0:
	set(value):
		memory_units = value
		emit_changed()

var torso: RLMlp
var memory: RLLstm


func _build() -> void:
	torso = RLMlp.new(hidden_layers, RLOp.of(activation))
	if memory_units > 0:
		memory = RLLstm.new(memory_units)


func forward(obs: RLInputs) -> RLTensor:
	var parts: Array[RLTensor] = []
	var grids := 0
	for x in obs.observations():
		if x.shape().size() > 1:
			parts.append(_encode(grids, x))
			grids += 1
		else:
			parts.append(x)
	if obs.has_action():
		parts.append(obs.action())
	var x := parts[0] if parts.size() == 1 else RLTensor.concat(parts)
	x = torso.forward(x)
	if memory != null:
		x = memory.forward(x)
	return x


## What reads the `index`-th grid observation (rank above 1) before the join: flattened here, a conv stack in
## RLConvNetwork.
func _encode(_index: int, grid: RLTensor) -> RLTensor:
	return grid.flatten()
