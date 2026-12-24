# docs: internal
class_name RLActionLayout
extends RefCounted
## Twin of GodotRL.Actions.ActionLayout: per branch, its head kernel and the offsets of its values,
## mask bytes, parameters and preview values in the flat rows. Sizes come from each kernel.

const HeadKernels := preload("res://addons/godot_rl/runtime/inference/head_kernels.gd")

## The same code as GodotRL.Actions.ActionSpec.NoHead.
const NO_HEAD := &"actions.no_head"

class RLSlot:
	extends RefCounted
	var branch: RLActionBranch
	var kernel: RLHeadKernel
	var value := 0
	var value_size := 0
	var mask := 0
	var mask_size := 0
	var params := 0
	var param_size := 0
	var preview := 0
	var preview_size := 0

var slots: Array[RLSlot] = []
var value_size := 0
var mask_size := 0
var parameter_size := 0
var preview_size := 0


## Diagnostics for unknown heads (actions.no_head) name the head id and the known ones.
static func build(branches: Array[RLActionBranch], diagnostics: Array[RLDiagnostic] = []) -> RLActionLayout:
	var layout := RLActionLayout.new()
	for branch in branches:
		var kernel := HeadKernels.create(branch.head, branch)
		if kernel == null:
			diagnostics.append(RLDiagnostic.make(RLDiagnostic.RLSeverity.ERROR, NO_HEAD, "actions.%s" % branch.name,
					"No GDScript head kernel has the id '%s' (known: %s)." % [branch.head, ", ".join(HeadKernels.ids())]))
			return null
		layout._add(branch, kernel)
	return layout


func _add(branch: RLActionBranch, kernel: RLHeadKernel) -> void:
	var slot := RLSlot.new()
	slot.branch = branch
	slot.kernel = kernel
	slot.value = value_size
	slot.value_size = kernel.value_size()
	slot.mask = mask_size
	slot.mask_size = kernel.mask_size()
	slot.params = parameter_size
	slot.param_size = kernel.parameter_size()
	slot.preview = preview_size
	slot.preview_size = kernel.preview_size()
	value_size += slot.value_size
	mask_size += slot.mask_size
	parameter_size += slot.param_size
	preview_size += slot.preview_size
	slots.append(slot)
