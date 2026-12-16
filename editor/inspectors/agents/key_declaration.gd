@tool
extends RefCounted
## One key an agent script declares as a static var: `static var TO_TARGET := RLObservationKey.vector2(&"to_target", -1, 1)`.
## The editor cannot run a game's non-tool script (its static vars stay empty), so the keys are read from the script's
## own text: the key's kind, the factory that makes it and the arguments written in the call. Preloaded, no class_name.

enum Family { OBSERVATION, REWARD_SOURCE, METRIC }

const KEY_KINDS := {
	&"RLObservationKey": Family.OBSERVATION,
	&"RLRewardSource": Family.REWARD_SOURCE,
	&"RLMetric": Family.METRIC,
}

var variable := ""
var family := Family.OBSERVATION
var factory := ""
var arguments: PackedStringArray = []


## The declarations in `source` (one per line; a call spread over lines is not read), in the order written.
static func read(source: String) -> Array:
	var found := []
	var pattern := RegEx.create_from_string(r"(?m)^\s*static\s+var\s+(\w+)\s*(?::\s*\w+\s*)?:?=\s*(\w+)\.(\w+)\((.*)\)\s*(?:#.*)?$")
	for match in pattern.search_all(source):
		var class_name_ := StringName(match.get_string(2))
		if not KEY_KINDS.has(class_name_):
			continue
		var declaration := new()
		declaration.variable = match.get_string(1)
		declaration.family = KEY_KINDS[class_name_]
		declaration.factory = match.get_string(3)
		declaration.arguments = split_arguments(match.get_string(4))
		found.append(declaration)
	return found


## The arguments of a call as written, split at the commas outside brackets and quotes.
static func split_arguments(text: String) -> PackedStringArray:
	var parts := PackedStringArray()
	var depth := 0
	var quote := ""
	var current := ""
	for character in text:
		if not quote.is_empty():
			if character == quote:
				quote = ""
		elif character == "\"" or character == "'":
			quote = character
		elif character in "([{":
			depth += 1
		elif character in ")]}":
			depth -= 1
		elif character == "," and depth == 0:
			parts.append(current.strip_edges())
			current = ""
			continue
		current += character
	if not current.strip_edges().is_empty():
		parts.append(current.strip_edges())
	return parts
