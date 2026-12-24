@tool
class_name RLConvNetwork
extends RLMlpNetwork
## A ready network for image-like observations: each grid observation through its own small conv stack, then the
## RLMlpNetwork join, hidden layers and memory. Tune it in the Inspector, or open this script to see how.

## Filters of each conv layer, in order.
@export var conv_channels: Array[int] = [16, 32]:
	set(value):
		conv_channels = value
		emit_changed()
## Window size (rows and columns) of every conv layer.
@export_range(1, 9) var conv_kernel := 3:
	set(value):
		conv_kernel = value
		emit_changed()
## Step between windows of every conv layer.
@export_range(1, 4) var conv_stride := 2:
	set(value):
		conv_stride = value
		emit_changed()
## The function after each conv layer.
@export_custom(PROPERTY_HINT_ENUM, RLOp.ACTIVATION_HINT) var conv_activation: StringName = &"relu":
	set(value):
		conv_activation = value
		emit_changed()

## One conv stack per grid observation, in name order (as observations() gives them).
var encoders: Array[RLSequential] = []


func _build() -> void:
	super()
	for grid in _grid_count():
		encoders.append(_conv_stack())


func _encode(index: int, grid: RLTensor) -> RLTensor:
	return encoders[index].forward(grid)


func _conv_stack() -> RLSequential:
	var layers: Array[RLModule] = []
	for channels in conv_channels:
		layers.append(RLConv2D.new(channels, conv_kernel, conv_kernel, conv_stride, conv_stride,
			RLConv2D.RLConvPadding.VALID, RLOp.of(conv_activation)))
	layers.append(RLFlatten.new())
	return RLSequential.new(layers)


func _grid_count() -> int:
	return traced_inputs().observation_shapes().filter(func(shape: PackedInt32Array) -> bool: return shape.size() > 1).size()
