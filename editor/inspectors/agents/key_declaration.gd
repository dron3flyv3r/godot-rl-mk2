@tool
extends RefCounted
## One value a script declares as a static var with a call on a class: `static var TO_TARGET :=
## RLObservationKey.vector2(&"to_target", -1, 1)`. The editor does not run a game's non-tool script (its static vars
## stay empty), so the declarations are read from the script's own text and their calls evaluated
## (constant_expression.gd); what the call gives says what kind of key it is. Preloaded, no class_name.

const DECLARATION := r"(?m)^\s*static\s+var\s+(\w+)\s*(?::\s*\w+\s*)?:?=\s*(\w+\.\w+\(.*\))\s*(?:#.*)?$"

var variable := ""
## The call as written: `RLObservationKey.vector2(&"to_target", -1, 1)`.
var call_text := ""


## The declarations in `source` (one per line; a call spread over lines is not read), in the order written.
static func read(source: String) -> Array:
	var found := []
	for match in RegEx.create_from_string(DECLARATION).search_all(source):
		var declaration := new()
		declaration.variable = match.get_string(1)
		declaration.call_text = match.get_string(2)
		found.append(declaration)
	return found
