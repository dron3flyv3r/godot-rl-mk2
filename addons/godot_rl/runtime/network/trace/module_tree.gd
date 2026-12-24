@tool
extends RefCounted
## The modules of a network script as a tree. A module's children are its script variables holding an RLModule, or an
## Array of them (one child per entry, named by index); its path is its parent's path, a ".", then the variable's name
## in snake case ("torso.layers.0"). Walked once per trace, depth-first in declaration order: each module is built
## before its own variables are read, so children a _build() makes are found. Preloaded, no class_name.

const RLSource := preload("res://addons/godot_rl/runtime/network/trace/trace_source.gd")


## Empties the network's module variables (null, or an empty list) so a trace never meets a module of an earlier one.
static func clear(network: Object) -> void:
	for property in _script_variables(network):
		var value: Variant = network.get(property)
		if value is RLModule:
			network.set(property, null)
		elif value is Array and (value as Array).any(func(entry: Variant) -> bool: return entry is RLModule):
			var list: Array = value
			network.set(property, Array([], list.get_typed_builtin(), list.get_typed_class_name(), list.get_typed_script()))


## Gives every module below `owner` (the network, path "") its path and `recorder`, builds it, then walks its children.
## A module met twice keeps its first path. One made by the tracer's build pass takes its parent's source line.
static func adopt_children(owner: Object, path: String, source: Dictionary, recorder: RefCounted) -> void:
	for property in _script_variables(owner):
		var value: Variant = owner.get(property)
		var name := join(path, snake_case(property))
		if value is RLModule:
			_adopt(value, name, source, recorder)
		elif value is Array:
			var list: Array = value
			for index in list.size():
				if list[index] is RLModule:
					_adopt(list[index], join(name, str(index)), source, recorder)


static func _adopt(module: RLModule, path: String, parent_source: Dictionary, recorder: RefCounted) -> void:
	if is_same(module._rl_recorder, recorder):
		return
	module._rl_recorder = recorder
	module._rl_path = path
	if module._rl_source.is_empty():
		module._rl_source = parent_source
	module._build()
	adopt_children(module, path, module._rl_source, recorder)


## `parent.name`, or `name` at the root.
static func join(parent: String, name: String) -> String:
	return name if parent.is_empty() else parent + "." + name


## The C# rule (Module.SnakeCase): leading underscores dropped, `_policyHead`/`PolicyHead` → `policy_head`, `MLPHead` → `mlp_head`.
static func snake_case(name: String) -> String:
	name = name.lstrip("_")
	var out := ""
	for i in name.length():
		var c := name[i]
		if _is_upper(c):
			var after_lower_or_digit := i > 0 and (_is_lower(name[i - 1]) or _is_digit(name[i - 1]))
			var acronym_end := i > 0 and _is_upper(name[i - 1]) and i + 1 < name.length() and _is_lower(name[i + 1])
			if (after_lower_or_digit or acronym_end) and not out.is_empty() and not out.ends_with("_"):
				out += "_"
			out += c.to_lower()
		else:
			out += c
	return out


static func _script_variables(owner: Object) -> PackedStringArray:
	var names := PackedStringArray()
	for property in owner.get_property_list():
		if property["usage"] & PROPERTY_USAGE_SCRIPT_VARIABLE:
			names.append(property["name"])
	return names


static func _is_upper(c: String) -> bool:
	return c != c.to_lower()


static func _is_lower(c: String) -> bool:
	return c != c.to_upper()


static func _is_digit(c: String) -> bool:
	return c >= "0" and c <= "9"
