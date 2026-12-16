class_name RLField
extends RefCounted
## Twin of GodotRL.Fields.FieldSlot: one typed script field of an action set or parameter set. A
## field without a finite range has low = -INF or high = INF.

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


## The action-spec branch: {"name", "kind", "size", "low", "high", "labels", "head"}; "head" only when
## the field chose one.
func to_branch() -> Dictionary:
	var branch := {"name": String(name)}
	if space_discrete:
		branch["kind"] = "discrete"
		branch["size"] = choices
		branch["labels"] = labels
	else:
		branch["kind"] = "continuous"
		branch["size"] = size
		branch["low"] = low
		branch["high"] = high
	if not head.is_empty():
		branch["head"] = String(head)
	return branch
