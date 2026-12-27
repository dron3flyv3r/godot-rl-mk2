@tool
extends VBoxContainer
## The open tool: its name and what it does, its options and buttons, how it is doing, and what it shows. A tool with a page of its
## own (an RLToolView) has that in place of the options and the result. Preloaded, no class_name.

const RLOpenTool := preload("res://addons/godot_rl/editor/tools/open_tool.gd")
const RLToolEntry := preload("res://addons/godot_rl/editor/tools/tool_entry.gd")
const RLToolMoment := preload("res://addons/godot_rl/editor/tools/tool_moment.gd")
const RLToolAction := preload("res://addons/godot_rl/editor/tools/tool_action.gd")
const RLOptionControls := preload("res://addons/godot_rl/editor/tools/options/option_controls.gd")
const RLInputDesk := preload("res://addons/godot_rl/editor/tools/page/input_desk.gd")
const RLMakerButton := preload("res://addons/godot_rl/editor/tools/page/maker_button.gd")
const RLMakingPanel := preload("res://addons/godot_rl/editor/tools/page/making_panel.gd")
const RLToolStatus := preload("res://addons/godot_rl/editor/tools/page/tool_status.gd")
const RLResultArea := preload("res://addons/godot_rl/editor/tools/page/result_area.gd")
const RLResultViews := preload("res://addons/godot_rl/editor/tools/results/result_views.gd")
const RLToneLabel := preload("res://addons/godot_rl/editor/ui/tone_label.gd")
const RLPageScroll := preload("res://addons/godot_rl/editor/ui/page_scroll.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

const CHOOSE := "Choose a tool."
const GONE := "This project has no tool %s any more. If you are still writing it, fix what the list of tools says about it and build."

var title_label := Label.new()
var summary_label := RLToneLabel.new(RLToneLabel.RLTone.DIM, true)
## The option controls; without them, the tool's buttons alone.
var form := VBoxContainer.new()
## The tool's buttons, after the last option.
var actions := HFlowContainer.new()
var options: RLOptionControls
var status: RLToolStatus
## Makes the input whose lack the status gives as the reason.
var make_missing: RLMakerButton
## What is being made for the tool.
var making: RLMakingPanel
var action_result := RLResultArea.new(true)
var result := RLResultArea.new()
## The tool's own page; null without one, and freed by C# before a build.
var own_page: Control

var _desk: RLInputDesk
var _tool: RLOpenTool
var _source := ""
var _content := VBoxContainer.new()
var _scroll := RLPageScroll.new()
var _actions: Array[RLToolAction] = []
var _asked_for_own_page := false
## The option controls an own page put where it wants them.
var _placed_options: Array[RLOptionControls] = []


func _init(context: RLEditorContext, desk: RLInputDesk) -> void:
	_desk = desk
	_desk.changed.connect(_show_making)
	size_flags_horizontal = Control.SIZE_EXPAND_FILL
	size_flags_vertical = Control.SIZE_EXPAND_FILL
	title_label.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	title_label.mouse_filter = Control.MOUSE_FILTER_PASS
	add_child(title_label)
	add_child(summary_label)
	add_child(form)
	form.add_child(actions)
	status = RLToolStatus.new(context)
	status.cancel_pressed.connect(func() -> void: _tool.cancel())
	status.again_pressed.connect(func() -> void: _tool.reopen())
	add_child(status)
	make_missing = RLMakerButton.new(desk)
	add_child(make_missing)
	making = RLMakingPanel.new(context)
	making.dismissed.connect(func() -> void: _desk.dismiss(_tool))
	add_child(making)
	_content.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_content.size_flags_vertical = Control.SIZE_EXPAND_FILL
	_content.add_child(action_result)
	result.size_flags_vertical = Control.SIZE_EXPAND_FILL
	_content.add_child(result)
	_scroll.size_flags_vertical = Control.SIZE_EXPAND_FILL
	_scroll.add_child(_content)
	# Text that wraps asks for less height once it has its width, and Godot then keeps the scrollbar of before.
	_content.minimum_size_changed.connect(_scroll.queue_sort, CONNECT_DEFERRED)
	add_child(_scroll)
	show_tool(null, null)


## Shows `tool` from now on (null: none). `entry` is what the toolbox says of it; null when it is not there.
func show_tool(tool: RLOpenTool, entry: RLToolEntry) -> void:
	if tool != _tool:
		_replace_tool(tool)
	describe(entry)


## The toolbox was read again: the tool's name and summary may be others.
func describe(entry: RLToolEntry) -> void:
	_source = entry.source if entry != null else ""
	title_label.text = entry.name if entry != null else ""
	title_label.tooltip_text = title_label.text
	title_label.visible = entry != null
	if entry != null:
		summary_label.say(entry.summary)
	else:
		summary_label.say(CHOOSE if _tool == null else GONE % _tool.tool_id if _tool.is_gone else "")


## Lets time pass on screen.
func tick(delta: float) -> void:
	status.tick(delta)


func refresh() -> void:
	var moment := _tool.moment
	if moment == null:
		return
	status.show_moment(moment, _source)
	_show_making()
	_show_own_page(moment)
	var has_own_page := is_instance_valid(own_page)
	options.visible = not has_own_page
	if has_own_page:
		_place_actions(form)
	else:
		_place_actions(options)
	options.refresh()
	for placed in _placed_options:
		if is_instance_valid(placed):
			placed.refresh()
	_show_actions(moment)
	if not has_own_page:
		result.show_tree(moment.result, _tool.handle)
	action_result.show_tree(moment.action_result, _tool.handle)


func action_button(label: String) -> Button:
	for button: Button in actions.get_children():
		if button.text == label and not button.is_queued_for_deletion():
			return button
	return null


func _replace_tool(tool: RLOpenTool) -> void:
	if _tool != null:
		_tool.changed.disconnect(refresh)
		_tool.released.disconnect(_free_what_came_from_the_tool)
		_free_what_came_from_the_tool()
		_place_actions(form)
		form.remove_child(options)
		options.queue_free()
		options = null
	_tool = tool
	_actions = []
	_clear_actions()
	form.visible = tool != null
	status.show_moment(null, "")
	_show_making()
	if tool != null:
		options = RLOptionControls.new(tool)
		form.add_child(options)
		_place_actions(options)
		tool.changed.connect(refresh)
		tool.released.connect(_free_what_came_from_the_tool)


## The option controls stay, for the tool that opens again.
func _free_what_came_from_the_tool() -> void:
	if is_instance_valid(own_page):
		own_page.free()
	own_page = null
	_asked_for_own_page = false
	_placed_options.clear()
	result.clear()
	action_result.clear()
	status.show_moment(null, "")


## An own page is made once the tool has its inputs. When C# freed it (the page failed) it is asked for once more: null then, and the
## page's own options and result take its place. It is hidden while the tool cannot work.
func _show_own_page(moment: RLToolMoment) -> void:
	if typeof(own_page) != TYPE_NIL and not is_instance_valid(own_page):
		own_page = null
		_asked_for_own_page = false
		_placed_options.clear()
	if not _asked_for_own_page and moment.has_tool():
		_asked_for_own_page = true
		own_page = _tool.handle.call(&"BuildOwnPage", _draw_result, _update_result, _draw_options)
		if own_page != null:
			result.clear()
			own_page.size_flags_horizontal = Control.SIZE_EXPAND_FILL
			own_page.size_flags_vertical = Control.SIZE_EXPAND_FILL
			_content.add_child(own_page)
	if own_page != null:
		own_page.visible = moment.phase != RLToolMoment.RLPhase.UNAVAILABLE


func _draw_result(tree: Dictionary) -> Control:
	return RLResultViews.build(tree, _tool.handle, false)


func _update_result(control: Control, tree: Dictionary) -> bool:
	return RLResultViews.update(control, tree)


func _draw_options() -> Control:
	var placed := RLOptionControls.new(_tool)
	_placed_options.append(placed)
	placed.refresh()
	return placed


func _show_actions(moment: RLToolMoment) -> void:
	var names := func(list: Array[RLToolAction]) -> Array: return list.map(func(action: RLToolAction) -> String: return action.name + "\n" + action.label)
	if names.call(moment.actions) != names.call(_actions):
		_actions = moment.actions
		_clear_actions()
		for action in _actions:
			var button := Button.new()
			button.text = action.label
			button.pressed.connect(func() -> void: _tool.press(action.name))
			actions.add_child(button)
	actions.visible = not _actions.is_empty()
	for button: Button in actions.get_children():
		button.disabled = moment.phase in [RLToolMoment.RLPhase.ACTING, RLToolMoment.RLPhase.UNAVAILABLE]


## While the missing input is being made, its progress stands in place of the reason.
func _show_making() -> void:
	making.show_making(_desk.making_for(_tool))
	var moment := _tool.moment if _tool != null else null
	var missing := moment.missing_input if moment != null else null
	var is_being_made := missing != null and _desk.is_working_for(_tool)
	status.visible = not is_being_made
	make_missing.offer(_tool, missing if missing != null and missing.candidates.is_empty() and not is_being_made else null)


func _place_actions(place: Control) -> void:
	if actions.get_parent() != place:
		actions.reparent(place, false)


func _clear_actions() -> void:
	for button in actions.get_children():
		actions.remove_child(button)
		button.queue_free()


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED:
		title_label.add_theme_font_override(&"font", RLTheme.bold_font(self))
