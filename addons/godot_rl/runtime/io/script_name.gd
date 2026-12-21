@tool
extends RefCounted
## The name a script goes by where the editor names where something was declared: its class_name, else its file's name
## in PascalCase ("shooter_agent.gd" -> "ShooterAgent", "LabHeightSensor.cs" -> "LabHeightSensor"). Preloaded, no
## class_name.


static func of(script: Script) -> String:
	if script == null:
		return ""
	var global := String(script.get_global_name())
	if not global.is_empty():
		return global
	return script.resource_path.get_file().get_basename().to_pascal_case()
