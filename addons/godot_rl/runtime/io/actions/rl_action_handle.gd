@abstract
class_name RLActionHandle
extends RefCounted
## An action field that is an object: it holds its decided value in a typed `value` of its own class and describes
## itself to the schema. RLSchema and RLActionSet know only this class, so a new handle is a new script that extends it.


## Fills in the kind, size, range or choices of `field`, once per action set script. Returns what is wrong with the
## handle (at `path`), or null.
@abstract func _rl_describe(field: RLField, path: String) -> RLDiagnostic


@abstract func _rl_get() -> Variant


@abstract func _rl_set(decided: Variant) -> void


## One byte per choice, 1 = allowed. Read only when _rl_describe() made the field maskable.
func _rl_mask() -> PackedByteArray:
	return PackedByteArray()


func _rl_allow_all() -> void:
	pass
