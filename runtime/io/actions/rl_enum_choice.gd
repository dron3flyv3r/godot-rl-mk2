@abstract
class_name RLEnumChoice
extends RLChoiceHandle
## A discrete action field with a mask, read as the game's own enum. Extend it and declare `value` with the enum's type;
## the choices are the enum's members:
##     class MoveChoice:
##         extends RLEnumChoice
##         var value: Move
## It starts as declared (`var value: Move = Move.LEFT`), or as the first member when the enum has no 0.

const EnumHint := preload("res://addons/godot_rl/runtime/io/enum_hint.gd")

## Error: A choice that extends RLEnumChoice does not say which enum it chooses from.
## Fix: Declare its value with the enum's type, for example 'var value: Move'.
const WITHOUT_ENUM := &"schema.enum_choice_without_enum"

const VALUE := &"value"

## Read here and not in _init(): a subclass with an _init() of its own need not call super().
var _has_enum := _read_enum()


func _init() -> void:
	if _has_enum and index_of(get(VALUE)) < 0:
		_rl_set(value_at(0))


func _read_enum() -> bool:
	var script: Script = get_script()
	for property in script.get_script_property_list():
		if property["name"] == VALUE and property["type"] == TYPE_INT and property["hint"] == PROPERTY_HINT_ENUM:
			var members := EnumHint.parse(property["hint_string"])
			_set_choices(members.values.size(), members.labels, members.values)
			return true
	return false


func _rl_describe(field: RLField, path: String) -> RLDiagnostic:
	if not _has_enum:
		return RLDiagnostic.make(RLDiagnostic.Severity.ERROR, WITHOUT_ENUM, path,
				"The choice has no enum: declare its value with the enum's type, e.g. var value: Move.")
	return super(field, path)


func _rl_get() -> Variant:
	return get(VALUE)


func _rl_set(decided: Variant) -> void:
	set(VALUE, decided)
