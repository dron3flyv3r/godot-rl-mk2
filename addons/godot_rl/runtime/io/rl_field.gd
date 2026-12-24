# docs: internal
class_name RLField
extends RefCounted
## Twin of GodotRL.Fields.FieldSlot: one typed script field of an action set or parameter set. A
## field without a finite range has low = -INF or high = INF.

const SpecKeys := preload("res://addons/godot_rl/runtime/agents/spec_keys.gd")
const ValueKinds := preload("res://addons/godot_rl/runtime/io/value_kinds.gd")

const BAD_RANGE := &"field.bad_range"

var name: StringName
var label: String
## An object from value_kinds.gd; kind.id is the catalog id.
var kind: RefCounted
var space_discrete := false
## Choices of a discrete field (2 for a bool or toggle).
var choices := 0
var low := -INF
var high := INF
## Flat values.
var size := 1
var offset := 0
## Where this field's bytes start in the action set's mask (a discrete field has one per choice).
var mask_offset := 0
var labels := PackedStringArray()
var choice_values := PackedInt64Array()
## The field's handle has a mask (a choice or a toggle).
var maskable := false
## The field holds an RLActionHandle, which holds the value.
var is_handle := false
## The head id chosen through RLActionSet._rl_head_for(); empty = the default head for the branch kind.
var head: StringName
var default_value: Variant


func set_discrete(kind_id: StringName, labels_: PackedStringArray, values: PackedInt64Array) -> void:
	kind = ValueKinds.find(kind_id)
	space_discrete = true
	choices = labels_.size()
	labels = labels_
	choice_values = values
	size = 1


## Off or on, as an action.
func set_toggle() -> void:
	set_discrete(&"bool", PackedStringArray(["off", "on"]), PackedInt64Array())


func set_continuous(kind_id: StringName, low_: float, high_: float) -> void:
	var value_kind := ValueKinds.find(kind_id)
	kind = value_kind
	size = value_kind.size() if value_kind != null else 1
	low = low_
	high = high_


## A continuous action: the policy's output is scaled into the range, so both ends must be finite. Returns what is
## wrong with the range, or null.
func set_action_range(kind_id: StringName, low_: float, high_: float, path: String) -> RLDiagnostic:
	set_continuous(kind_id, low_, high_)
	if is_finite(low_) and is_finite(high_) and low_ < high_:
		return null
	return RLDiagnostic.make(RLDiagnostic.RLSeverity.ERROR, BAD_RANGE, path,
			"An action's range needs two finite ends with low < high; this one is %s to %s." % [low_, high_])


func mask_size() -> int:
	return choices if space_discrete else 0


## The choice index of a declared value; -1 when it is not one. Without declared values the choices
## are 0 … choices - 1.
func index_of_choice(value: int) -> int:
	if choice_values.is_empty():
		return value if value >= 0 and value < choices else -1
	return choice_values.find(value)


## The action-spec branch (SpecKeys.RLActionBranchKeys keys): name, kind, size, then labels (discrete) or
## low and high (continuous); the head only when the field chose one.
func to_branch() -> Dictionary:
	var branch := {SpecKeys.RLActionBranchKeys.NAME: String(name)}
	if space_discrete:
		branch[SpecKeys.RLActionBranchKeys.KIND] = SpecKeys.RLActionBranchKeys.DISCRETE
		branch[SpecKeys.RLActionBranchKeys.SIZE] = choices
		branch[SpecKeys.RLActionBranchKeys.LABELS] = labels
	else:
		branch[SpecKeys.RLActionBranchKeys.KIND] = SpecKeys.RLActionBranchKeys.CONTINUOUS
		branch[SpecKeys.RLActionBranchKeys.SIZE] = size
		branch[SpecKeys.RLActionBranchKeys.LOW] = low
		branch[SpecKeys.RLActionBranchKeys.HIGH] = high
	if not head.is_empty():
		branch[SpecKeys.RLActionBranchKeys.HEAD] = String(head)
	return branch
