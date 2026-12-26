@tool
extends RefCounted
## The file and line a problem names as its place ("/project/tools/DeadUnits.cs:24"). Preloaded, no class_name.

var file := ""
var line := 0


## Null when the problem names no line of a C# file.
static func of(problem: RLDiagnostic) -> RefCounted:
	var at := problem.path.rfind(":")
	if at < 0 or problem.path.substr(0, at).get_extension() != "cs" or not problem.path.substr(at + 1).is_valid_int():
		return null
	var place: RefCounted = load("res://addons/godot_rl/editor/tools/page/code_place.gd").new()
	place.file = problem.path.substr(0, at)
	place.line = problem.path.substr(at + 1).to_int()
	return place
