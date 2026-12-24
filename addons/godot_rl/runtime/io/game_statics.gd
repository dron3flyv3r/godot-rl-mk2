@tool
extends RefCounted
## The static variables a game's script declares, read as a game would: in the editor through the script's runnable copy
## (runnable_scripts.gd). The script's and those of the game scripts it extends (not the plugin's), a base script's
## first, each in the order written, an Array's entries one by one. What declared keys (observation keys, reward
## sources, metrics) are read from. Preloaded, no class_name.

const RunnableScripts := preload("res://addons/godot_rl/runtime/io/runnable_scripts.gd")
const RLGameStatic := preload("res://addons/godot_rl/runtime/io/game_static.gd")

## The plugin's own scripts (the agent and sensor leaves) declare nothing of the game.
const PLUGIN_FOLDER := "res://addons/godot_rl/"


## The static values of `script`; the path of each script whose copy does not compile is added to `unread`.
static func of(script: Script, unread: PackedStringArray) -> Array:
	return entries_of(script, unread).map(func(entry: RLGameStatic) -> Variant: return entry.value)


## The static values of `script` with the script that declares each and the variable's name, in the order of of().
static func entries_of(script: Script, unread: PackedStringArray) -> Array[RLGameStatic]:
	var entries: Array[RLGameStatic] = []
	for part in game_scripts(script):
		var source := RunnableScripts.runnable(part)
		if source == null:
			unread.append(part.resource_path)
			continue
		var inherited := names_of(part.get_base_script())
		for property_name in names_of(part):
			if inherited.has(property_name):
				continue
			var value: Variant = source.get(property_name)
			for entry: Variant in (value if value is Array else [value]):
				entries.append(RLGameStatic.make(part, property_name, entry))
	return entries


## `script` and the game scripts it extends, a base script's first.
static func game_scripts(script: Script) -> Array[Script]:
	var chain: Array[Script] = []
	var cursor := script
	while cursor != null and not cursor.resource_path.begins_with(PLUGIN_FOLDER):
		chain.append(cursor)
		cursor = cursor.get_base_script()
	chain.reverse()
	return chain


## The names of the static variables of `script` and its bases.
static func names_of(script: Script) -> PackedStringArray:
	var found := PackedStringArray()
	if script == null:
		return found
	for property in script.get_property_list():
		if property["usage"] & PROPERTY_USAGE_SCRIPT_VARIABLE != 0:
			found.append(property["name"])
	return found
