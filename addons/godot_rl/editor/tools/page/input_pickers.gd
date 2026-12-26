@tool
extends VBoxContainer
## What an open tool works on, one picker under its name for each input with more than one thing to choose. Preloaded, no class_name.

const RLOpenTool := preload("res://addons/godot_rl/editor/tools/open_tool.gd")
const RLToolMoment := preload("res://addons/godot_rl/editor/tools/tool_moment.gd")
const RLToolInput := preload("res://addons/godot_rl/editor/tools/tool_input.gd")
const RLEditQueue := preload("res://addons/godot_rl/editor/tools/edit_queue.gd")
const RLCandidateButton := preload("res://addons/godot_rl/editor/tools/page/candidate_button.gd")
const RLCandidateChecklist := preload("res://addons/godot_rl/editor/tools/page/candidate_checklist.gd")
const RLToneLabel := preload("res://addons/godot_rl/editor/ui/tone_label.gd")

## Each input's picker: a CandidateButton, or a CandidateChecklist for one that takes several.
var pickers: Array[Button] = []

var _tool: RLOpenTool
var _inputs: Array[RLToolInput] = []


## Shows the inputs of `tool` from now on (null: none).
func show_tool(tool: RLOpenTool) -> void:
	_tool = tool
	if tool == null:
		_rebuild([])


func refresh() -> void:
	var moment := _tool.moment
	# A tool that loads does not know its inputs yet; the pickers of before stay until it does.
	if moment == null or (moment.phase == RLToolMoment.RLPhase.LOADING and moment.inputs.is_empty()):
		return
	if not _fits(moment.inputs):
		_rebuild(moment.inputs)
	for i in pickers.size():
		pickers[i].disabled = moment.phase == RLToolMoment.RLPhase.ACTING
		if not _tool.is_waiting(_inputs[i].name):
			_show_input(pickers[i], moment.inputs[i])


func _fits(inputs: Array[RLToolInput]) -> bool:
	if inputs.size() != _inputs.size():
		return false
	for i in inputs.size():
		if inputs[i].name != _inputs[i].name or inputs[i].label != _inputs[i].label or inputs[i].is_list != _inputs[i].is_list:
			return false
	return true


func _rebuild(inputs: Array[RLToolInput]) -> void:
	for child in get_children():
		remove_child(child)
		child.queue_free()
	pickers.clear()
	_inputs = inputs
	visible = not inputs.is_empty()
	for input in inputs:
		var caption := RLToneLabel.new(RLToneLabel.RLTone.DIM)
		caption.say(input.label)
		add_child(caption)
		var picker := _checklist(input) if input.is_list else _button(input)
		add_child(picker)
		pickers.append(picker)


func _button(input: RLToolInput) -> Button:
	var button := RLCandidateButton.new()
	button.picked.connect(func(key: Variant) -> void: _tool.choose_inputs(input.name, PackedStringArray([key])))
	return button


func _checklist(input: RLToolInput) -> Button:
	var list := RLCandidateChecklist.new()
	list.chosen.connect(func(keys: PackedStringArray) -> void: _tool.choose_inputs(input.name, keys, RLEditQueue.RLPace.PAUSE))
	return list


static func _show_input(picker: Button, input: RLToolInput) -> void:
	if picker is RLCandidateChecklist:
		(picker as RLCandidateChecklist).show_candidates(input.candidates, input.chosen)
	elif not input.chosen.is_empty():
		(picker as RLCandidateButton).show_candidates(input.candidates, input.chosen[0])
	else:
		(picker as RLCandidateButton).show_candidates(input.candidates, null)
