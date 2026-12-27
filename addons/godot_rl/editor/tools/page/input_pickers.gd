@tool
extends VBoxContainer
## What an open tool works on: an InputPicker for each input with more than one thing to choose, or that the editor can make. An input
## without which the tool cannot work is left to the tool's status, which has the reason. Preloaded, no class_name.

const RLOpenTool := preload("res://addons/godot_rl/editor/tools/open_tool.gd")
const RLToolMoment := preload("res://addons/godot_rl/editor/tools/tool_moment.gd")
const RLToolInput := preload("res://addons/godot_rl/editor/tools/tool_input.gd")
const RLInputDesk := preload("res://addons/godot_rl/editor/tools/page/input_desk.gd")
const RLInputPicker := preload("res://addons/godot_rl/editor/tools/page/input_picker.gd")

var rows: Array[RLInputPicker] = []

var _desk: RLInputDesk
var _tool: RLOpenTool


func _init(desk: RLInputDesk) -> void:
	_desk = desk
	desk.changed.connect(refresh)


## Shows the inputs of `tool` from now on (null: none).
func show_tool(tool: RLOpenTool) -> void:
	_tool = tool
	if tool == null:
		_rebuild([])


func refresh() -> void:
	var moment := _tool.moment if _tool != null else null
	# A tool that loads does not know its inputs yet; the pickers of before stay until it does.
	if moment == null or (moment.phase == RLToolMoment.RLPhase.LOADING and moment.inputs.is_empty()):
		return
	var shown := moment.inputs.filter(func(input: RLToolInput) -> bool: return _is_shown(input, moment))
	if not _fits(shown):
		_rebuild(shown)
	for i in rows.size():
		rows[i].show_input(shown[i], moment.phase == RLToolMoment.RLPhase.ACTING)


func row_of(input_name: String) -> RLInputPicker:
	for row in rows:
		if row.input.name == input_name:
			return row
	return null


func _is_shown(input: RLToolInput, moment: RLToolMoment) -> bool:
	return input.candidates.size() > 1 or (_desk.maker_of(input) != null and (input != moment.missing_input or not input.candidates.is_empty()))


func _fits(inputs: Array[RLToolInput]) -> bool:
	if inputs.size() != rows.size():
		return false
	for i in inputs.size():
		if not rows[i].fits(inputs[i]):
			return false
	return true


func _rebuild(inputs: Array[RLToolInput]) -> void:
	for row in rows:
		remove_child(row)
		row.queue_free()
	rows.clear()
	visible = not inputs.is_empty()
	for input in inputs:
		var row := RLInputPicker.new(_desk, _tool, input)
		add_child(row)
		rows.append(row)
