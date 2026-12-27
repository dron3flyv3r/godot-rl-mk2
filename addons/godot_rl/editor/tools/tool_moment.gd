@tool
extends RefCounted
## An open tool at one moment, as OpenToolHandle.Poll gives it: how far it is, what it shows, what can be set. Preloaded, no class_name.

const Keys := preload("res://addons/godot_rl/editor/tools/tool_bridge_keys.gd")
const RLToolInput := preload("res://addons/godot_rl/editor/tools/tool_input.gd")
const RLToolOption := preload("res://addons/godot_rl/editor/tools/tool_option.gd")
const RLToolAction := preload("res://addons/godot_rl/editor/tools/tool_action.gd")

## GodotRL.Tools.ToolPhase.
enum RLPhase { UNAVAILABLE, LOADING, RUNNING, ACTING, DONE, FAILED }

var phase := RLPhase.LOADING
## Why it is unavailable, why it failed, or that it was cancelled.
var reason := ""
## The input without which the tool cannot work, when that is the reason; else null.
var missing_input: RLToolInput
## How far it is, 0 to 1; 0 as long as the tool did not say.
var fraction := 0.0
var progress_text := ""
var problems: Array[RLDiagnostic] = []
## The result trees; empty without one. C# gives the same Dictionary object until the result is another.
var result := {}
var action_result := {}
var inputs: Array[RLToolInput] = []
var options: Array[RLToolOption] = []
var actions: Array[RLToolAction] = []


static func of(form: Dictionary) -> RefCounted:
	var moment: RefCounted = load("res://addons/godot_rl/editor/tools/tool_moment.gd").new()
	moment.phase = RLPhase[String(form[Keys.RLPage.PHASE]).to_upper()]
	moment.reason = form.get(Keys.RLPage.REASON, "")
	moment.fraction = form.get(Keys.RLPage.FRACTION, 0.0)
	moment.progress_text = form.get(Keys.RLPage.PROGRESS_TEXT, "")
	moment.problems.assign(form.get(Keys.RLPage.PROBLEMS, []).map(RLDiagnostic.from_dict))
	moment.result = _tree_in(form, Keys.RLPage.RESULT)
	moment.action_result = _tree_in(form, Keys.RLPage.ACTION_RESULT)
	moment.inputs.assign(form.get(Keys.RLPage.INPUTS, []).map(RLToolInput.of))
	moment.missing_input = moment.input_named(form.get(Keys.RLPage.MISSING_INPUT, ""))
	moment.options.assign(form.get(Keys.RLPage.OPTIONS, []).map(RLToolOption.of))
	moment.actions.assign(form.get(Keys.RLPage.ACTIONS, []).map(RLToolAction.of))
	return moment


func is_busy() -> bool:
	return phase in [RLPhase.LOADING, RLPhase.RUNNING, RLPhase.ACTING]


## Whether the user stopped it: it is done, but says why.
func was_cancelled() -> bool:
	return phase == RLPhase.DONE and not reason.is_empty()


## Whether the tool has its inputs and works: an own page can be made.
func has_tool() -> bool:
	return phase in [RLPhase.RUNNING, RLPhase.ACTING] or (phase == RLPhase.DONE and not was_cancelled())


## Null when the user cannot choose an input of this name.
func input_named(name: String) -> RLToolInput:
	for input in inputs:
		if input.name == name:
			return input
	return null


static func _tree_in(form: Dictionary, key: String) -> Dictionary:
	var tree: Variant = form.get(key)
	return tree if tree is Dictionary else {}
