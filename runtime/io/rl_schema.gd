class_name RLSchema
extends RefCounted
## Twin of GodotRL.Fields.FieldSchema: a script's typed fields, read once per script.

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
