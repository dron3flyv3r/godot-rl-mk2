class_name RLField
extends RefCounted
## Twin of GodotRL.Fields.FieldSlot: one typed script field of an action set or parameter set. A
## field without a finite range has low = -INF or high = INF.

const SpecKeys := preload("res://addons/godot_rl/runtime/agents/spec_keys.gd")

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
## An RLChoice / RLToggle handle (masks); an RLRange handle is continuous and not maskable.
var maskable := false
## The field holds a handle object (RLChoice, RLToggle, RLRange); its value lives in handle.value.
var is_handle := false
## The head id chosen through RLActionSet._rl_head_for(); empty = the default head for the branch kind.
var head: StringName
var default_value: Variant


func mask_size() -> int:
	return choices if space_discrete else 0


## The choice index of a declared value; -1 when it is not one. Without declared values the choices
## are 0 … choices - 1.
func index_of_choice(value: int) -> int:
	if choice_values.is_empty():
		return value if value >= 0 and value < choices else -1
	return choice_values.find(value)


## The action-spec branch (SpecKeys.ActionBranch keys): name, kind, size, then labels (discrete) or
## low and high (continuous); the head only when the field chose one.
func to_branch() -> Dictionary:
	var branch := {SpecKeys.ActionBranch.NAME: String(name)}
	if space_discrete:
		branch[SpecKeys.ActionBranch.KIND] = SpecKeys.ActionBranch.DISCRETE
		branch[SpecKeys.ActionBranch.SIZE] = choices
		branch[SpecKeys.ActionBranch.LABELS] = labels
	else:
		branch[SpecKeys.ActionBranch.KIND] = SpecKeys.ActionBranch.CONTINUOUS
		branch[SpecKeys.ActionBranch.SIZE] = size
		branch[SpecKeys.ActionBranch.LOW] = low
		branch[SpecKeys.ActionBranch.HIGH] = high
	if not head.is_empty():
		branch[SpecKeys.ActionBranch.HEAD] = String(head)
	return branch
