@tool
@abstract
class_name RLInspectedAgentSection
extends RLAgentDockSection
## A section of the Agent dock that shows the inspected agent: hidden until the agent's state arrives, hidden again when
## the game ends, the agent leaves the game's list or no state came for a while. It draws its own heading (the dock's
## header would stay above a hidden section). A subclass names its heading, builds its controls once and changes
## them in update(); reset() is called when the agent changes or goes away.

const RLSectionHeader := preload("res://addons/godot_rl/editor/ui/section_header.gd")
const AgentRoster := preload("res://addons/godot_rl/editor/agent_dock/agent_roster.gd")

const CHECK_SECONDS := 0.5

## How long without a state report before the agent counts as gone (reports come ten times a second).
var stale_msec := 2000
var roster := AgentRoster.new()

var _root: VBoxContainer
var _path := NodePath()
var _last_state_msec := 0


func title() -> String:
	return ""


## The text of the section's header; empty for none.
@abstract func heading() -> String


@abstract func build_body(context: RLEditorContext) -> Control


## The inspected agent's state changed or arrived again: change the controls only where a value differs.
@abstract func update(state: RLAgentState) -> void


## The inspected agent is another one, or none: forget what belongs to the previous agent.
func reset() -> void:
	pass


func build(context: RLEditorContext) -> Control:
	_root = VBoxContainer.new()
	_root.visible = false
	if not heading().is_empty():
		var header := RLSectionHeader.new(heading())
		header.icon_name = icon_name()
		_root.add_child(header)
	_root.add_child(build_body(context))
	var timer := Timer.new()
	timer.wait_time = CHECK_SECONDS
	timer.autostart = true
	timer.timeout.connect(expire_if_stale)
	_root.add_child(timer)
	return _root


## The path of the agent the section shows; empty while it shows none.
func inspected_path() -> NodePath:
	return _path


func is_showing() -> bool:
	return _root != null and _root.visible


func receive(message: RLDebugMessage) -> void:
	if message is RLAgentListReport:
		roster.update(message)
		if is_showing() and not roster.has_path(_path):
			_hide()
	super.receive(message)


func show_state(state: RLAgentState) -> void:
	_last_state_msec = Time.get_ticks_msec()
	if state.path != _path:
		_path = state.path
		reset()
	_root.visible = true
	update(state)


func clear() -> void:
	roster.clear()
	_hide()


func _hide() -> void:
	_path = NodePath()
	if _root != null:
		_root.visible = false
	reset()


## Hides the section when its agent's state has not been refreshed for stale_msec.
func expire_if_stale() -> void:
	if is_showing() and Time.get_ticks_msec() - _last_state_msec > stale_msec:
		_hide()
