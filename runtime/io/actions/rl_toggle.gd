class_name RLToggle
extends RLActionHandle
## A two-way action field (off, on) with a mask: forbid_if() turns "on" off for this step.

var value := false
var _allowed := PackedByteArray([1, 1])


func forbid_if(condition: bool) -> void:
	if condition:
		_allowed[1] = 0


func _rl_describe(field: RLField, _path: String) -> RLDiagnostic:
	field.set_toggle()
	field.maskable = true
	return null


func _rl_get() -> Variant:
	return value


func _rl_set(decided: Variant) -> void:
	value = decided


func _rl_mask() -> PackedByteArray:
	return _allowed


func _rl_allow_all() -> void:
	_allowed[1] = 1
