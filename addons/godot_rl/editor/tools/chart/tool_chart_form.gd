@tool
extends VBoxContainer
## The form of an RLToolChart: which tool, its options, and the card's title. The tool is open on the shown runs while the form is, so
## its options offer what those runs have. Every change is written into the chart at once and announced with its `changed` signal.
## Preloaded, no class_name.

const RLRunSet := preload("res://addons/godot_rl/editor/runs/run_set.gd")
const RLRunFolder := preload("res://addons/godot_rl/editor/common/run_folder.gd")
const RLToolEntry := preload("res://addons/godot_rl/editor/tools/tool_entry.gd")
const RLOpenTool := preload("res://addons/godot_rl/editor/tools/open_tool.gd")
const RLToolMoment := preload("res://addons/godot_rl/editor/tools/tool_moment.gd")
const RLOptionControls := preload("res://addons/godot_rl/editor/tools/options/option_controls.gd")
const RLToneLabel := preload("res://addons/godot_rl/editor/ui/tone_label.gd")
const ToolSubject := preload("res://addons/godot_rl/editor/tools/tool_subject.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

const TOOL_CAPTION := "Tool"
const TITLE_CAPTION := "Title"
const CAPTION_LINES := 4.0
## Said when no tool can be a chart: how one becomes one.
const NO_TOOLS := "No tool in this project draws a chart. In C#, put [RunChart] beside a tool's [RLTool]."

var chart: RLToolChart
var tool_choice := OptionButton.new()
var title_field := LineEdit.new()
## What the chosen tool does, or why it cannot draw these runs.
var note := RLToneLabel.new(RLToneLabel.RLTone.DIM, true)
## Null before a tool is chosen.
var options: RLOptionControls
var tool: RLOpenTool

var _context: RLEditorContext
var _subject: Dictionary
var _tools: Array[RLToolEntry] = []
var _options_place := VBoxContainer.new()
var _captions: Array[Label] = []


func _init(chart_: RLToolChart, context: RLEditorContext, runs: RLRunSet) -> void:
	chart = chart_
	_context = context
	var folders: Array[RLRunFolder] = []
	for entry in runs.shown_entries():
		folders.append(entry.run)
	_subject = ToolSubject.of_shown(folders, context)
	_tools = context.tools.toolbox(_subject).charts()
	for entry in _tools:
		tool_choice.add_item(entry.name)
	tool_choice.select(_tools.find_custom(func(entry: RLToolEntry) -> bool: return entry.id == chart.tool_id))
	tool_choice.item_selected.connect(func(index: int) -> void: _choose(_tools[index]))
	add_child(_captioned(TOOL_CAPTION, tool_choice))
	add_child(note)
	add_child(_options_place)
	title_field.text = chart.custom_title
	title_field.placeholder_text = chart.tool_name
	title_field.text_changed.connect(_on_title_typed)
	add_child(_captioned(TITLE_CAPTION, title_field))
	note.say(NO_TOOLS if _tools.is_empty() else "")
	if tool_choice.selected >= 0:
		_open()


func _choose(entry: RLToolEntry) -> void:
	chart.tool_id = entry.id
	chart.tool_name = entry.name
	chart.options = {}
	title_field.placeholder_text = entry.name
	_open()
	chart.emit_changed()


func _open() -> void:
	if tool != null:
		tool.close()
		_options_place.remove_child(options)
		options.queue_free()
	tool = RLOpenTool.new(_context.tools, chart.tool_id, _subject, chart.options)
	options = RLOptionControls.new(tool, CAPTION_LINES)
	_options_place.add_child(options)
	tool.changed.connect(_refresh)
	tool.saved_changed.connect(_keep_options)
	note.say(_tools[tool_choice.selected].line())


func _process(delta: float) -> void:
	if tool != null:
		tool.poll(delta)


func _refresh() -> void:
	if tool.moment == null:
		return
	options.refresh()
	var is_unavailable := tool.moment.phase == RLToolMoment.RLPhase.UNAVAILABLE
	note.say(tool.moment.reason if is_unavailable else _tools[tool_choice.selected].summary)


## Only the options: the inputs are the runs that are shown, whichever those are.
func _keep_options() -> void:
	if tool.moment == null:
		return
	var kept := {}
	for option in tool.moment.options:
		if tool.saved.has(option.name):
			kept[option.name] = tool.saved[option.name]
	if kept != chart.options:
		chart.options = kept
		chart.emit_changed()


func _on_title_typed(text: String) -> void:
	chart.custom_title = text.strip_edges()
	chart.emit_changed()


func _captioned(text: String, control: Control) -> HBoxContainer:
	var row := HBoxContainer.new()
	var caption := Label.new()
	caption.text = text
	_captions.append(caption)
	row.add_child(caption)
	control.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	row.add_child(control)
	return row


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED:
		for caption in _captions:
			caption.custom_minimum_size.x = RLTheme.line_height(self, CAPTION_LINES)
