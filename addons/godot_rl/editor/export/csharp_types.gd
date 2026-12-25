@tool
extends RefCounted
## The C# scripts of a project by what they are: training types (those of the plugin's training folder and every script
## that extends one), scripts of the game itself, and scripts Godot has no class for because the project was not built
## since. C# without a Godot class is in none: no scene can use it. Read once, when an export is prepared. Preloaded, no
## class_name.

const PLUGIN := "res://addons/godot_rl/"
const TRAINING := "res://addons/godot_rl/training/"
const GLOBAL_CLASS := "[GlobalClass"

## path -> Script
var training := {}
var game := PackedStringArray()
var not_built := PackedStringArray()


func _init(paths: PackedStringArray) -> void:
	if not ClassDB.class_exists(&"CSharpScript"):
		return
	for path in paths:
		if path.ends_with(".cs") and (path.begins_with(TRAINING) or not path.begins_with(PLUGIN)) and ResourceLoader.exists(path):
			_sort(path)


func _sort(path: String) -> void:
	var script: Script = load(path)
	if script == null or script.get_instance_base_type().is_empty():
		if FileAccess.get_file_as_string(path).contains(GLOBAL_CLASS):
			not_built.append(path)
	elif _extends_training(script):
		training[path] = script
	else:
		game.append(path)


static func _extends_training(script: Script) -> bool:
	var current := script
	while current != null:
		if current.resource_path.begins_with(TRAINING):
			return true
		current = current.get_base_script()
	return false
