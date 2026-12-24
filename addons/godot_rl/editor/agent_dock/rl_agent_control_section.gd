@tool
class_name RLAgentControlSection
extends RLInspectedAgentSection
## Buttons that steer the running game from the editor: continue a paused game (a pause on reward, a step once), run
## one step of a paused game, end the agent's episode. "Paused" shows while the game is paused. Which rewards pause the
## game is armed per source in the Reward section.

const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

const PAUSED := "Paused"

var continue_button: Button
var step_once_button: Button
var end_episode_button: Button
var paused_label: Label

var _context: RLEditorContext


func order() -> int:
	return 60


func heading() -> String:
	return ""


func build_body(context: RLEditorContext) -> Control:
	_context = context
	continue_button = Button.new()
	step_once_button = Button.new()
	end_episode_button = Button.new()
	paused_label = Label.new()
	continue_button.text = "Continue"
	continue_button.tooltip_text = "Run the paused game on"
	continue_button.disabled = true
	continue_button.pressed.connect(_on_continue_pressed)
	step_once_button.text = "Step once"
	step_once_button.tooltip_text = "Run one physics tick, then pause"
	step_once_button.pressed.connect(func() -> void: _context.hub.send(RLStepOnceCommand.new()))
	end_episode_button.text = "End episode"
	end_episode_button.tooltip_text = "End this agent's episode at its next step"
	end_episode_button.pressed.connect(_on_end_episode_pressed)
	paused_label.text = PAUSED
	paused_label.visible = false
	var flow := HFlowContainer.new()
	for control in [continue_button, step_once_button, end_episode_button, paused_label]:
		flow.add_child(control)
	return flow


func update(state: RLAgentState) -> void:
	if continue_button.disabled == state.paused:
		continue_button.disabled = not state.paused
	if paused_label.visible != state.paused:
		paused_label.visible = state.paused
	var warning := RLTheme.warning(paused_label)
	if paused_label.get_theme_color(&"font_color") != warning:
		paused_label.add_theme_color_override(&"font_color", warning)


func _on_continue_pressed() -> void:
	var command := RLPauseCommand.new()
	command.paused = false
	_context.hub.send(command)


func _on_end_episode_pressed() -> void:
	var command := RLEndEpisodeCommand.new()
	command.path = inspected_path()
	_context.hub.send(command)
