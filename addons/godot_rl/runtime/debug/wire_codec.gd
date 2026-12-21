@tool
extends RefCounted
## Turns a record into the Array the debugger channel carries, and back. A record is a script object whose data is
## its script variables (those not starting with "_"), in the order its script lists them. A field holding a record
## is encoded in place (it must start non-null), a typed Array of records element by element; every other value
## travels as it is, arrays and dictionaries as copies. The field list of a script is read once. Preloaded, no class_name.

static var _fields := {}


static func encode(record: Object) -> Array:
	var data := []
	for field in fields_of(record.get_script()):
		data.append(_encoded(record.get(field)))
	return data


## Fills `record` from `data`; false (the record left partly filled) when the data does not fit its fields.
static func decode(record: Object, data: Array) -> bool:
	var fields := fields_of(record.get_script())
	if data.size() != fields.size():
		return false
	for i in fields.size():
		var current: Variant = record.get(fields[i])
		var value: Variant = _decoded(current, data[i])
		if value == null and data[i] != null:
			return false
		if current is Object and current != null:
			continue
		record.set(fields[i], value)
	return true


## The record fields of a script: its script variables not starting with "_".
static func fields_of(script: Script) -> PackedStringArray:
	if _fields.has(script):
		return _fields[script]
	var fields := PackedStringArray()
	for property in script.get_script_property_list():
		var name: String = property["name"]
		if property["usage"] & PROPERTY_USAGE_SCRIPT_VARIABLE and not name.begins_with("_"):
			fields.append(name)
	_fields[script] = fields
	return fields


static func _encoded(value: Variant) -> Variant:
	if value is Object and value != null and value.get_script() != null:
		return encode(value)
	if value is Array and value.get_typed_script() != null:
		var items := []
		for item in value:
			items.append(encode(item))
		return items
	return _snapshot(value)


## A copy of a value GDScript shares by reference (an Array, a Dictionary, a packed array): the wire data stays as it was
## sent while the record changes afterwards, as the remote debugger encodes it later on a thread of its own.
static func _snapshot(value: Variant) -> Variant:
	var type := typeof(value)
	if type == TYPE_ARRAY or type == TYPE_DICTIONARY:
		return value.duplicate(true)
	if type >= TYPE_PACKED_BYTE_ARRAY and type < TYPE_MAX:
		return value.duplicate()
	return value


## The decoded value for a field whose current value is `current`; null when `data` does not fit it.
static func _decoded(current: Variant, data: Variant) -> Variant:
	if current is Object and current != null and current.get_script() != null:
		return current if data is Array and decode(current, data) else null
	if current is Array:
		if not data is Array:
			return null
		var typed: Array = current.duplicate()
		typed.clear()
		var script: Script = current.get_typed_script()
		if script == null:
			typed.assign(data)
			return typed
		for item in data:
			var record: Object = script.new()
			if not item is Array or not decode(record, item):
				return null
			typed.append(record)
		return typed
	if current != null and typeof(current) != typeof(data) and not (current is float and data is int):
		return null
	return data
