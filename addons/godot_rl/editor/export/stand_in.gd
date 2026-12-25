@tool
extends RefCounted
## The empty GDScript class that takes the place of a C# training type in a game without .NET: the same class name, base,
## properties (with their defaults), signals and methods. A method does nothing and returns the empty value of its type.
## It is written from what Godot knows of the script, so a new type needs no entry anywhere. GDScript refuses a member with the
## name of a class (a C# property may be called Window): such a property is answered by _get() and _set(), such a method or
## signal is left out. Preloaded, no class_name.

const EXTENSION := ".gd"
## Types whose default is written as an empty value: theirs can hold objects of C# types.
const EMPTY_DEFAULTS := {TYPE_OBJECT: "null", TYPE_ARRAY: "[]", TYPE_DICTIONARY: "{}"}
## The properties whose names GDScript refuses. {values} is a variable of this class alone: a base may have its own.
const UNDECLARED := """var {values} := {{defaults}}
func _get(property: StringName) -> Variant:
	return {values}.get(property)
func _set(property: StringName, value: Variant) -> bool:
	if not {values}.has(property):
		return false
	{values}[property] = value
	return true
func _get_property_list() -> Array[Dictionary]:
	return [{properties}]"""


## Where the stand-in of the C# script at `path` goes: beside it, under a name no other file has.
static func path_of(path: String) -> String:
	return path + EXTENSION


static func text_of(script: Script) -> String:
	var base := script.get_base_script()
	var lines := PackedStringArray(["@tool"])
	if not script.get_global_name().is_empty():
		lines.append("class_name %s" % script.get_global_name())
	lines.append("extends %s" % _name_of_base(script, base))
	var inherited := _names(base.get_script_signal_list()) if base != null else PackedStringArray()
	for entry in script.get_script_signal_list():
		if not inherited.has(entry["name"]) and not _is_class(entry["name"]):
			lines.append("signal %s(%s)" % [entry["name"], ", ".join(_names(entry["args"]))])
	inherited = _names(base.get_script_property_list()) if base != null else PackedStringArray()
	var undeclared: Array[Dictionary] = []
	for property in script.get_script_property_list():
		if not property["usage"] & PROPERTY_USAGE_SCRIPT_VARIABLE or inherited.has(property["name"]):
			continue
		if _is_class(property["name"]):
			undeclared.append(property)
		else:
			lines.append("@export_storage var %s: %s = %s" % [property["name"], _type(property), _default(script, property)])
	if not undeclared.is_empty():
		lines.append(_undeclared(script, undeclared))
	for method in methods_of(script):
		lines.append(_method(method))
	return "\n".join(lines) + "\n"


## The methods a game's script could call: those the type adds to its base, without Godot's own hooks.
static func methods_of(script: Script) -> Array[Dictionary]:
	var base := script.get_base_script()
	var seen := _names(base.get_script_method_list()) if base != null else PackedStringArray()
	var found: Array[Dictionary] = []
	for method in script.get_script_method_list():
		if not method["name"].begins_with("_") and not seen.has(method["name"]) and not _is_class(method["name"]):
			seen.append(method["name"])
			found.append(method)
	return found


static func _name_of_base(script: Script, base: Script) -> String:
	if base == null:
		return script.get_instance_base_type()
	var name := String(base.get_global_name())
	return name if not name.is_empty() else "\"%s\"" % path_of(base.resource_path)


static func _undeclared(script: Script, properties: Array[Dictionary]) -> String:
	var defaults := PackedStringArray()
	var entries := PackedStringArray()
	for property in properties:
		defaults.append("&\"%s\": %s" % [property["name"], _default(script, property)])
		entries.append("{\"name\": &\"%s\", \"type\": %d, \"usage\": %d}" % [property["name"], property["type"],
				PROPERTY_USAGE_STORAGE | PROPERTY_USAGE_SCRIPT_VARIABLE])
	return UNDECLARED.format({"values": "_%s_values" % script.resource_path.get_file().get_basename().to_snake_case(),
			"defaults": ", ".join(defaults), "properties": ", ".join(entries)})


static func _default(script: Script, property: Dictionary) -> String:
	return _literal(property["type"], script.get_property_default_value(property["name"]))


## True for the name of an engine class, a built-in type or a class of the project.
static func _is_class(name: String) -> bool:
	if ClassDB.class_exists(name):
		return true
	for type in TYPE_MAX:
		if type_string(type) == name:
			return true
	return ProjectSettings.get_global_class_list().any(func(entry: Dictionary) -> bool: return entry["class"] == name)


static func _method(method: Dictionary) -> String:
	var prefix := "static " if method["flags"] & METHOD_FLAG_STATIC else ""
	var type: int = method["return"]["type"]
	return "%sfunc %s(..._arguments: Array) -> Variant:\n\treturn %s" % [prefix, method["name"], _literal(type, null)]


static func _type(property: Dictionary) -> String:
	var type: int = property["type"]
	if type == TYPE_NIL:
		return "Variant"
	return "Object" if type == TYPE_OBJECT else type_string(type)


static func _literal(type: int, value: Variant) -> String:
	if EMPTY_DEFAULTS.has(type):
		return EMPTY_DEFAULTS[type]
	if type == TYPE_NIL:
		return "null"
	if typeof(value) != type:
		value = type_convert(value, type)
	if value is float and not is_finite(value):
		return "NAN" if is_nan(value) else ("INF" if value > 0.0 else "-INF")
	return var_to_str(value)


static func _names(entries: Array[Dictionary]) -> PackedStringArray:
	return PackedStringArray(entries.map(func(entry: Dictionary) -> String: return entry["name"]))
