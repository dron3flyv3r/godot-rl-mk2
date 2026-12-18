@tool
extends RefCounted
## Evaluates an expression written in a script (`-ReachArena.SIZE`, `PackedInt32Array([8, 8, 3])`,
## `RLObservationKey.vector2(&"to_target", -1, 1)`) without running the script: the names it uses are given to
## Expression as the constants of the script chain and the project's global classes, so a constant, an enum value or a
## static function of a class (a key's factory) is read the way the game would. Gives null when something in it cannot
## be known. Preloaded, no class_name.

const IDENTIFIER := r"(?<![\w.])([A-Za-z_]\w*)"

var _scripts: Array[Script] = []
var _class_paths := {}
var _identifier := RegEx.create_from_string(IDENTIFIER)


## Constants of `script` and its bases (a nearer one wins), and every global class, are in reach of the names written
## in its text.
func _init(script: Script) -> void:
	var cursor := script
	while cursor != null:
		_scripts.append(cursor)
		cursor = cursor.get_base_script()
	for entry in ProjectSettings.get_global_class_list():
		_class_paths[String(entry["class"])] = entry["path"]


## The value of `text`, or null.
func evaluate(text: String) -> Variant:
	var names := PackedStringArray()
	var values := []
	for match in _identifier.search_all(text):
		var name := match.get_string(1)
		if names.has(name):
			continue
		var known := _lookup(name)
		if not known.is_empty():
			names.append(name)
			values.append(known[0])
	var expression := Expression.new()
	if expression.parse(_plain_strings(text), names) != OK:
		return null
	var value: Variant = expression.execute(values, null, false)
	return null if expression.has_execute_failed() else value


## `text` with each StringName or NodePath literal (`&"to_target"`) written as a String, which Expression reads; a
## call converts it back to the type its parameter asks for.
static func _plain_strings(text: String) -> String:
	var result := ""
	var quote := ""
	for i in text.length():
		var character := text[i]
		if quote.is_empty() and (character == "&" or character == "^") and i + 1 < text.length() and text[i + 1] in "\"'":
			continue
		if quote.is_empty() and character in "\"'":
			quote = character
		elif character == quote and (i == 0 or text[i - 1] != "\\"):
			quote = ""
		result += character
	return result


## Whether `text` starts with a call of a static function of a script in reach (`RLMetric.game(...)`), the
## declaration of a key whatever it holds.
func calls_a_script(text: String) -> bool:
	var call_match := RegEx.create_from_string(r"^\s*(\w+)\.(\w+)\(").search(text)
	if call_match == null:
		return false
	var known := _lookup(call_match.get_string(1))
	if known.is_empty() or not known[0] is Script:
		return false
	var method := call_match.get_string(2)
	return (known[0] as Script).get_script_method_list().any(func(info: Dictionary) -> bool: return info["name"] == method)


## [value] of the name: a constant of the script chain, else a global class's script; empty when nothing has it.
func _lookup(name: String) -> Array:
	for script in _scripts:
		var constants := script.get_script_constant_map()
		if constants.has(name):
			return [constants[name]]
	if _class_paths.has(name):
		var script: Script = load(_class_paths[name])
		if script != null:
			return [script]
	return []
