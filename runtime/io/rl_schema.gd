class_name RLSchema
extends RefCounted
## Twin of GodotRL.Fields.FieldSchema: a script's typed fields, read once per script. For an
## RLActionSet script the schema also reads each field's head from _rl_head_for().
##
## Fields: a bool, a typed script enum, a float with @export_range, an RLChoice, RLToggle or RLRange
## handle. Names starting with "_" are skipped.

const ValueKinds := preload("res://addons/godot_rl/runtime/io/value_kinds.gd")

const AMBIGUOUS_MEMBER := &"schema.ambiguous_member"
const MISSING_MEMBER := &"schema.missing_member"
const UNSUPPORTED_FIELD := &"schema.unsupported_field"
const MISSING_RANGE := &"schema.missing_range"


## Result of find_member(): the property that holds a member of the asked type, or a diagnostic.
class RLMember:
	extends RefCounted
	## Empty when none was found.
	var property: StringName
	var diagnostic: RLDiagnostic


static var _cache := {}

var fields: Array[RLField] = []
var diagnostics: Array[RLDiagnostic] = []
var _mask_size := 0


## Cached per script.
static func of(script: Script) -> RLSchema:
	if _cache.has(script):
		return _cache[script]
	var schema := RLSchema.new()
	schema._read(script)
	_cache[script] = schema
	return schema


## Total flat values.
func size() -> int:
	var total := 0
	for field in fields:
		total += field.size
	return total


## Mask bytes: one per choice of every discrete field.
func mask_size() -> int:
	return _mask_size


func has_errors() -> bool:
	for diagnostic in diagnostics:
		if diagnostic.severity == RLDiagnostic.Severity.ERROR:
			return true
	return false


## The action spec's branches, one per field.
func branches() -> Array[Dictionary]:
	var result: Array[Dictionary] = []
	for field in fields:
		result.append(field.to_branch())
	return result


## The one property of `owner` holding an instance of `base` (an RLActionSet subclass), found by
## scanning the owner's script variables once. Two such properties is a diagnostic
## (schema.ambiguous_member); none is schema.missing_member. How the runtime finds
## `var act := Acts.new()` without registration.
static func find_member(owner: Object, base: Script) -> RLMember:
	var member := RLMember.new()
	var found := PackedStringArray()
	var script: Script = owner.get_script()
	if script != null:
		for property in script.get_script_property_list():
			if property["usage"] & PROPERTY_USAGE_SCRIPT_VARIABLE == 0:
				continue
			var value: Variant = owner.get(property["name"])
			if value is Object and _extends(value.get_script(), base):
				found.append(property["name"])
	var base_name := _name_of(base)
	var path := _name_of(script) if script != null else str(owner)
	if found.size() == 1:
		member.property = found[0]
	elif found.is_empty():
		member.diagnostic = RLDiagnostic.make(RLDiagnostic.Severity.ERROR, MISSING_MEMBER, path,
				"No member holds a %s. Declare one, e.g. var act := MyActions.new()." % base_name)
	else:
		member.diagnostic = RLDiagnostic.make(RLDiagnostic.Severity.ERROR, AMBIGUOUS_MEMBER, path,
				"Members %s all hold a %s; keep one." % [", ".join(found), base_name])
	return member


static func _extends(script: Script, base: Script) -> bool:
	while script != null:
		if script == base:
			return true
		script = script.get_base_script()
	return false


static func _name_of(script: Script) -> String:
	var global := script.get_global_name()
	return String(global) if not global.is_empty() else script.resource_path.get_file()


func _read(script: Script) -> void:
	var sample: Object = script.new() if script.can_instantiate() else null
	var path := _name_of(script)
	for property in script.get_script_property_list():
		var name: StringName = property["name"]
		if property["usage"] & PROPERTY_USAGE_SCRIPT_VARIABLE == 0 or String(name).begins_with("_"):
			continue
		var field := _field_of(property, sample.get(name) if sample != null else null, "%s.%s" % [path, name])
		if field == null:
			continue
		if sample is RLActionSet:
			var head_script: Script = sample._rl_head_for(name)
			if head_script != null:
				field.head = head_script.new().id()
		field.offset = size()
		field.mask_offset = _mask_size
		_mask_size += field.mask_size()
		fields.append(field)


func _field_of(property: Dictionary, value: Variant, path: String) -> RLField:
	var field := RLField.new()
	field.name = property["name"]
	field.label = String(field.name).capitalize()
	match property["type"]:
		TYPE_BOOL:
			_discrete(field, &"bool", PackedStringArray(["off", "on"]), PackedInt64Array())
		TYPE_INT when property["hint"] == PROPERTY_HINT_ENUM:
			var labels := PackedStringArray()
			var values := PackedInt64Array()
			for entry: String in String(property["hint_string"]).split(","):
				var parts := entry.split(":")
				labels.append(parts[0].to_snake_case())
				values.append(int(parts[1]) if parts.size() > 1 else values.size())
			_discrete(field, &"enum", labels, values)
		TYPE_FLOAT when property["hint"] == PROPERTY_HINT_RANGE:
			var bounds := String(property["hint_string"]).split(",")
			_continuous(field, &"float", 1, float(bounds[0]), float(bounds[1]))
		TYPE_FLOAT:
			return _refuse(MISSING_RANGE, path, "A float action needs a range: @export_range(low, high).")
		TYPE_OBJECT when value is RLChoice:
			var choice: RLChoice = value
			_discrete(field, &"enum", choice.labels, choice.values)
			field.choices = choice.count
			field.maskable = true
			field.is_handle = true
		TYPE_OBJECT when value is RLToggle:
			_discrete(field, &"bool", PackedStringArray(["off", "on"]), PackedInt64Array())
			field.maskable = true
			field.is_handle = true
		TYPE_OBJECT when value is RLRange:
			var range_handle: RLRange = value
			_continuous(field, range_handle.kind_id, range_handle.value_size(), range_handle.low, range_handle.high)
			field.is_handle = true
		_:
			return _refuse(UNSUPPORTED_FIELD, path,
					"Not an action field: use a bool, a script enum, a float with @export_range, RLChoice, RLToggle or RLRange.")
	field.default_value = value
	return field


func _discrete(field: RLField, kind_id: StringName, labels: PackedStringArray, values: PackedInt64Array) -> void:
	field.kind = ValueKinds.find(kind_id)
	field.space_discrete = true
	field.choices = labels.size()
	field.labels = labels
	field.choice_values = values
	field.size = 1


func _continuous(field: RLField, kind_id: StringName, size_: int, low: float, high: float) -> void:
	field.kind = ValueKinds.find(kind_id)
	field.size = size_
	field.low = low
	field.high = high


func _refuse(code: StringName, path: String, message: String) -> RLField:
	diagnostics.append(RLDiagnostic.make(RLDiagnostic.Severity.ERROR, code, path, message))
	return null
