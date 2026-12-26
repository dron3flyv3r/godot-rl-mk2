@tool
extends RefCounted
## Where the C# side of the tools (GodotRL.Tools.ToolBridge) comes from. It is reached by its script's path, so the editor also loads
## without .NET. A test gives the port (ToolPort) a source of its own. Preloaded, no class_name.

const SCRIPT := "res://addons/godot_rl/training/Tools/ToolBridge.cs"


## Whether this editor runs C#, and the plugin's C# files are here.
func has_dotnet() -> bool:
	return ClassDB.class_exists(&"CSharpScript") and ResourceLoader.exists(SCRIPT)


## Whether the C# project was built, so the bridge can be made.
func is_built() -> bool:
	var script := load(SCRIPT) as Script
	return script != null and script.can_instantiate()


func make() -> Node:
	return load(SCRIPT).new()
