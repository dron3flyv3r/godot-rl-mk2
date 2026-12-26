@tool
extends HFlowContainer
## The controls of an open tool's options, each with its name before it, in as many lines as they need. They are made once and shown
## new values as the tool moves, but never over a change the user is making or that is still on its way. A control added from outside
## (the tool's buttons) comes after them. In a form each option has a line of its own, with names of one width. Preloaded, no class_name.

const RLOpenTool := preload("res://addons/godot_rl/editor/tools/open_tool.gd")
const RLToolMoment := preload("res://addons/godot_rl/editor/tools/tool_moment.gd")
const RLToolOption := preload("res://addons/godot_rl/editor/tools/tool_option.gd")
const RLToneLabel := preload("res://addons/godot_rl/editor/ui/tone_label.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")
const GlobalClasses := preload("res://addons/godot_rl/runtime/global_classes.gd")

var fields: Array[RLToolOptionField] = []

var _tool: RLOpenTool
## How wide the names are in a form, in text lines; 0 outside one.
var _caption_lines: float
## What the fields were made for.
var _options: Array[RLToolOption] = []
## The control of each field with its name.
var _groups: Array[Control] = []
## The kind of field for each control C# asks for.
var _scripts := _fields_by_control()


func _init(tool: RLOpenTool, caption_lines := 0.0) -> void:
	_tool = tool
	_caption_lines = caption_lines


## Shows the options of the tool as it is now.
func refresh() -> void:
	var moment := _tool.moment
	# A tool that loads has no options yet; the ones of before stay until it has.
	if moment == null or (moment.phase == RLToolMoment.RLPhase.LOADING and moment.options.is_empty()):
		return
	var options := moment.options.filter(func(option: RLToolOption) -> bool: return _scripts.has(option.control))
	if not _fits(options):
		_rebuild(options)
	for i in fields.size():
		if not _tool.is_waiting(_options[i].name) and not fields[i].is_editing():
			fields[i].show(options[i])
		fields[i].set_enabled(moment.phase != RLToolMoment.RLPhase.ACTING)


## The field of the option `option_name`, or null.
func field_of(option_name: String) -> RLToolOptionField:
	for i in fields.size():
		if _options[i].name == option_name:
			return fields[i]
	return null


func _fits(options: Array[RLToolOption]) -> bool:
	if options.size() != _options.size():
		return false
	for i in options.size():
		if not options[i].has_control_of(_options[i]):
			return false
	return true


func _rebuild(options: Array[RLToolOption]) -> void:
	for group in _groups:
		remove_child(group)
		group.queue_free()
	_groups.clear()
	fields.clear()
	_options.clear()
	for option in options:
		_add(option, _scripts[option.control].new())
	for i in _groups.size():
		move_child(_groups[i], i)


func _add(option: RLToolOption, field: RLToolOptionField) -> void:
	var control := field.build(option)
	control.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	field.edited.connect(func(value: Variant, pace: RLToolOptionField.RLEditQueue.RLPace) -> void:
		_tool.set_option(option.name, value, pace))
	var group := HBoxContainer.new()
	if field.needs_caption():
		var caption := RLToneLabel.new(RLToneLabel.RLTone.DIM)
		caption.text_overrun_behavior = TextServer.OVERRUN_NO_TRIMMING
		caption.say(option.label)
		if not option.help.is_empty():
			caption.tooltip_text = option.help
		caption.custom_minimum_size.x = RLTheme.line_height(self, _caption_lines) if _caption_lines > 0.0 else 0.0
		group.add_child(caption)
	group.add_child(control)
	if _caption_lines > 0.0:
		group.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	add_child(group)
	_groups.append(group)
	fields.append(field)
	_options.append(option)


static func _fields_by_control() -> Dictionary[StringName, Script]:
	var found: Dictionary[StringName, Script] = {}
	for script in GlobalClasses.of_kind(RLToolOptionField):
		found[(script.new() as RLToolOptionField).control_name()] = script
	return found
