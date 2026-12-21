@tool
extends RefCounted
## Why a network could not be traced or sized: the code (network.data_branch, layer.bad_input), what is wrong, the
## module path of the failing layer, and the line of the network script that made it. Preloaded, no class_name.

var code: StringName
var message := ""
## The failing layer's module path ("eyes.layers.2"); empty when no layer is to blame.
var path := ""
var file := ""
var line := 0


static func make(code_: StringName, message_: String, path_ := "", file_ := "", line_ := 0) -> RefCounted:
	var problem: RefCounted = load("res://addons/godot_rl/editor/network/network_problem.gd").new()
	problem.code = code_
	problem.message = message_
	problem.path = path_
	problem.file = file_
	problem.line = line_
	return problem


func has_source() -> bool:
	return not file.is_empty() and line > 0
