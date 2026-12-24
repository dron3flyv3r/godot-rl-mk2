@tool
# docs: internal
class_name RLSchema
extends RefCounted
## Twin of GodotRL.Fields.FieldSchema: a script's typed fields, read once per script. For an
## RLActionSet script the schema also reads each field's head from _rl_head_for().
##
## Two read modes. of() reads action fields: a bool, a typed script enum, a float with @export_range,
## a Vector2 or Vector3 (-1 to 1 without a range hint), or an RLActionHandle, which describes itself.
## of_params() reads parameter fields: every value kind of the catalog as a plain typed var (bool, int,
## float, a script enum, Vector2, Vector3), a range optional (@export_range on an int makes it a choice of its whole values, on a float bounds it;
## "or_less"/"or_greater" open an end). Names starting with "_" are skipped in both.

const EnumHint := preload("res://addons/godot_rl/runtime/io/enum_hint.gd")

## Error: The agent has more than one member holding an action set (or parameter set), so it cannot tell which one is
## meant.
## Fix: Keep one member of that type on the agent (var act := Actions.new()).
const AMBIGUOUS_MEMBER := &"schema.ambiguous_member"
## Error: The agent has no member holding its action set (or parameter set).
## Fix: Declare one, for example 'var act := Actions.new()' where Actions extends RLActionSet.
const MISSING_MEMBER := &"schema.missing_member"
## Error: A field of an action set or parameter script has a type GodotRL cannot use.
## Fix: Use a supported type: for actions a bool, a script enum, a float with @export_range, a Vector2, a Vector3, or
## an action object (RLChoice, RLEnumChoice, RLToggle, RLRange, RLRange2, RLRange3); for parameters a bool,
## int, float, script enum, Vector2 or Vector3.
const UNSUPPORTED_FIELD := &"schema.unsupported_field"
## Error: A float action has no range.
## Fix: Declare the range with @export_range(low, high), or use an RLRange field. Only a Vector2 or
## Vector3 has a range of its own, -1 to 1.
const MISSING_RANGE := &"schema.missing_range"
## Error: An action object of your own (a class that extends RLActionHandle) does not describe itself fully.
## Fix: In _rl_describe(), call field.set_discrete(), set_toggle() or set_action_range() with a kind id of
## RLCatalog.VALUE_KINDS. If you set field.maskable, return one byte per choice from _rl_mask().
const INCOMPLETE_HANDLE := &"schema.incomplete_handle"

## Most whole values an int range may hold (C#'s IntKind.MaxChoices).
const MAX_CHOICES := 65536

## Each axis of a plain vector action without a range hint.
const VECTOR_ACTION_LOW := -1.0
const VECTOR_ACTION_HIGH := 1.0

enum RLMode { ACTIONS, PARAMETERS }


## Result of find_member(): the property that holds a member of the asked type, or a diagnostic.
class RLMember:
	extends RefCounted
	## Empty when none was found.
	var property: StringName
	var diagnostic: RLDiagnostic


static var _cache := {}
static var _param_cache := {}

var fields: Array[RLField] = []
var diagnostics: Array[RLDiagnostic] = []
var _mask_size := 0


## The action fields of `script`. Cached per script.
static func of(script: Script) -> RLSchema:
	if _cache.has(script):
		return _cache[script]
	var schema := RLSchema.new()
	schema._read(script, RLMode.ACTIONS)
	_cache[script] = schema
	return schema


## The parameter fields of `script` (a curriculum's parameter set). Cached per script.
static func of_params(script: Script) -> RLSchema:
	if _param_cache.has(script):
		return _param_cache[script]
	var schema := RLSchema.new()
	schema._read(script, RLMode.PARAMETERS)
	_param_cache[script] = schema
	return schema


## The field named `name`; null when there is none.
func find(name: StringName) -> RLField:
	for field in fields:
		if field.name == name:
			return field
	return null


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
		if diagnostic.severity == RLDiagnostic.RLSeverity.ERROR:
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
	var found := _members_of(owner, base)
	var script: Script = owner.get_script()
	var base_name := _name_of(base)
	var path := _name_of(script) if script != null else str(owner)
	if found.size() == 1:
		member.property = found[0]
	elif found.is_empty():
		member.diagnostic = RLDiagnostic.make(RLDiagnostic.RLSeverity.ERROR, MISSING_MEMBER, path,
				"No member holds a %s. Declare one, e.g. var act := MyActions.new()." % base_name)
	else:
		member.diagnostic = RLDiagnostic.make(RLDiagnostic.RLSeverity.ERROR, AMBIGUOUS_MEMBER, path,
				"Members %s all hold a %s; keep one." % [", ".join(found), base_name])
	return member


## Every property of `owner` holding an instance of `base`, in declaration order (parameter sets may
## be many). Empty when there is none.
static func find_members(owner: Object, base: Script) -> Array[RLMember]:
	var members: Array[RLMember] = []
	for property in _members_of(owner, base):
		var member := RLMember.new()
		member.property = property
		members.append(member)
	return members


static func _members_of(owner: Object, base: Script) -> PackedStringArray:
	var found := PackedStringArray()
	var script: Script = owner.get_script()
	if script == null:
		return found
	for property in script.get_script_property_list():
		if property["usage"] & PROPERTY_USAGE_SCRIPT_VARIABLE == 0:
			continue
		var value: Variant = owner.get(property["name"])
		if value is Object and _extends(value.get_script(), base):
			found.append(property["name"])
	return found


static func _extends(script: Script, base: Script) -> bool:
	while script != null:
		if script == base:
			return true
		script = script.get_base_script()
	return false


static func _name_of(script: Script) -> String:
	var global := script.get_global_name()
	return String(global) if not global.is_empty() else script.resource_path.get_file()


func _read(script: Script, mode: RLMode) -> void:
	var sample: Object = script.new() if _can_sample(script) else null
	var path := _name_of(script)
	for property in script.get_script_property_list():
		var name: StringName = property["name"]
		if property["usage"] & PROPERTY_USAGE_SCRIPT_VARIABLE == 0 or String(name).begins_with("_"):
			continue
		var value: Variant = sample.get(name) if sample != null else null
		var field_path := "%s.%s" % [path, name]
		var field := _field_of(property, value, field_path) if mode == RLMode.ACTIONS else _param_field_of(property, value, field_path)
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


## A script is sampled to read its declared values. The editor reports can_instantiate() false for every script that is not
## @tool, yet new() works there (a game's action set or parameter script is read in the Inspector).
static func _can_sample(script: Script) -> bool:
	return script.can_instantiate() or (Engine.is_editor_hint() and not script.is_abstract())


func _field_of(property: Dictionary, value: Variant, path: String) -> RLField:
	var field := RLField.new()
	field.name = property["name"]
	field.label = String(field.name).capitalize()
	var problem: RLDiagnostic = null
	match property["type"]:
		TYPE_BOOL:
			field.set_toggle()
		TYPE_INT when property["hint"] == PROPERTY_HINT_ENUM:
			_enum(field, property["hint_string"])
		TYPE_FLOAT when property["hint"] == PROPERTY_HINT_RANGE:
			problem = _action_range(field, &"float", property, path)
		TYPE_FLOAT:
			return _refuse(MISSING_RANGE, path, "A float action needs a range: @export_range(low, high).")
		TYPE_VECTOR2:
			problem = _action_range(field, &"vector2", property, path)
		TYPE_VECTOR3:
			problem = _action_range(field, &"vector3", property, path)
		TYPE_OBJECT when value is RLActionHandle:
			var handle: RLActionHandle = value
			problem = _describe(handle, field, path)
			field.is_handle = true
		_:
			return _refuse(UNSUPPORTED_FIELD, path,
					"Not an action field: use a bool, a script enum, a float with @export_range, a Vector2, a Vector3 " +
					"or an action object such as RLChoice.")
	if problem != null:
		diagnostics.append(problem)
		return null
	field.default_value = value
	return field


static func _describe(handle: RLActionHandle, field: RLField, path: String) -> RLDiagnostic:
	var problem := handle._rl_describe(field, path)
	if problem != null:
		return problem
	if field.kind == null:
		return RLDiagnostic.make(RLDiagnostic.RLSeverity.ERROR, INCOMPLETE_HANDLE, path,
				"_rl_describe() gave the field no value kind of the catalog.")
	var mask_bytes := handle._rl_mask().size()
	if field.maskable and mask_bytes != field.mask_size():
		return RLDiagnostic.make(RLDiagnostic.RLSeverity.ERROR, INCOMPLETE_HANDLE, path,
				"_rl_mask() gives %d bytes for a maskable field of %d choices." % [mask_bytes, field.mask_size()])
	return null


## The ends of a range hint as written: "or_less" and "or_greater" only open the Inspector's slider, an action stays
## inside them.
static func _action_range(field: RLField, kind_id: StringName, property: Dictionary, path: String) -> RLDiagnostic:
	if property["hint"] != PROPERTY_HINT_RANGE:
		return field.set_action_range(kind_id, VECTOR_ACTION_LOW, VECTOR_ACTION_HIGH, path)
	var bounds := _declared_ends(property["hint_string"])
	return field.set_action_range(kind_id, bounds[0], bounds[1], path)


## A parameter field: every catalog value kind as a plain typed var; a range is optional.
func _param_field_of(property: Dictionary, value: Variant, path: String) -> RLField:
	var field := RLField.new()
	field.name = property["name"]
	field.label = String(field.name).capitalize()
	var ranged: bool = property["hint"] == PROPERTY_HINT_RANGE
	match property["type"]:
		TYPE_BOOL:
			field.set_discrete(&"bool", PackedStringArray(["false", "true"]), PackedInt64Array([0, 1]))
		TYPE_INT when property["hint"] == PROPERTY_HINT_ENUM:
			_enum(field, String(property["hint_string"]))
		TYPE_INT when ranged:
			var bounds := _range_of(String(property["hint_string"]))
			var low := bounds[0]
			var high := bounds[1]
			if not is_finite(low) or not is_finite(high) or floorf(low) != low or floorf(high) != high or low > high \
					or high - low + 1 > MAX_CHOICES:
				return _refuse(RLField.BAD_RANGE, path,
						"@export_range on an int needs whole, closed ends with low ≤ high and at most %d values." % MAX_CHOICES)
			var labels := PackedStringArray()
			var values := PackedInt64Array()
			for v in range(int(low), int(high) + 1):
				labels.append(str(v))
				values.append(v)
			field.set_discrete(&"int", labels, values)
		TYPE_INT:
			field.set_continuous(&"int", -INF, INF)
		TYPE_FLOAT:
			var bounds := _range_of(String(property["hint_string"])) if ranged else PackedFloat64Array([-INF, INF])
			if bounds[0] >= bounds[1]:
				return _refuse(RLField.BAD_RANGE, path, "@export_range needs low < high.")
			field.set_continuous(&"float", bounds[0], bounds[1])
		TYPE_VECTOR2:
			field.set_continuous(&"vector2", -INF, INF)
		TYPE_VECTOR3:
			field.set_continuous(&"vector3", -INF, INF)
		_:
			return _refuse(UNSUPPORTED_FIELD, path,
					"Not a parameter field: use a bool, an int, a float, a script enum, a Vector2 or a Vector3.")
	if field.kind == null:
		return _refuse(UNSUPPORTED_FIELD, path, "The catalog has no value kind for this field.")
	field.default_value = value
	return field


## "low,high[,step][,or_less][,or_greater]" -> [low, high]; "or_less" opens the low end, "or_greater"
## the high one.
static func _range_of(hint: String) -> PackedFloat64Array:
	var bounds := _declared_ends(hint)
	var parts := _hint_parts(hint)
	if parts.has("or_less"):
		bounds[0] = -INF
	if parts.has("or_greater"):
		bounds[1] = INF
	return bounds


static func _declared_ends(hint: String) -> PackedFloat64Array:
	var parts := _hint_parts(hint)
	var low := float(parts[0]) if parts.size() > 0 else -INF
	var high := float(parts[1]) if parts.size() > 1 else INF
	return PackedFloat64Array([low, high])


static func _hint_parts(hint: String) -> PackedStringArray:
	var parts := PackedStringArray()
	for part in hint.split(",", false):
		parts.append(part.strip_edges())
	return parts


static func _enum(field: RLField, hint: String) -> void:
	var members := EnumHint.parse(hint)
	field.set_discrete(&"enum", members.labels, members.values)


func _refuse(code: StringName, path: String, message: String) -> RLField:
	diagnostics.append(RLDiagnostic.make(RLDiagnostic.RLSeverity.ERROR, code, path, message))
	return null
