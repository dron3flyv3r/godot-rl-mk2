@tool
@abstract
class_name RLParamValue
extends Resource
## How one parameter is drawn for each episode: the base of RLParamConstant, RLParamRange, RLParamChoice and
## RLParamRamp. Numbers are in the parameter's own units (an enum or int by its value, a bool as 0 or 1).
## Extend it to draw values your own way.
##
## Each kind names the C# distribution kind that reads its arguments: a new kind is a subclass here and a
## ParamDistributionKind with the same id in C#.

const ValueKinds := preload("res://addons/godot_rl/runtime/io/value_kinds.gd")


## The id of the C# distribution kind that draws this value.
@abstract func kind() -> StringName


## The numbers the C# kind reads, by key. Turn a value into the parameter's form with flat_of(); add what is
## wrong to `problems`.
##
## Flat values travel as PackedFloat32Array (choice indices for a discrete field), weights as
## PackedFloat64Array, counts as int.
@abstract func args(field: RLField, problems: Array[RLDiagnostic]) -> Dictionary


## What this draws, in a few words.
@abstract func describe() -> String


## The names of the settings that hold a value of the parameter (not a number of steps or a weight): the
## Inspector limits these to the parameter's range.
@abstract func field_properties() -> Array[StringName]


## `number` (or `vector`, for a vector parameter) in the form args() returns; a value the parameter cannot
## take is added to `problems`.
##
## The field's value kind says what the entry means (Kind.from_number).
static func flat_of(number: float, vector: Vector3, field: RLField, problems: Array[RLDiagnostic]) -> PackedFloat32Array:
	var flat := PackedFloat32Array()
	flat.resize(field.size)
	field.kind.encode(field.kind.from_data(field.kind.from_number(number, vector, field), field, problems), field, flat, 0)
	return flat
