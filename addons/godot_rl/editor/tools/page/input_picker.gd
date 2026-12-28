@tool
extends VBoxContainer
## One input of the open tool: its name, its picker, and the button that makes another where something can. Preloaded, no class_name.

const RLOpenTool := preload("res://addons/godot_rl/editor/tools/open_tool.gd")
const RLToolInput := preload("res://addons/godot_rl/editor/tools/tool_input.gd")
const RLEditQueue := preload("res://addons/godot_rl/editor/tools/edit_queue.gd")
const RLCandidateButton := preload("res://addons/godot_rl/editor/tools/page/candidate_button.gd")
const RLCandidateChecklist := preload("res://addons/godot_rl/editor/tools/page/candidate_checklist.gd")
const RLInputDesk := preload("res://addons/godot_rl/editor/tools/page/input_desk.gd")
const RLMakerButton := preload("res://addons/godot_rl/editor/tools/page/maker_button.gd")
const RLInputFileMenu := preload("res://addons/godot_rl/editor/tools/page/input_file_menu.gd")
const RLToneLabel := preload("res://addons/godot_rl/editor/ui/tone_label.gd")

## A CandidateButton, or a CandidateChecklist for an input that takes several; hidden while there is nothing to choose.
var picker: Button
var make: RLMakerButton
var file_menu: RLInputFileMenu
var input: RLToolInput

var _desk: RLInputDesk
var _tool: RLOpenTool
var _row := HBoxContainer.new()


func _init(desk: RLInputDesk, tool: RLOpenTool, input_: RLToolInput) -> void:
	_desk = desk
	_tool = tool
	input = input_
	var caption := RLToneLabel.new(RLToneLabel.RLTone.DIM)
	caption.say(input.label)
	add_child(caption)
	picker = _checklist() if input.is_list else _button()
	add_child(picker)
	make = RLMakerButton.new(desk)
	_row.add_child(make)
	file_menu = RLInputFileMenu.new(desk.context)
	file_menu.deleted.connect(_on_file_deleted)
	_row.add_child(file_menu)
	add_child(_row)


## Whether these controls can show `other` too.
func fits(other: RLToolInput) -> bool:
	return input.name == other.name and input.label == other.label and input.is_list == other.is_list


func show_input(input_: RLToolInput, is_locked: bool) -> void:
	input = input_
	picker.visible = not input.candidates.is_empty()
	picker.disabled = is_locked
	make.offer(_tool, input)
	file_menu.offer(_chosen_file())
	_row.visible = make.visible or file_menu.visible
	if _tool.is_waiting(input.name):
		return
	if picker is RLCandidateChecklist:
		(picker as RLCandidateChecklist).show_candidates(input.candidates, input.chosen)
	else:
		var chosen: Variant = null
		if not input.chosen.is_empty():
			chosen = input.chosen[0]
		(picker as RLCandidateButton).show_candidates(input.candidates, chosen)


func _button() -> Button:
	var button := RLCandidateButton.new()
	button.picked.connect(func(key: Variant) -> void: _tool.choose_inputs(input.name, PackedStringArray([key])))
	return button


func _checklist() -> Button:
	var list := RLCandidateChecklist.new()
	list.chosen.connect(func(keys: PackedStringArray) -> void: _tool.choose_inputs(input.name, keys, RLEditQueue.RLPace.PAUSE))
	return list


## The file behind the one thing chosen; empty for none, for several and for what is no file of a maker.
func _chosen_file() -> String:
	var maker := _desk.maker_of(input)
	return maker.file_of(_desk.ask(_tool, input), input.chosen[0]) if maker != null and input.chosen.size() == 1 else ""


## A choice that is no longer offered counts as none made, so the tool starts with the first of what is left. An empty choice would leave a list empty.
func _on_file_deleted() -> void:
	_tool.choose_inputs(input.name, input.chosen)
