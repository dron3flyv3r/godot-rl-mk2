class_name RLActionLayout
extends RefCounted
## Twin of GodotRL.Actions.ActionLayout: per branch, its head kernel and the offsets of its values,
## mask bytes and parameters in the flat rows.

class Slot:
	extends RefCounted
	var branch: RLActionBranch
	var kernel: RLHeadKernel
	var value := 0
	var value_size := 0
	var mask := 0
	var mask_size := 0
	var params := 0
	var param_size := 0

var slots: Array[Slot] = []
var value_size := 0
var mask_size := 0
var parameter_size := 0


## Diagnostics for unknown heads (head.unknown) name the head id and the known ones.
static func build(branches: Array[RLActionBranch], diagnostics: Array[RLDiagnostic] = []) -> RLActionLayout:
	push_error("RLActionLayout.build: not implemented")
	return null
