extends RefCounted
## The built-in layer kernels: input, linear, map, binary, constant, concat. Op ids match RLCatalog.KERNELS.
## Preloaded by layer_kernels.gd.


class LinearKernel:
	extends RLLayerKernel
	func setup(_context: RLKernelSetup) -> void:
		push_error("linear kernel: not implemented")
	func run(_inputs: Array[PackedFloat64Array], _rows: int) -> PackedFloat64Array:
		return PackedFloat64Array()


class MapKernel:
	extends RLLayerKernel
	func setup(_context: RLKernelSetup) -> void:
		push_error("map kernel: not implemented")
	func run(_inputs: Array[PackedFloat64Array], _rows: int) -> PackedFloat64Array:
		return PackedFloat64Array()


class BinaryKernel:
	extends RLLayerKernel
	func setup(_context: RLKernelSetup) -> void:
		push_error("binary kernel: not implemented")
	func run(_inputs: Array[PackedFloat64Array], _rows: int) -> PackedFloat64Array:
		return PackedFloat64Array()


class ConstantKernel:
	extends RLLayerKernel
	func setup(_context: RLKernelSetup) -> void:
		push_error("constant kernel: not implemented")
	func run(_inputs: Array[PackedFloat64Array], _rows: int) -> PackedFloat64Array:
		return PackedFloat64Array()


class ConcatKernel:
	extends RLLayerKernel
	func setup(_context: RLKernelSetup) -> void:
		push_error("concat kernel: not implemented")
	func run(_inputs: Array[PackedFloat64Array], _rows: int) -> PackedFloat64Array:
		return PackedFloat64Array()
