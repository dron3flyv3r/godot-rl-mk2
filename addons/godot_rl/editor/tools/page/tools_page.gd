@tool
extends VBoxContainer
## The Tools tab of a run and of a model: the inputs and the toolbox at the side, the open tool beside them (under them where the page
## is narrow). It asks C# for nothing while it is off screen, and what the tool does goes on. The tool that is open, and every tool's
## inputs and options, are remembered for this user of the project (ToolMemory); after a build the same tool opens again. Without C#
## the page says what to do. Preloaded, no class_name.

const RLToolPort := preload("res://addons/godot_rl/editor/tools/tool_port.gd")
const RLToolbox := preload("res://addons/godot_rl/editor/tools/toolbox.gd")
const RLToolMemory := preload("res://addons/godot_rl/editor/tools/tool_memory.gd")
const RLOpenTool := preload("res://addons/godot_rl/editor/tools/open_tool.gd")
const RLToolMoment := preload("res://addons/godot_rl/editor/tools/tool_moment.gd")
const RLToolboxList := preload("res://addons/godot_rl/editor/tools/page/toolbox_list.gd")
const RLInputDesk := preload("res://addons/godot_rl/editor/tools/page/input_desk.gd")
const RLInputPickers := preload("res://addons/godot_rl/editor/tools/page/input_pickers.gd")
const RLToolPanel := preload("res://addons/godot_rl/editor/tools/page/tool_panel.gd")
const RLToneLabel := preload("res://addons/godot_rl/editor/ui/tone_label.gd")
const RLDebounce := preload("res://addons/godot_rl/editor/common/debounce.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

## The toolbox is read again at most this often while the run grows: a tool may open that could not.
const TOOLBOX_SECONDS := 3.0
## Whether C# is there is looked at this often while it is not.
const STATE_SECONDS := 0.5
const SAVE_SECONDS := 1.0
const SIDE_WIDTH_EM := 19.0
## Narrower than this the side goes above the tool, with a toolbox this many text lines high.
const WIDE_EM := 46.0
const TOOLBOX_LINES := 12.0

var notice := RLToneLabel.new(RLToneLabel.RLTone.WARNING, true)
## The side and the tool.
var body := BoxContainer.new()
## What is missing and being made.
var desk: RLInputDesk
var pickers: RLInputPickers
var toolbox_list := RLToolboxList.new()
var panel: RLToolPanel
var toolbox := RLToolbox.new()
## The open tool; null before one was chosen.
var tool: RLOpenTool

var _port: RLToolPort
var _memory: RLToolMemory
var _save_later: RLDebounce
var _side := VBoxContainer.new()
## Between the side and the tool: one stands while they are beside each other, the other lies while the tool is under the side.
var _line_beside := VSeparator.new()
var _line_under := HSeparator.new()
var _subject := {}
## Grows when the files of the same subject were written again.
var _version := 0
var _shown_version := 0
var _is_active := false
## The tool has inputs or options this page did not save yet. Without them it saves nothing: what another page saved since is newer.
var _has_changes := false
var _is_toolbox_stale := true
var _look_in := 0.0


func _init(context: RLEditorContext) -> void:
	_port = context.tools
	_memory = RLToolMemory.new(context.editor)
	_port.unloading.connect(_on_unloading)
	_port.loaded.connect(_on_loaded)
	desk = RLInputDesk.new(context)
	pickers = RLInputPickers.new(desk)
	add_child(notice)
	_side.add_child(pickers)
	_side.add_child(toolbox_list)
	body.add_child(_side)
	body.add_child(_line_beside)
	body.add_child(_line_under)
	panel = RLToolPanel.new(context, desk)
	body.add_child(panel)
	body.size_flags_vertical = Control.SIZE_EXPAND_FILL
	body.resized.connect(_arrange)
	add_child(body)
	toolbox_list.tool_chosen.connect(open_tool)
	_save_later = RLDebounce.new(SAVE_SECONDS, _save)
	add_child(_save_later)
	notice.say("")


## Godot turns processing on for a script with _process when it is ready.
func _ready() -> void:
	set_process(_is_active)


## The page is on this subject (ToolSubject) from now on. Another `version` of the same one opens the tool again.
func show_subject(subject: Dictionary, version := 0) -> void:
	_is_toolbox_stale = true
	if subject == _subject and version == _version:
		return
	_subject = subject
	_version = version
	if _is_active:
		_catch_up()


## The page came on screen (true) or left it.
func set_active(active: bool) -> void:
	if active == _is_active:
		return
	if active:
		_take_newer_options()
	elif tool != null:
		tool.flush()
		_save()
	_is_active = active
	set_process(active)
	if active:
		_catch_up()


## Opens the tool with the id `tool_id`, as the user left it.
func open_tool(tool_id: String) -> void:
	_memory.remember_tool(tool_id)
	if tool == null or tool.tool_id != tool_id:
		_replace_tool(tool_id)
	toolbox_list.select(tool_id)


## The tool may have been set otherwise on the page of another run or model since this one left the screen: the newest values count. An
## action that was left running is not ended for that.
func _take_newer_options() -> void:
	if tool == null or (tool.moment != null and tool.moment.phase == RLToolMoment.RLPhase.ACTING):
		return
	var newest := _memory.saved_of(tool.tool_id)
	if not newest.is_empty() and newest != tool.saved:
		tool.reopen_with(newest)


func _process(delta: float) -> void:
	_look_in -= delta
	if _look_in <= 0.0 and (_is_toolbox_stale or not _port.is_ready()):
		_look()
	if tool != null:
		tool.poll(delta)
		if desk.deliver(tool):
			# A tool that could not open may do so now.
			_look()
	panel.tick(delta)


## Shows the subject as it is now: the toolbox, and the open tool on it.
func _catch_up() -> void:
	_look()
	if tool == null:
		if not _memory.last_tool().is_empty():
			open_tool(_memory.last_tool())
	elif tool.subject != _subject or _version != _shown_version:
		tool.reopen(_subject)
	_shown_version = _version


## Reads the toolbox, or why there is none.
func _look() -> void:
	notice.say(_port.notice())
	var state := _port.state()
	_look_in = TOOLBOX_SECONDS if state == RLToolPort.RLState.READY else STATE_SECONDS
	body.visible = state in [RLToolPort.RLState.READY, RLToolPort.RLState.RELOADING, RLToolPort.RLState.STUCK]
	if state != RLToolPort.RLState.READY:
		return
	_is_toolbox_stale = false
	toolbox = _port.toolbox(_subject)
	toolbox_list.show_toolbox(toolbox)
	if tool != null:
		toolbox_list.select(tool.tool_id)
		panel.describe(toolbox.entry_of(tool.tool_id))


func _replace_tool(tool_id: String) -> void:
	if tool != null:
		tool.close()
		_save()
		tool.changed.disconnect(_on_tool_changed)
		tool.saved_changed.disconnect(_on_saved_changed)
		tool.released.disconnect(_save)
	_has_changes = false
	desk.makers.refresh()
	tool = RLOpenTool.new(_port, tool_id, _subject, _memory.saved_of(tool_id))
	pickers.show_tool(null)
	pickers.show_tool(tool)
	panel.show_tool(tool, toolbox.entry_of(tool_id))
	tool.changed.connect(_on_tool_changed)
	tool.saved_changed.connect(_on_saved_changed)
	# A build may take the editor along, so nothing waits to be saved.
	tool.released.connect(_save)


func _on_tool_changed() -> void:
	if tool.is_gone:
		panel.describe(toolbox.entry_of(tool.tool_id))
	else:
		pickers.refresh()


func _on_saved_changed() -> void:
	_has_changes = true
	_save_later.request()


## Off screen the page has saved already, and what another page saved since is newer.
func _save() -> void:
	if _is_active and _has_changes and tool != null and not tool.saved.is_empty():
		_has_changes = false
		_memory.save(tool.tool_id, tool.saved)


func _on_unloading() -> void:
	_look_in = 0.0


## Off screen the page waits: the tool opens at the first poll after it is shown.
func _on_loaded() -> void:
	_is_toolbox_stale = true
	_look_in = 0.0


func _arrange() -> void:
	var em := RLTheme.font_size(self)
	var is_narrow := body.size.x < WIDE_EM * em
	if body.vertical != is_narrow:
		body.vertical = is_narrow
	_line_beside.visible = not is_narrow
	_line_under.visible = is_narrow
	_side.custom_minimum_size.x = 0.0 if is_narrow else SIDE_WIDTH_EM * em
	toolbox_list.custom_minimum_size.y = RLTheme.line_height(self, TOOLBOX_LINES) if is_narrow else 0.0


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED:
		_arrange()
