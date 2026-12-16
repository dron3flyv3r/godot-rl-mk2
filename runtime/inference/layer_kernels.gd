@tool
extends RefCounted
## Op id -> layer kernel script: the built-ins listed in the generated RLCatalog.LAYER_KERNEL_SCRIPTS and
## every global class extending RLLayerKernel, found once in the project's global class list. No
## registration and no hand-kept list. Preloaded, no class_name.

const HeadKernels := preload("res://addons/godot_rl/runtime/inference/head_kernels.gd")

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
		for id: StringName in RLCatalog.LAYER_KERNEL_SCRIPTS:
			_scripts[id] = HeadKernels.script_at(RLCatalog.LAYER_KERNEL_SCRIPTS[id])
		for script in HeadKernels.GlobalClasses.extending(&"RLLayerKernel"):
			_scripts[script.new().id()] = script
	return _scripts
