extends RefCounted
## Head id -> kernel script: the built-ins below (their ids match RLCatalog.HEADS, a test checks it)
## and every global class extending RLHeadKernel, found once in the project's global class list. No
## registration: an outside head is a class_name script. Preloaded, no class_name.

const BUILTIN: Array[Script] = [
	preload("res://addons/godot_rl/runtime/inference/heads/categorical_head.gd"),
	preload("res://addons/godot_rl/runtime/inference/heads/gaussian_head.gd"),
]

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
		for script in BUILTIN:
			_scripts[script.new().id()] = script
		for script in GlobalClasses.extending(&"RLHeadKernel"):
			_scripts[script.new().id()] = script
	return _scripts


## The project's non-abstract global classes whose base chain reaches a given class_name.
class GlobalClasses:
	static func extending(base: StringName) -> Array[Script]:
		var classes := ProjectSettings.get_global_class_list()
		var base_of := {}
		for entry in classes:
			base_of[entry["class"]] = entry["base"]
		var found: Array[Script] = []
		for entry in classes:
			var name: StringName = entry["class"]
			if name == base:
				continue
			var cursor: StringName = base_of[name]
			while cursor != base and base_of.has(cursor):
				cursor = base_of[cursor]
			if cursor != base:
				continue
			var script: Script = load(entry["path"])
			if script != null and not script.is_abstract():
				found.append(script)
		return found
