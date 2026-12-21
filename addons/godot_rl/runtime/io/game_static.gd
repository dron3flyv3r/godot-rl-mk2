@tool
extends RefCounted
## One static value a game's script declares (GameStatics): the script that declares it (declared_by), the variable's name and its
## value; an entry of a static Array is one GameStatic each, under the Array's name. Preloaded, no class_name.

const SCRIPT := "res://addons/godot_rl/runtime/io/game_static.gd"

var declared_by: Script
var name := ""
var value: Variant


static func make(script_: Script, name_: String, value_: Variant) -> RefCounted:
	var made: RefCounted = load(SCRIPT).new()
	made.declared_by = script_
	made.name = name_
	made.value = value_
	return made
