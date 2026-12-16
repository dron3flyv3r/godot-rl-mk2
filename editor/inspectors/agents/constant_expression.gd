@tool
extends RefCounted
## Evaluates a number or vector written in a script (`-ReachArena.SIZE`, `2.0 * HALF_SIZE`, `PackedInt32Array([8, 8, 3])`) without
## running the script: the constants it names are read from the script chain and from global classes, put in as text and
## the rest is evaluated by Expression. Gives null when something in it cannot be known. Preloaded, no class_name.

const GlobalClasses := preload("res://addons/godot_rl/runtime/global_classes.gd")

var _scripts: Array[Script] = []


## Constants of `script` and its bases (a nearer one wins) are in reach of the names written in its text.
func _init(script: Script) -> void:
	var cursor := script
	while cursor != null:
		_scripts.append(cursor)
		cursor = cursor.get_base_script()


## The value of `text`, or null.
func evaluate(text: String) -> Variant:
	var resolved := _substitute(text)
	var expression := Expression.new()
	if expression.parse(resolved) != OK:
		return null
	var value: Variant = expression.execute([], null, false)
	return null if expression.has_execute_failed() else value


func _substitute(text: String) -> String:
	var pattern := RegEx.create_from_string(r"\b([A-Za-z_]\w*)\.([A-Z_][A-Z0-9_]*)\b|\b([A-Z_][A-Z0-9_]*)\b")
	var result := ""
	var cursor := 0
	for match in pattern.search_all(text):
		result += text.substr(cursor, match.get_start() - cursor)
		cursor = match.get_end()
		var known := _lookup(match.get_string(1), match.get_string(2) if not match.get_string(1).is_empty() else match.get_string(3))
		result += "(" + var_to_str(known[0]) + ")" if not known.is_empty() else match.get_string()
	return result + text.substr(cursor)


## [value] of the constant `name` of the class `owner` (empty owner: of the script chain); empty when nothing has it.
func _lookup(owner: String, name: String) -> Array:
	var scripts := _scripts if owner.is_empty() else _global_scripts(owner)
	for script in scripts:
		var constants := script.get_script_constant_map()
		if constants.has(name):
			return [constants[name]]
	return []


func _global_scripts(name: String) -> Array[Script]:
	var found: Array[Script] = []
	for entry in ProjectSettings.get_global_class_list():
		if entry["class"] == name:
			found.append(load(entry["path"]))
	return found
