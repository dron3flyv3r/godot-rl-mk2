@tool
class_name RLAgentControlSection
extends RLInspectedAgentSection
## Buttons that steer the running game from the editor: pause after any step that rewards the agent, run one step of a
## paused game, end the agent's episode.

var pause_on_reward_button: Button
var step_once_button: Button
var end_episode_button: Button

var _context: RLEditorContext


func order() -> int:
	return 60


func heading() -> String:
	return ""


func build_body(context: RLEditorContext) -> Control:
	_context = context
	pause_on_reward_button = Button.new()
	step_once_button = Button.new()
	end_episode_button = Button.new()
	pause_on_reward_button.text = "Pause on reward"
	pause_on_reward_button.tooltip_text = "Pause the game after any step that gives this agent a reward"
	pause_on_reward_button.toggle_mode = true
	pause_on_reward_button.toggled.connect(_on_pause_on_reward_toggled)
	step_once_button.text = "Step once"
	step_once_button.tooltip_text = "Run one physics tick, then pause"
	step_once_button.pressed.connect(func() -> void: _context.hub.send(RLStepOnceCommand.new()))
	end_episode_button.text = "End episode"
	end_episode_button.tooltip_text = "End this agent's episode at its next step"
	end_episode_button.pressed.connect(_on_end_episode_pressed)
	var flow := HFlowContainer.new()
	for button in [pause_on_reward_button, step_once_button, end_episode_button]:
		flow.add_child(button)
	return flow


func update(state: AgentState) -> void:
	pause_on_reward_button.set_pressed_no_signal(state.pause_on_reward)


func _on_pause_on_reward_toggled(enabled: bool) -> void:
	var command := RLPauseOnRewardCommand.new()
	command.enabled = enabled
	_context.hub.send(command)


func _on_end_episode_pressed() -> void:
	var command := RLEndEpisodeCommand.new()
	command.path = inspected_path()
	_context.hub.send(command)
