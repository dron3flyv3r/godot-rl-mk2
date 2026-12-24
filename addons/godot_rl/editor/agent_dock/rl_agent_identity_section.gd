@tool
class_name RLAgentIdentitySection
extends RLInspectedAgentSection
## Under the picker: the agent's mode in the accent colour, then its behavior and its curriculum lesson in the dim colour,
## as plain labels (they are facts, not buttons).

const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")
const AgentFormat := preload("res://addons/godot_rl/editor/agent_dock/agent_format.gd")

var mode_label: Label
var behavior_label: Label
var lesson_label: Label


func order() -> int:
	return 10


func heading() -> String:
	return ""


func build_body(_context: RLEditorContext) -> Control:
	mode_label = Label.new()
	behavior_label = Label.new()
	lesson_label = Label.new()
	var flow := HFlowContainer.new()
	for label in [mode_label, behavior_label, lesson_label]:
		flow.add_child(label)
	return flow


func update(state: RLAgentState) -> void:
	var entry := roster.entry_of(state.path)
	mode_label.visible = entry != null
	_show(mode_label, AgentFormat.mode_name(entry), RLTheme.accent(mode_label))
	behavior_label.visible = not state.behavior.is_empty()
	_show(behavior_label, state.behavior, RLTheme.dim_text(behavior_label))
	lesson_label.visible = state.lesson != null
	_show(lesson_label, "lesson %d" % (state.lesson + 1) if state.lesson != null else "", RLTheme.dim_text(lesson_label))


func _show(label: Label, text: String, color: Color) -> void:
	if label.text != text:
		label.text = text
	if label.get_theme_color(&"font_color") != color:
		label.add_theme_color_override(&"font_color", color)
