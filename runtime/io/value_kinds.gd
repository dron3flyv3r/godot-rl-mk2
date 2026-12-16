extends RefCounted
## One object per built-in value kind id (float, int, bool, enum, vector2, vector3). Each encodes a
## script value to flat floats and back. Ids match RLCatalog.VALUE_KINDS. Preloaded, no class_name.


class Kind:
	extends RefCounted
	var id: StringName

	## Flat values one value of this kind takes.
	func size() -> int:
		return 1

	func encode(_value: Variant, _field: RLField, _into: PackedFloat32Array, _offset: int) -> void:
		push_error("value kind %s: encode not implemented" % id)

	func decode(_values: PackedFloat32Array, _offset: int, _field: RLField) -> Variant:
		push_error("value kind %s: decode not implemented" % id)
		return null


class FloatKind:
	extends Kind

	func _init() -> void:
		id = &"float"

	func encode(value: Variant, _field: RLField, into: PackedFloat32Array, offset: int) -> void:
		into[offset] = float(value)

	func decode(values: PackedFloat32Array, offset: int, _field: RLField) -> Variant:
		return values[offset]


class IntKind:
	extends Kind

	func _init() -> void:
		id = &"int"

	func encode(value: Variant, _field: RLField, into: PackedFloat32Array, offset: int) -> void:
		into[offset] = float(value)

	func decode(values: PackedFloat32Array, offset: int, _field: RLField) -> Variant:
		return roundi(values[offset])


## Off = 0, on = 1; decodes values from 0.5 up as on.
class BoolKind:
	extends Kind

	func _init() -> void:
		id = &"bool"

	func encode(value: Variant, _field: RLField, into: PackedFloat32Array, offset: int) -> void:
		into[offset] = 1.0 if value else 0.0

	func decode(values: PackedFloat32Array, offset: int, _field: RLField) -> Variant:
		return values[offset] >= 0.5


## A script enum: the flat value is the choice index; the decoded value is the member's value
## (field.choice_values), so enums with gaps round-trip.
class EnumKind:
	extends Kind

	func _init() -> void:
		id = &"enum"

	func encode(value: Variant, field: RLField, into: PackedFloat32Array, offset: int) -> void:
		var index := field.choice_values.find(int(value)) if not field.choice_values.is_empty() else int(value)
		into[offset] = float(maxi(index, 0))

	func decode(values: PackedFloat32Array, offset: int, field: RLField) -> Variant:
		var index := clampi(roundi(values[offset]), 0, maxi(field.choices - 1, 0))
		return field.choice_values[index] if not field.choice_values.is_empty() else index


class Vector2Kind:
	extends Kind

	func _init() -> void:
		id = &"vector2"

	func size() -> int:
		return 2

	func encode(value: Variant, _field: RLField, into: PackedFloat32Array, offset: int) -> void:
		var v: Vector2 = value
		into[offset] = v.x
		into[offset + 1] = v.y

	func decode(values: PackedFloat32Array, offset: int, _field: RLField) -> Variant:
		return Vector2(values[offset], values[offset + 1])


class Vector3Kind:
	extends Kind

	func _init() -> void:
		id = &"vector3"

	func size() -> int:
		return 3

	func encode(value: Variant, _field: RLField, into: PackedFloat32Array, offset: int) -> void:
		var v: Vector3 = value
		into[offset] = v.x
		into[offset + 1] = v.y
		into[offset + 2] = v.z

	func decode(values: PackedFloat32Array, offset: int, _field: RLField) -> Variant:
		return Vector3(values[offset], values[offset + 1], values[offset + 2])


static var _by_id := {}


## The built-in kind with this id; null for an unknown id.
static func find(id: StringName) -> Kind:
	if _by_id.is_empty():
		for kind: Kind in [FloatKind.new(), IntKind.new(), BoolKind.new(), EnumKind.new(), Vector2Kind.new(), Vector3Kind.new()]:
			_by_id[kind.id] = kind
	return _by_id.get(id)
