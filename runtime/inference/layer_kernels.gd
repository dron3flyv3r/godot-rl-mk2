extends RefCounted
## Op id -> layer kernel script: the built-ins below (their ids match RLCatalog.KERNELS, a test checks
## it) and every global class extending RLLayerKernel, found once in the project's global class list.
## No registration. Preloaded, no class_name.

const Math := preload("res://addons/godot_rl/runtime/inference/kernels/math_kernels.gd")
const HeadKernels := preload("res://addons/godot_rl/runtime/inference/head_kernels.gd")

const BUILTIN: Array[Script] = [Math.LinearKernel, Math.MapKernel, Math.BinaryKernel, Math.ConstantKernel, Math.ConcatKernel]

static var _scripts := {}


static func has(op: StringName) -> bool:
	return _index().has(op)


static func ids() -> Array:
	return _index().keys()


static func create(op: StringName) -> RLLayerKernel:
	var script: Script = _index().get(op)
	if script == null:
		return null
	return script.new()


static func _index() -> Dictionary:
	if _scripts.is_empty():
		for script in BUILTIN:
			_scripts[script.new().id()] = script
		for script in HeadKernels.GlobalClasses.extending(&"RLLayerKernel"):
			_scripts[script.new().id()] = script
	return _scripts
