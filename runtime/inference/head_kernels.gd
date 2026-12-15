extends RefCounted
## Head id -> kernel script. Built-ins here; outside heads add theirs with register(). The ids match
## RLCatalog.HEADS (a test checks it). Preloaded, no class_name.

static var _scripts := {
	&"categorical": preload("res://addons/godot_rl/runtime/inference/heads/categorical_head.gd"),
	&"gaussian": preload("res://addons/godot_rl/runtime/inference/heads/gaussian_head.gd"),
}


static func register(id: StringName, script: Script) -> void:
	_scripts[id] = script


static func has(id: StringName) -> bool:
	return _scripts.has(id)


static func ids() -> Array:
	return _scripts.keys()


static func create(id: StringName, branch: RLActionBranch) -> RLHeadKernel:
	if not _scripts.has(id):
		return null
	var kernel: RLHeadKernel = _scripts[id].new()
	kernel.branch = branch
	return kernel
