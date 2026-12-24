@tool
extends RefCounted
## One object per built-in value kind id (float, int, bool, enum, vector2, vector3), the twin of the
## C# ValueKind descriptors. Each encodes a script value to flat floats and back, observes it, reads it
## from plain data, checks it against the field's space and formats it. find() builds its table from the
## classes here built on Kind (no list); a parity test checks that every RLCatalog.VALUE_KINDS id has an
## object here and nothing else does. Preloaded, no class_name.

const OUT_OF_RANGE := &"field.out_of_range"
const BAD_DATA := &"field.bad_data"


class RLKind:
	extends RefCounted
	var id: StringName
	var label: String

	## Flat values one value of this kind takes.
	func size() -> int:
		return 1

	func encode(_value: Variant, _field: RLField, _into: PackedFloat32Array, _offset: int) -> void:
		push_error("value kind %s: encode not implemented" % id)

	func decode(_values: PackedFloat32Array, _offset: int, _field: RLField) -> Variant:
		push_error("value kind %s: decode not implemented" % id)
		return null

	## The value a curriculum entry means: `number` in the field's own units for a one-value kind,
	## `vector`'s components for a wider one.
	func from_number(number_: float, vector: Vector3, field: RLField) -> Variant:
		var flat := PackedFloat32Array()
		flat.resize(size())
		if size() == 1:
			flat[0] = number_
		else:
			for i in mini(size(), 3):
				flat[i] = vector[i]
		return decode(flat, 0, field)

	## Floats the observation form writes: a discrete field is one-hot.
	func observed_size(field: RLField) -> int:
		return field.choices if field.space_discrete else field.size

	## Box: scaled from the range to -1..1 and clamped (raw without a finite range). Discrete: one-hot.
	func observe(value: Variant, field: RLField, into: PackedFloat32Array, offset: int) -> void:
		var flat := _flat(value, field)
		if field.space_discrete:
			for i in field.choices:
				into[offset + i] = 0.0
			var index := int(flat[0])
			if index >= 0 and index < field.choices:
				into[offset + index] = 1.0
			return
		var bounded := is_finite(field.low) and is_finite(field.high) and field.high > field.low
		for i in field.size:
			into[offset + i] = clampf(2.0 * (flat[i] - field.low) / (field.high - field.low) - 1.0, -1.0, 1.0) if bounded else flat[i]

	## Plain data to a value: a Box takes a number (or `size` numbers), a discrete field one of its
	## declared values, its label or a bool. A problem goes to `diagnostics`; the value is then the
	## field's first choice or zeros.
	func from_data(data: Variant, field: RLField, diagnostics: Array[RLDiagnostic]) -> Variant:
		var flat := PackedFloat32Array()
		flat.resize(field.size)
		if field.space_discrete:
			flat[0] = _choice_index_of(data, field, diagnostics)
		else:
			_read_numbers(data, field, flat, diagnostics)
		return decode(flat, 0, field)

	## Box: every component finite and inside the range. Discrete: one of the declared values.
	func check(value: Variant, field: RLField, diagnostics: Array[RLDiagnostic]) -> bool:
		var flat := _flat(value, field)
		if field.space_discrete:
			if flat[0] < 0 or flat[0] >= field.choices:
				diagnostics.append(RLDiagnostic.make(RLDiagnostic.RLSeverity.ERROR, OUT_OF_RANGE, String(field.name),
						"%s: %s is not one of its choices." % [field.label, format(value, field)]))
				return false
			return true
		for v in flat:
			if not is_finite(v) or v < field.low or v > field.high:
				diagnostics.append(RLDiagnostic.make(RLDiagnostic.RLSeverity.ERROR, OUT_OF_RANGE, String(field.name),
						"%s: %s is outside %s … %s." % [field.label, format(value, field), number(field.low), number(field.high)]))
				return false
		return true

	## Discrete: the choice's label. Box: the number, or "(x, y)".
	func format(value: Variant, field: RLField) -> String:
		var flat := _flat(value, field)
		if field.space_discrete:
			var index := int(flat[0])
			return field.labels[index] if index >= 0 and index < field.labels.size() else str(index)
		if field.size == 1:
			return number(flat[0])
		var parts := PackedStringArray()
		for v in flat:
			parts.append(number(v))
		return "(%s)" % ", ".join(parts)

	## Like C#'s "0.####".
	static func number(v: float) -> String:
		if is_inf(v):
			return "∞" if v > 0 else "-∞"
		var rounded := snappedf(v, 0.0001)
		if rounded == roundf(rounded) and absf(rounded) < 1e15:
			return str(int(rounded))
		return String.num(rounded, 4)

	func _flat(value: Variant, field: RLField) -> PackedFloat32Array:
		var flat := PackedFloat32Array()
		flat.resize(field.size)
		encode(value, field, flat, 0)
		return flat

	static func _choice_index_of(data: Variant, field: RLField, diagnostics: Array[RLDiagnostic]) -> int:
		var index := -2
		match typeof(data):
			TYPE_BOOL:
				index = field.index_of_choice(1 if data else 0)
			TYPE_STRING, TYPE_STRING_NAME:
				index = _index_of_label(field, String(data))
			TYPE_INT:
				index = field.index_of_choice(data)
			TYPE_FLOAT when is_finite(data) and floorf(data) == data:
				index = field.index_of_choice(int(data))
		if index == -2:
			diagnostics.append(RLDiagnostic.make(RLDiagnostic.RLSeverity.ERROR, BAD_DATA, String(field.name),
					"%s takes one of its choices, not %s." % [field.label, _describe(data)]))
		elif index < 0:
			diagnostics.append(RLDiagnostic.make(RLDiagnostic.RLSeverity.ERROR, OUT_OF_RANGE, String(field.name),
					"%s: %s is not one of its choices." % [field.label, _describe(data)]))
		return maxi(index, 0)

	static func _index_of_label(field: RLField, label_: String) -> int:
		for i in field.labels.size():
			if field.labels[i].nocasecmp_to(label_) == 0 or field.labels[i].replace(" ", "").to_snake_case() == label_:
				return i
		return -1

	static func _read_numbers(data: Variant, field: RLField, flat: PackedFloat32Array, diagnostics: Array[RLDiagnostic]) -> void:
		if field.size == 1 and typeof(data) in [TYPE_INT, TYPE_FLOAT]:
			flat[0] = float(data)
			return
		var list: Array = []
		match typeof(data):
			TYPE_ARRAY, TYPE_PACKED_FLOAT32_ARRAY, TYPE_PACKED_FLOAT64_ARRAY, TYPE_PACKED_INT32_ARRAY, TYPE_PACKED_INT64_ARRAY:
				list = Array(data)
			TYPE_VECTOR2:
				list = [data.x, data.y]
			TYPE_VECTOR3:
				list = [data.x, data.y, data.z]
		if list.size() == field.size and list.all(func(v: Variant) -> bool: return typeof(v) in [TYPE_INT, TYPE_FLOAT]):
			for i in field.size:
				flat[i] = float(list[i])
			return
		var wanted := "a number" if field.size == 1 else "%d numbers" % field.size
		diagnostics.append(RLDiagnostic.make(RLDiagnostic.RLSeverity.ERROR, BAD_DATA, String(field.name),
				"%s takes %s, not %s." % [field.label, wanted, _describe(data)]))

	static func _describe(data: Variant) -> String:
		match typeof(data):
			TYPE_NIL:
				return "nothing"
			TYPE_STRING, TYPE_STRING_NAME:
				return "\"%s\"" % data
		return str(data)


class RLFloatKind:
	extends RLKind

	func _init() -> void:
		id = &"float"
		label = "Float"

	func encode(value: Variant, _field: RLField, into: PackedFloat32Array, offset: int) -> void:
		into[offset] = float(value)

	func decode(values: PackedFloat32Array, offset: int, _field: RLField) -> Variant:
		return values[offset]


## A Box of one value, or (with a whole-number range) a discrete field whose flat value is the
## choice index and whose value is low + index.
class RLIntKind:
	extends RLKind

	func _init() -> void:
		id = &"int"
		label = "Integer"

	func encode(value: Variant, field: RLField, into: PackedFloat32Array, offset: int) -> void:
		into[offset] = float(field.index_of_choice(int(value))) if field.space_discrete else float(value)

	func from_number(number_: float, _vector: Vector3, _field: RLField) -> Variant:
		return roundi(number_)

	func decode(values: PackedFloat32Array, offset: int, field: RLField) -> Variant:
		if not field.space_discrete:
			return roundi(values[offset])
		var index := clampi(int(values[offset]), 0, maxi(field.choices - 1, 0))
		return field.choice_values[index] if not field.choice_values.is_empty() else index


## Off = 0, on = 1; decodes values from 0.5 up as on. Observed as one value, 0 or 1.
class RLBoolKind:
	extends RLKind

	func _init() -> void:
		id = &"bool"
		label = "Toggle"

	func encode(value: Variant, _field: RLField, into: PackedFloat32Array, offset: int) -> void:
		into[offset] = 1.0 if value else 0.0

	func from_number(number_: float, _vector: Vector3, _field: RLField) -> Variant:
		return number_ >= 0.5

	func decode(values: PackedFloat32Array, offset: int, _field: RLField) -> Variant:
		return values[offset] >= 0.5

	func observed_size(_field: RLField) -> int:
		return 1

	func observe(value: Variant, _field: RLField, into: PackedFloat32Array, offset: int) -> void:
		into[offset] = 1.0 if value else 0.0


## A script enum: the flat value is the choice index; the decoded value is the member's value
## (field.choice_values), so enums with gaps round-trip.
class RLEnumKind:
	extends RLKind

	func _init() -> void:
		id = &"enum"
		label = "Choice"

	func encode(value: Variant, field: RLField, into: PackedFloat32Array, offset: int) -> void:
		var index := field.choice_values.find(int(value)) if not field.choice_values.is_empty() else int(value)
		into[offset] = float(maxi(index, 0))

	func from_number(number_: float, _vector: Vector3, _field: RLField) -> Variant:
		return roundi(number_)

	func decode(values: PackedFloat32Array, offset: int, field: RLField) -> Variant:
		var index := clampi(roundi(values[offset]), 0, maxi(field.choices - 1, 0))
		return field.choice_values[index] if not field.choice_values.is_empty() else index


class RLVector2Kind:
	extends RLKind

	func _init() -> void:
		id = &"vector2"
		label = "Vector2"

	func size() -> int:
		return 2

	func encode(value: Variant, _field: RLField, into: PackedFloat32Array, offset: int) -> void:
		var v: Vector2 = value
		into[offset] = v.x
		into[offset + 1] = v.y

	func decode(values: PackedFloat32Array, offset: int, _field: RLField) -> Variant:
		return Vector2(values[offset], values[offset + 1])


class RLVector3Kind:
	extends RLKind

	func _init() -> void:
		id = &"vector3"
		label = "Vector3"

	func size() -> int:
		return 3

	func encode(value: Variant, _field: RLField, into: PackedFloat32Array, offset: int) -> void:
		var v: Vector3 = value
		into[offset] = v.x
		into[offset + 1] = v.y
		into[offset + 2] = v.z

	func decode(values: PackedFloat32Array, offset: int, _field: RLField) -> Variant:
		return Vector3(values[offset], values[offset + 1], values[offset + 2])


const SCRIPT := "res://addons/godot_rl/runtime/io/value_kinds.gd"

## The kind objects by id: every class of this file built on Kind, found once.
static var _by_id := {}


## The built-in kind with this id; null for an id no kind here has.
static func find(id: StringName) -> RLKind:
	_discover()
	return _by_id.get(id)


## The ids this file has objects for (the parity test compares them with RLCatalog.VALUE_KINDS).
static func ids() -> Array[StringName]:
	_discover()
	var result: Array[StringName] = []
	result.assign(_by_id.keys())
	return result


static func _discover() -> void:
	if not _by_id.is_empty():
		return
	for member: Variant in (load(SCRIPT) as Script).get_script_constant_map().values():
		if member is GDScript and (member as GDScript).get_base_script() == RLKind:
			var kind: RLKind = member.new()
			_by_id[kind.id] = kind
	for catalog_id: StringName in RLCatalog.VALUE_KINDS:
		if not _by_id.has(catalog_id):
			push_error("value_kinds.gd has no object for the catalog's value kind '%s'." % catalog_id)
