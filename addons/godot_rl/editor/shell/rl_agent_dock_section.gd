@tool
@abstract
class_name RLAgentDockSection
extends RLEditorView
## A section of the Agent dock (Episode, Reward, Observations, Actions, ...): a header with its title (none when the
## title is empty), then the control build() makes. The dock hands every message the running game sends to every
## section (receive()); by default an agent state report reaches show_state(). A section updates its controls only
## when a value changed.

const RLAgentState := preload("res://addons/godot_rl/runtime/debug/records/agent_state.gd")


@abstract func build(context: RLEditorContext) -> Control


## A message from the running game (an RLDebugReport); the inspected agent's state goes on to show_state().
func receive(message: RLDebugMessage) -> void:
	if message is RLAgentStateReport:
		show_state(message.state)


func show_state(_state: RLAgentState) -> void:
	pass


## The game ended or another started: show nothing.
func clear() -> void:
	pass
