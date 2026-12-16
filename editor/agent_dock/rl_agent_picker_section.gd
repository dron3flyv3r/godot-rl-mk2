@tool
class_name RLAgentPickerSection
extends RLAgentDockSection
## The top of the Agent dock: a drop-down of the running game's agents, a refresh button and, while no agent shows,
## what to do next (play the project, pick an agent). Choosing an agent asks the game to inspect it (RLInspectAgentCommand).
## Selecting a node in the editor's scene tree or in the remote tree that stands for a listed agent chooses it too.

const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")
const AgentRoster := preload("res://addons/godot_rl/editor/agent_dock/agent_roster.gd")

## The property under which the editor shows a remote node's path in the Inspector.
const REMOTE_NODE_PATH := &"Node/path"
const CHECK_SECONDS := 0.5
const REFRESH_ICON := &"Reload"
const FIRST_AGENT_ITEM := 1

## How long without a state report before the dock counts as showing no agent.
var stale_msec := 2000
var roster := AgentRoster.new()

var _context: RLEditorContext
var _options: OptionButton
var _refresh: Button
var _hint: Label
var _listed: Array[NodePath] = []
var _selected := NodePath()
var _has_state := false
var _last_state_msec := 0


func title() -> String:
	return ""


func build(context: RLEditorContext) -> Control:
	_context = context
	_options = OptionButton.new()
	_refresh = Button.new()
	_hint = Label.new()
	var column := VBoxContainer.new()
	var row := HBoxContainer.new()
	column.add_child(row)
	_options.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_options.fit_to_longest_item = false
	_options.clip_text = true
	_options.tooltip_text = "The agent to inspect"
	_options.item_selected.connect(_on_item_selected)
	row.add_child(_options)
	_refresh.tooltip_text = "Ask the game for its agents again"
	_refresh.pressed.connect(request_agents)
	row.add_child(_refresh)
	_hint.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	column.add_child(_hint)
	var timer := Timer.new()
	timer.wait_time = CHECK_SECONDS
	timer.autostart = true
	timer.timeout.connect(check_game)
	column.add_child(timer)
	_fill_options()
	_follow_editor(column)
	if _game_is_running():
		request_agents()
	_update_hint()
	return column


func receive(message: RLDebugMessage) -> void:
	if message is RLHelloReport:
		request_agents()
	elif message is RLAgentListReport:
		roster.update(message)
		_fill_options()
	super.receive(message)
	_update_hint()


func show_state(state: AgentState) -> void:
	_has_state = true
	_last_state_msec = Time.get_ticks_msec()
	if state.path != _selected:
		_selected = state.path
		_show_selection()


func clear() -> void:
	roster.clear()
	_has_state = false
	_selected = NodePath()
	_fill_options()
	_update_hint()


func request_agents() -> void:
	_context.hub.send(RLListAgentsCommand.new())


## Asks the game to inspect the listed agent at `path` and shows it as chosen; false when no listed agent has that path.
func select_agent(path: NodePath) -> bool:
	if not roster.has_path(path):
		return false
	_selected = path
	_show_selection()
	_inspect(path)
	return true


## What the drop-down offers now: the placeholder, then each listed agent.
func offered_names() -> PackedStringArray:
	var names := PackedStringArray()
	for i in _options.item_count:
		names.append(_options.get_item_text(i))
	return names


func selected_path() -> NodePath:
	return _selected


func hint_text() -> String:
	return _hint.text if _hint.visible else ""


## The node the Inspector shows changed: when it stands for a listed agent, that agent is chosen.
func follow(object: Object) -> void:
	if object == null or not is_instance_valid(object) or roster.is_empty():
		return
	var path := _agent_path_of(object)
	if not path.is_empty() and path != _selected:
		select_agent(path)


func _agent_path_of(object: Object) -> NodePath:
	if object is Node:
		return roster.path_of_edited_node(_context.editor.get_edited_scene_root(), object) if _context.editor != null else NodePath()
	var remote: Variant = object.get(REMOTE_NODE_PATH)
	return remote if remote is NodePath and roster.has_path(remote) else NodePath()


func _follow_editor(control: Control) -> void:
	if _context.editor != null:
		control.tree_entered.connect(_connect_inspector)
		control.tree_exiting.connect(_disconnect_inspector)


func _connect_inspector() -> void:
	var inspector: Object = _context.editor.get_inspector()
	if not inspector.edited_object_changed.is_connected(_on_edited_object_changed):
		inspector.edited_object_changed.connect(_on_edited_object_changed)


func _disconnect_inspector() -> void:
	var inspector: Object = _context.editor.get_inspector()
	if is_instance_valid(inspector) and inspector.edited_object_changed.is_connected(_on_edited_object_changed):
		inspector.edited_object_changed.disconnect(_on_edited_object_changed)


func _on_edited_object_changed() -> void:
	follow(_context.editor.get_inspector().get_edited_object())


func _fill_options() -> void:
	var paths := roster.paths()
	if _options.item_count == paths.size() + FIRST_AGENT_ITEM and paths == _listed:
		return
	_listed = paths
	_options.clear()
	_options.add_item("No agent selected")
	for entry in roster.entries:
		var behavior := " (%s)" % entry.behavior if entry.has_behavior else ""
		_options.add_item(AgentRoster.display_name(entry.path) + behavior)
		_options.set_item_tooltip(_options.item_count - 1, String(entry.path))
	_show_selection()


func _show_selection() -> void:
	var index := _listed.find(_selected)
	_options.select(index + FIRST_AGENT_ITEM if index >= 0 else 0)


func _on_item_selected(index: int) -> void:
	_selected = _listed[index - FIRST_AGENT_ITEM] if index >= FIRST_AGENT_ITEM else NodePath()
	if _selected.is_empty():
		_has_state = false
	_inspect(_selected)
	_update_hint()


func _inspect(path: NodePath) -> void:
	var command := RLInspectAgentCommand.new()
	command.path = path
	_context.hub.send(command)


## The game may have ended: the dock then forgets its agents and says to play the project.
func check_game() -> void:
	if not _game_is_running() and (not roster.is_empty() or _has_state):
		clear()
	_update_hint()


func _game_is_running() -> bool:
	var channel := _context.hub.channel
	return channel != null and channel.is_open()


func _is_showing_agent() -> bool:
	return _has_state and Time.get_ticks_msec() - _last_state_msec <= stale_msec


func _update_hint() -> void:
	var text := ""
	if not _game_is_running():
		text = "Play the project to inspect an agent."
	elif roster.is_empty():
		text = "The game has no agents yet."
	elif not _is_showing_agent():
		text = "Pick an agent above, or select one in the scene tree."
	_hint.visible = not text.is_empty()
	if _hint.text != text:
		_hint.text = text
	if _refresh.is_inside_tree():
		_decorate()


func _decorate() -> void:
	if _refresh.icon == null and RLTheme.has_icon(_refresh, REFRESH_ICON):
		_refresh.icon = RLTheme.icon(_refresh, REFRESH_ICON)
	var dim := RLTheme.dim_text(_hint)
	if _hint.get_theme_color(&"font_color") != dim:
		_hint.add_theme_color_override(&"font_color", dim)
