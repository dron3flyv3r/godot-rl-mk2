class_name RLField
extends RefCounted
## Twin of GodotRL.Fields.FieldSlot: one typed script field of an action set or parameter set.

var name: StringName
var label: String
## An object from value_kinds.gd; kind.id is the catalog id.
var kind: RefCounted
var space_discrete := false
var low := -INF
var high := INF
## Flat values.
var size := 1
var offset := 0
var labels := PackedStringArray()
var choice_values := PackedInt64Array()
## An RLChoice / RLToggle handle (masks); an RLRange handle is continuous and not maskable.
var maskable := false
## The head id chosen through RLActionSet._rl_head_for(); empty = the default head for the branch kind.
var head: StringName
var default_value: Variant
