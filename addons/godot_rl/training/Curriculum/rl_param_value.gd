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


## The settings that hold a value of the parameter's own kind (a number for a number field, a Vector3 for a vector field,
## a list of either): the Inspector shows each with the range of the parameter it is set for. The other settings (a
## number of steps, weights) are plain.
@abstract func field_properties() -> Array[StringName]


## `number` (or `vector`, for a vector field) as the field's flat values; the field's value kind says what
## the entry means (Kind.from_number). Problems go to `problems`.
static func flat_of(number: float, vector: Vector3, field: RLField, problems: Array[RLDiagnostic]) -> PackedFloat32Array:
	var flat := PackedFloat32Array()
	flat.resize(field.size)
	field.kind.encode(field.kind.from_data(field.kind.from_number(number, vector, field), field, problems), field, flat, 0)
	return flat
