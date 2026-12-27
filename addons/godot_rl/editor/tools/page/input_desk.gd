@tool
extends RefCounted
## Where one page asks for inputs that are missing (RLToolInputMaker) and keeps what is being made, each for the tool and the run or
## model that asked. What is ready waits here until its tool is open on its subject again. Preloaded, no class_name.

const RLOpenTool := preload("res://addons/godot_rl/editor/tools/open_tool.gd")
const RLToolInput := preload("res://addons/godot_rl/editor/tools/tool_input.gd")
const RLToolMoment := preload("res://addons/godot_rl/editor/tools/tool_moment.gd")
const RLToolInputMakers := preload("res://addons/godot_rl/editor/tools/makers/tool_input_makers.gd")

## Something is being made, moved on, ended or was put away.
signal changed()

const NOT_OFFERED := "This tool cannot use what was made: it does not fit the other inputs."


class RLOrder:
	var tool_id: String
	var subject: Dictionary
	var input: RLToolInput
	var making: RLToolInputMaking
	## What the tool showed when it was told to use what is ready; null before that.
	var chosen_at: RLToolMoment
	## The tool uses what was made; it stays only for its warning.
	var is_taken := false

	func is_for(tool: RLOpenTool) -> bool:
		return tool != null and tool.tool_id == tool_id and tool.subject == subject


var context: RLEditorContext
var makers := RLToolInputMakers.new()

var _orders: Array[RLOrder] = []


func _init(context_: RLEditorContext) -> void:
	context = context_


## What makes inputs like `input`; null when nothing does.
func maker_of(input: RLToolInput) -> RLToolInputMaker:
	return makers.of(input.kind)


## Has the maker ask the user what to make for `input` of `tool`.
func open(tool: RLOpenTool, input: RLToolInput) -> void:
	maker_of(input).open(context, ask(tool, input), begin.bind(tool.tool_id, tool.subject, input))


func ask(tool: RLOpenTool, input: RLToolInput) -> RLToolInputAsk:
	return RLToolInputAsk.new(tool.subject, tool.moment.inputs, input)


## What is being made for `tool` where it is open, or was made and failed; null when there is nothing.
func making_for(tool: RLOpenTool) -> RLToolInputMaking:
	var order := _order_of(tool)
	return order.making if order != null else null


func is_working_for(tool: RLOpenTool) -> bool:
	var making := making_for(tool)
	return making != null and making.is_working()


## Puts away what ended for `tool`.
func dismiss(tool: RLOpenTool) -> void:
	_drop(_order_of(tool))


## Has `tool` use what is ready for it; true when it was told so just now. The owner calls it each frame while on screen.
func deliver(tool: RLOpenTool) -> bool:
	var order := _order_of(tool)
	if order == null or order.is_taken or order.making.state != RLToolInputMaking.RLState.READY or tool.handle == null or tool.moment == null:
		return false
	if order.chosen_at != null:
		_see_whether_it_was_taken(tool, order)
		return false
	order.chosen_at = tool.moment
	var keys := PackedStringArray([order.making.key])
	var now := _input_of(tool, order)
	if order.input.is_list and now != null and not now.chosen.has(order.making.key):
		keys = now.chosen + keys
	tool.choose_inputs(order.input.name, keys)
	return true


## Follows `making`, for `input` of the tool `tool_id` on `subject`; it takes the place of what that tool had made before.
func begin(making: RLToolInputMaking, tool_id: String, subject: Dictionary, input: RLToolInput) -> void:
	for before in _orders.filter(func(old: RLOrder) -> bool: return old.tool_id == tool_id and old.subject == subject):
		_drop(before)
	var order := RLOrder.new()
	order.tool_id = tool_id
	order.subject = subject
	order.input = input
	order.making = making
	_orders.append(order)
	making.changed.connect(changed.emit)
	changed.emit()


## The tool says what it uses once it looked at its inputs again: what it does not offer cannot be chosen, and it goes on with another.
func _see_whether_it_was_taken(tool: RLOpenTool, order: RLOrder) -> void:
	if tool.moment == order.chosen_at or tool.moment.phase == RLToolMoment.RLPhase.LOADING:
		return
	var input := _input_of(tool, order)
	if input == null:
		return
	if not input.chosen.has(order.making.key):
		order.making.fail(NOT_OFFERED)
	elif input.offers(order.making.key):
		order.is_taken = true
		if order.making.warning.is_empty():
			_drop(order)


func _input_of(tool: RLOpenTool, order: RLOrder) -> RLToolInput:
	return tool.moment.input_named(order.input.name)


func _order_of(tool: RLOpenTool) -> RLOrder:
	for order in _orders:
		if order.is_for(tool):
			return order
	return null


func _drop(order: RLOrder) -> void:
	if order == null:
		return
	order.making.changed.disconnect(changed.emit)
	_orders.erase(order)
	changed.emit()
