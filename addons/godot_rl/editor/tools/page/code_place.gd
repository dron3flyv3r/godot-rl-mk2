@tool
extends RefCounted
## The file and line a problem names as its place ("/project/tools/DeadUnits.cs:24"). Preloaded, no class_name.

const PLACE := "The error is in %s, line %d."
const PLACE_FROM := "The error is in %s, line %d (%s)."
const OPEN := "Open %s"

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


## Where the error is, as the page says it. `source` is where the tool comes from; empty for the plugin's own.
func sentence(source := "") -> String:
	var name := file.get_file()
	return PLACE % [name, line] if source.is_empty() else PLACE_FROM % [name, line, source]


## The text of the button that opens it.
func open_label() -> String:
	return OPEN % file.get_file()
