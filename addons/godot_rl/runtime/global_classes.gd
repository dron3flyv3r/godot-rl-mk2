@tool
extends RefCounted
## The project's global classes (class_name scripts) by base class: how GodotRL finds a family of scripts with no
## list to keep. Read when a family is indexed, never per frame. Preloaded, no class_name.


## The project's non-abstract global classes whose base chain reaches the class_name `base`, sorted by path.
static func extending(base: StringName) -> Array[Script]:
	var classes := ProjectSettings.get_global_class_list()
	var base_of := {}
	var path_of := {}
	for entry in classes:
		base_of[entry["class"]] = entry["base"]
		path_of[entry["class"]] = entry["path"]
	var paths := PackedStringArray()
	for entry in classes:
		var name: StringName = entry["class"]
		if name != base and _reaches(name, base, base_of):
			paths.append(entry["path"])
	paths.sort()
	var found: Array[Script] = []
	for path in paths:
		var script: Script = load(path)
		if script != null and not script.is_abstract():
			found.append(script)
	return found


## The same for the class `base` is the script of (the family's base class named as a type: `of_kind(RLCheckAdvice)`).
static func of_kind(base: Script) -> Array[Script]:
	return extending(base.get_global_name())


static func _reaches(name: StringName, base: StringName, base_of: Dictionary) -> bool:
	var cursor: StringName = base_of[name]
	while cursor != base and base_of.has(cursor):
		cursor = base_of[cursor]
	return cursor == base
