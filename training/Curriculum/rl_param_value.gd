@tool
@abstract
class_name RLParamValue
extends Resource
## How one parameter is drawn for each episode. Numbers are in the field's own units: a declared enum or
## int value, 0 or 1 for a bool. A vector field reads the vector properties (x and y for a Vector2).
## Each kind names the C# distribution kind (RLCatalog.PARAM_DISTRIBUTIONS) that reads its arguments; a
## new kind is a subclass here and a ParamDistributionKind in C#.

const ValueKinds := preload("res://addons/godot_rl/runtime/io/value_kinds.gd")


## The C# distribution kind id.
@abstract func kind() -> StringName


## The arguments the kind reads, by key: flat values as PackedFloat32Array (choice indices for a discrete
## field), weights as PackedFloat64Array, counts as int. Problems go to `problems`.
@abstract func args(field: RLField, problems: Array[RLDiagnostic]) -> Dictionary


## What this draws, for the Inspector and run details.
@abstract func describe() -> String


## `number` (or `vector`, for a vector field) as the field's flat values.
static func flat_of(number: float, vector: Vector3, field: RLField, problems: Array[RLDiagnostic]) -> PackedFloat32Array:
	var data: Variant = number
	if field.size == 2:
		data = Vector2(vector.x, vector.y)
	elif field.size == 3:
		data = vector
	elif field.kind.id == &"int" or field.kind.id == &"enum":
		data = int(round(number))
	elif field.kind.id == &"bool":
		data = number >= 0.5
	var flat := PackedFloat32Array()
	flat.resize(field.size)
	field.kind.encode(field.kind.from_data(data, field, problems), field, flat, 0)
	return flat
