@tool
extends RefCounted
## Head id -> kernel script: the built-ins listed in the generated RLCatalog.HEAD_KERNEL_SCRIPTS and
## every global class extending RLHeadKernel, found once in the project's global class list. No
## registration and no hand-kept list: an outside head is a class_name script. Preloaded, no class_name.

const GlobalClasses := preload("res://addons/godot_rl/runtime/global_classes.gd")

static var _scripts := {}


static func has(id: StringName) -> bool:
	return _index().has(id)


static func ids() -> Array:
	return _index().keys()


static func script_of(id: StringName) -> Script:
	return _index().get(id)


static func create(id: StringName, branch: RLActionBranch) -> RLHeadKernel:
	var script: Script = _index().get(id)
	if script == null:
		return null
	var kernel: RLHeadKernel = script.new()
	kernel.branch = branch
	return kernel


static func _index() -> Dictionary:
	if _scripts.is_empty():
		for id: StringName in RLCatalog.HEAD_KERNEL_SCRIPTS:
			_scripts[id] = script_at(RLCatalog.HEAD_KERNEL_SCRIPTS[id])
		for script in GlobalClasses.extending(&"RLHeadKernel"):
			_scripts[script.new().id()] = script
	return _scripts


## A built-in kernel's script from its RLCatalog entry: [path, inner class name or &""].
static func script_at(entry: Array) -> Script:
	var script: Script = load(entry[0])
	if entry[1] == &"":
		return script
	return script.get_script_constant_map()[entry[1]]
