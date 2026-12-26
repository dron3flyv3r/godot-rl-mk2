extends RefCounted
## JSON the C# core reads from a model header. Preloaded, no class_name.


## Godot's JSON reader makes every number a float, and the core reads counts and sizes as integers: whole floats are
## written back as integers, the others with every digit.
static func text_of(value: Variant) -> String:
	return JSON.stringify(_whole_numbers(value), "", false, true)


static func _whole_numbers(value: Variant) -> Variant:
	match typeof(value):
		TYPE_FLOAT:
			return int(value) if value == roundf(value) and absf(value) < 1e15 else value
		TYPE_DICTIONARY:
			var copy := {}
			for key in value:
				copy[key] = _whole_numbers(value[key])
			return copy
		TYPE_ARRAY:
			return (value as Array).map(_whole_numbers)
	return value
