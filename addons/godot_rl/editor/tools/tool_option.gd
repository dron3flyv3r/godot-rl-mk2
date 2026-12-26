@tool
extends RefCounted
## One option of an open tool: what its control shows and allows. Preloaded, no class_name.

const Keys := preload("res://addons/godot_rl/editor/tools/tool_bridge_keys.gd")
const RLToolCandidate := preload("res://addons/godot_rl/editor/tools/tool_candidate.gd")

var name := ""
var label := ""
var help := ""
## Which RLToolOptionField shows it.
var control := &""
## Null when it has no value.
var value: Variant
## Null without a limit.
var min_value: Variant
var max_value: Variant
var is_whole := false
var is_optional := false
## What can be chosen, for a choice.
var candidates: Array[RLToolCandidate] = []


static func of(form: Dictionary) -> RefCounted:
	var option: RefCounted = load("res://addons/godot_rl/editor/tools/tool_option.gd").new()
	option.name = form[Keys.RLPage.NAME]
	option.label = form.get(Keys.RLPage.LABEL, option.name)
	option.help = form.get(Keys.RLPage.HELP, "")
	option.control = StringName(form[Keys.RLPage.CONTROL])
	option.value = form.get(Keys.RLPage.VALUE)
	option.min_value = form.get(Keys.RLPage.MIN)
	option.max_value = form.get(Keys.RLPage.MAX)
	option.is_whole = form.get(Keys.RLPage.IS_WHOLE, false)
	option.is_optional = form.get(Keys.RLPage.IS_OPTIONAL, false)
	option.candidates.assign(form.get(Keys.RLPage.CANDIDATES, []).map(RLToolCandidate.of))
	return option


## Whether one control can go on showing the option after it was `other`: only the value and what can be chosen differ.
func has_control_of(other: RefCounted) -> bool:
	return name == other.name and label == other.label and help == other.help and control == other.control \
			and min_value == other.min_value and max_value == other.max_value and is_whole == other.is_whole and is_optional == other.is_optional
