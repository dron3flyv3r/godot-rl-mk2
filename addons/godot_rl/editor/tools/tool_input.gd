@tool
extends RefCounted
## One input of an open tool the user can choose: what there is and what is chosen. Preloaded, no class_name.

const Keys := preload("res://addons/godot_rl/editor/tools/tool_bridge_keys.gd")
const RLToolCandidate := preload("res://addons/godot_rl/editor/tools/tool_candidate.gd")

var name := ""
var label := ""
## The id of its input kind (GodotRL.Tools.ToolInputKind), which an RLToolInputMaker answers to.
var kind := &""
## Whether several can be chosen.
var is_list := false
var candidates: Array[RLToolCandidate] = []
## The keys of the chosen candidates.
var chosen := PackedStringArray()


static func of(form: Dictionary) -> RefCounted:
	var input: RefCounted = load("res://addons/godot_rl/editor/tools/tool_input.gd").new()
	input.name = form[Keys.RLPage.NAME]
	input.label = form.get(Keys.RLPage.LABEL, input.name)
	input.kind = StringName(form.get(Keys.RLPage.KIND, ""))
	input.is_list = form.get(Keys.RLPage.IS_LIST, false)
	input.candidates.assign(form.get(Keys.RLPage.CANDIDATES, []).map(RLToolCandidate.of))
	input.chosen = PackedStringArray(form.get(Keys.RLPage.CHOSEN, []))
	return input


func offers(key: String) -> bool:
	return candidates.any(func(candidate: RLToolCandidate) -> bool: return candidate.key == key)


## The labels of what is chosen, in the order they are offered.
func chosen_labels() -> PackedStringArray:
	var labels := PackedStringArray()
	for candidate in candidates:
		if chosen.has(candidate.key):
			labels.append(candidate.label)
	return labels
