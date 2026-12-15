extends RefCounted
## One object per built-in value kind id (float, int, bool, enum, vector2, vector3). Each encodes a
## script value to flat floats and back. Ids match RLCatalog.VALUE_KINDS. Preloaded, no class_name.


class Kind:
	extends RefCounted
	var id: StringName

	func encode(_value: Variant, _field: RLField, _into: PackedFloat32Array, _offset: int) -> void:
		push_error("value kind %s: encode not implemented" % id)

	func decode(_values: PackedFloat32Array, _offset: int, _field: RLField) -> Variant:
		push_error("value kind %s: decode not implemented" % id)
		return null


static func find(_id: StringName) -> Kind:
	push_error("value_kinds.find: not implemented")
	return null
