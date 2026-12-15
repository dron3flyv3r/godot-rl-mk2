extends RefCounted
## The built-in layer kernels: linear, map, binary, constant, concat (input nodes need none). Op ids match RLCatalog.KERNELS.
## Preloaded by layer_kernels.gd.


class LinearKernel:
	extends RLLayerKernel
	func id() -> StringName:
		return &"linear"
	func setup(_context: RLKernelSetup) -> void:
		push_error("linear kernel: not implemented")
	func run(_inputs: Array[PackedFloat64Array], _rows: int) -> PackedFloat64Array:
		return PackedFloat64Array()


class MapKernel:
	extends RLLayerKernel
	func id() -> StringName:
		return &"map"
	func setup(_context: RLKernelSetup) -> void:
		push_error("map kernel: not implemented")
	func run(_inputs: Array[PackedFloat64Array], _rows: int) -> PackedFloat64Array:
		return PackedFloat64Array()


class BinaryKernel:
	extends RLLayerKernel
	func id() -> StringName:
		return &"binary"
	func setup(_context: RLKernelSetup) -> void:
		push_error("binary kernel: not implemented")
	func run(_inputs: Array[PackedFloat64Array], _rows: int) -> PackedFloat64Array:
		return PackedFloat64Array()


class ConstantKernel:
	extends RLLayerKernel
	func id() -> StringName:
		return &"constant"
	func setup(_context: RLKernelSetup) -> void:
		push_error("constant kernel: not implemented")
	func run(_inputs: Array[PackedFloat64Array], _rows: int) -> PackedFloat64Array:
		return PackedFloat64Array()


class ConcatKernel:
	extends RLLayerKernel
	func id() -> StringName:
		return &"concat"
	func setup(_context: RLKernelSetup) -> void:
		push_error("concat kernel: not implemented")
	func run(_inputs: Array[PackedFloat64Array], _rows: int) -> PackedFloat64Array:
		return PackedFloat64Array()
