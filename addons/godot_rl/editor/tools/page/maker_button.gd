@tool
extends Button
## The button that makes an input ("Record…"). It waits while the tool already has something being made. Preloaded, no class_name.

const RLOpenTool := preload("res://addons/godot_rl/editor/tools/open_tool.gd")
const RLToolInput := preload("res://addons/godot_rl/editor/tools/tool_input.gd")
const RLInputDesk := preload("res://addons/godot_rl/editor/tools/page/input_desk.gd")

var _desk: RLInputDesk
var _tool: RLOpenTool
var _input: RLToolInput


func _init(desk: RLInputDesk) -> void:
	_desk = desk
	size_flags_horizontal = Control.SIZE_SHRINK_BEGIN
	visible = false
	pressed.connect(func() -> void: _desk.open(_tool, _input))


## Offers to make `input` of `tool`; hidden for null and for an input nothing makes.
func offer(tool: RLOpenTool, input: RLToolInput) -> void:
	_tool = tool
	_input = input
	var maker := _desk.maker_of(input) if input != null else null
	visible = maker != null
	if maker != null:
		text = maker.button_text()
		tooltip_text = maker.tooltip()
		disabled = _desk.is_working_for(tool)
