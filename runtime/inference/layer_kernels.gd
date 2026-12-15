extends RefCounted
## Op id -> layer kernel class. Built-ins here; outside layers add theirs with register(). Ids match
## RLCatalog.KERNELS (a test checks it). Preloaded, no class_name.

const Math := preload("res://addons/godot_rl/runtime/inference/kernels/math_kernels.gd")

static var _classes := {
	&"linear": Math.LinearKernel,
	&"map": Math.MapKernel,
	&"binary": Math.BinaryKernel,
	&"constant": Math.ConstantKernel,
	&"concat": Math.ConcatKernel,
}


static func register(op: StringName, kernel_class: Variant) -> void:
	_classes[op] = kernel_class


static func has(op: StringName) -> bool:
	return _classes.has(op)


static func ids() -> Array:
	return _classes.keys()


static func create(op: StringName) -> RLLayerKernel:
	if not _classes.has(op):
		return null
	return _classes[op].new()
