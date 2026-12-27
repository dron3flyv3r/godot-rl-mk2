@tool
@abstract
class_name RLLaunchOptions
extends RefCounted
## The settings of one launch mode. To give your mode settings, write a class that extends this, with a typed variable
## and a default for each, and return a new one from RLLaunchMode.new_options().
##
## They travel to the game's process with the request. A variable that starts with "_" stays behind.


# docs: internal
## Every setting by name.
func to_dict() -> Dictionary:
	var data := {}
	for setting in _settings():
		data[setting] = get(setting)
	return data


# docs: internal
## Takes the settings in `data`; one that is missing or of another type keeps its default.
func from_dict(data: Dictionary) -> void:
	for setting in _settings():
		var value: Variant = data.get(setting)
		var type := typeof(get(setting))
		if typeof(value) == type or value is int and type == TYPE_FLOAT:
			set(setting, value)


func _settings() -> PackedStringArray:
	var names := PackedStringArray()
	for property in (get_script() as Script).get_script_property_list():
		var name: String = property["name"]
		if int(property["usage"]) & PROPERTY_USAGE_SCRIPT_VARIABLE and not name.begins_with("_"):
			names.append(name)
	return names
