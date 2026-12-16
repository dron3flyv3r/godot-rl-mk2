@tool
extends RefCounted
## Whether an object belongs to a family of global classes (class_name scripts, GDScript or C#) without naming the class
## as an identifier, so a script that checks for a C# class still loads in an editor without .NET. A placeholder
## instance (a non-tool script in the editor) counts: its script chain is read, no code runs. Preloaded, no class_name.


## True when `object` is an instance of the global class `family`, or of a class built on it.
static func includes(object: Object, family: StringName) -> bool:
	if object == null:
		return false
	if object.is_class(String(family)):
		return true
	return script_reaches(object.get_script(), family)


## True when `script` is the global class `family` or has it among its base scripts.
static func script_reaches(script: Script, family: StringName) -> bool:
	while script != null:
		if script.get_global_name() == family:
			return true
		script = script.get_base_script()
	return false
