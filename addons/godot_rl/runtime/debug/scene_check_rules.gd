@tool
extends RefCounted
## The scene check's rules: the project's global classes that extend RLSceneCheckRule, a fresh one of each per check,
## by order(). Preloaded, no class_name.

const GlobalClasses := preload("res://addons/godot_rl/runtime/global_classes.gd")


static func create_all() -> Array[RLSceneCheckRule]:
	var rules: Array[RLSceneCheckRule] = []
	for script in GlobalClasses.extending(&"RLSceneCheckRule"):
		rules.append(script.new())
	rules.sort_custom(func(a: RLSceneCheckRule, b: RLSceneCheckRule) -> bool: return a.order() < b.order())
	return rules
