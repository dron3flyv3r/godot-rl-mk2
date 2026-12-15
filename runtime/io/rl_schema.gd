class_name RLSchema
extends RefCounted
## Twin of GodotRL.Fields.FieldSchema: a script's typed fields, read once per script. For an
## RLActionSet script the schema also reads each field's head from _rl_head_for().


## Result of find_member(): the property that holds a member of the asked type, or a diagnostic.
class RLMember:
	extends RefCounted
	## Empty when none was found.
	var property: StringName
	var diagnostic: RLDiagnostic


static var _cache := {}

var fields: Array[RLField] = []
var diagnostics: Array[RLDiagnostic] = []


## Cached per script.
static func of(script: Script) -> RLSchema:
	if _cache.has(script):
		return _cache[script]
	var schema := RLSchema.new()
	push_error("RLSchema.of: not implemented")
	_cache[script] = schema
	return schema


## Total flat values.
func size() -> int:
	var total := 0
	for field in fields:
		total += field.size
	return total


## The one property of `owner` holding an instance of `base` (an RLActionSet subclass), found by
## scanning the owner's script variables once. Two such properties is a diagnostic
## (schema.ambiguous_member); none is schema.missing_member. How the runtime finds
## `var act := Acts.new()` without registration.
static func find_member(owner: Object, base: Script) -> RLMember:
	push_error("RLSchema.find_member: not implemented")
	return RLMember.new()
